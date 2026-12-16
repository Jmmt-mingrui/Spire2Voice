// Test-only substitutes for the API surface touched by the real SteamLink.
// The simulation is single-threaded. It makes no Steam or game calls.
using System.Runtime.InteropServices;
using Steamworks;

namespace HarmonyLib
{
    internal sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type type, string method) { }
    }
}

namespace MegaCrit.Sts2.Core.Platform.Steam
{
    internal static class SteamInitializer
    {
        public static bool Initialized { get; set; } = true;
    }
}

namespace MegaCrit.Sts2.Core.Multiplayer.Transport.Steam
{
    internal sealed record SteamHost(CSteamID? LobbyId, bool IsConnected = true)
    {
        public void Update() { }
    }

    internal sealed record SteamClient(CSteamID? LobbyId, bool IsConnected = true)
    {
        public void Update() { }
    }
}

namespace Steamworks
{
    internal readonly record struct CSteamID(ulong m_SteamID)
    {
        public bool IsValid() => m_SteamID != 0;
    }

    internal struct SteamNetworkingIdentity
    {
        private ulong id;
        public void SetSteamID64(ulong value) => id = value;
        public readonly ulong GetSteamID64() => id;
    }

    internal enum EResult { k_EResultOK, Failed }
    internal enum EUserRestriction { k_nUserRestrictionVoiceChat = 1 }
    internal enum EFriendRelationship
    {
        None, k_EFriendRelationshipBlocked, k_EFriendRelationshipIgnored, k_EFriendRelationshipIgnoredFriend
    }

    internal static class Constants
    {
        public const int k_nSteamNetworkingSend_UnreliableNoNagle = 1;
        public const int k_nSteamNetworkingSend_AutoRestartBrokenSession = 32;
    }

    internal static class SteamUser
    {
        public static ulong Current { get; set; }
        public static CSteamID GetSteamID() => new(Current);
    }

    internal static class SteamFriends
    {
        public static uint Restrictions { get; set; }
        public static ulong Blocked { get; set; }
        public static uint GetUserRestrictions() => Restrictions;
        public static EFriendRelationship GetFriendRelationship(CSteamID user) => user.m_SteamID == Blocked
            ? EFriendRelationship.k_EFriendRelationshipBlocked : EFriendRelationship.None;
    }

    internal static class SteamMatchmaking
    {
        public static ulong[] Roster { get; set; } = [1, 2, 3];
        private static readonly Dictionary<(CSteamID, CSteamID, string), string> Metadata = [];
        public static int GetNumLobbyMembers(CSteamID lobby) => Roster.Length;
        public static CSteamID GetLobbyMemberByIndex(CSteamID lobby, int index) => new(Roster[index]);
        public static void SetLobbyMemberData(CSteamID lobby, string key, string data) =>
            Metadata[(lobby, SteamUser.GetSteamID(), key)] = data;
        public static string GetLobbyMemberData(CSteamID lobby, CSteamID user, string key) =>
            Metadata.GetValueOrDefault((lobby, user, key), "");
    }

    internal readonly record struct Timestamp(long m_SteamNetworkingMicroseconds);
    internal static class SteamNetworkingUtils
    {
        public static Timestamp GetLocalTimestamp() => new(2_000_000);
    }

    // Pin only while the receiver owns the batch. A double release or missing
    // release fails the test, including when a playback callback throws.
    internal sealed class SteamNetworkingMessage_t
    {
        private static readonly Dictionary<IntPtr, SteamNetworkingMessage_t> Outstanding = [];
        private GCHandle pin;
        public static int Pending => Outstanding.Count;
        public int m_nChannel;
        public SteamNetworkingIdentity m_identityPeer;
        public Timestamp m_usecTimeReceived;
        public int m_cbSize;
        public IntPtr m_pData => pin.AddrOfPinnedObject();

        public static IntPtr Allocate(Packet packet)
        {
            var message = new SteamNetworkingMessage_t
            {
                pin = GCHandle.Alloc(packet.Data, GCHandleType.Pinned),
                m_cbSize = packet.Data.Length,
                m_nChannel = packet.Channel,
                m_usecTimeReceived = new Timestamp(2_000_000 - packet.AgeUs)
            };
            message.m_identityPeer.SetSteamID64(packet.From);
            var handle = GCHandle.ToIntPtr(message.pin);
            Outstanding.Add(handle, message);
            return handle;
        }

        public static SteamNetworkingMessage_t FromIntPtr(IntPtr handle) => Outstanding[handle];
        public static void Release(IntPtr handle)
        {
            var message = Outstanding[handle];
            Outstanding.Remove(handle);
            message.pin.Free();
        }
    }

    internal sealed record Packet(ulong From, ulong To, int Channel, byte[] Data, long AgeUs = 0);

    internal static class SteamNetworkingMessages
    {
        public static readonly List<Packet> Transit = [];
        public static readonly List<(ulong From, ulong To, int Channel)> Closed = [];
        public static EResult Result { get; set; } = EResult.k_EResultOK;

        public static EResult SendMessageToUser(ref SteamNetworkingIdentity to, IntPtr data,
            uint size, int flags, int channel)
        {
            if (flags != (Constants.k_nSteamNetworkingSend_UnreliableNoNagle |
                Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession))
                throw new Exception("Unexpected transport flags");
            if (Result != EResult.k_EResultOK) return Result;
            byte[] copy = new byte[size];
            Marshal.Copy(data, copy, 0, copy.Length);
            Transit.Add(new Packet(SteamUser.Current, to.GetSteamID64(), channel, copy));
            return Result;
        }

        public static int ReceiveMessagesOnChannel(int channel, IntPtr[] pointers, int limit)
        {
            int count = 0;
            for (int i = 0; i < Transit.Count && count < limit;)
            {
                var packet = Transit[i];
                if (packet.To != SteamUser.Current || packet.Channel != channel) { i++; continue; }
                pointers[count++] = SteamNetworkingMessage_t.Allocate(packet);
                Transit.RemoveAt(i);
            }
            return count;
        }

        public static void CloseChannelWithUser(ref SteamNetworkingIdentity peer, int channel) =>
            Closed.Add((SteamUser.Current, peer.GetSteamID64(), channel));
    }
}
