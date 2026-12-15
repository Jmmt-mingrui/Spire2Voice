using SteamClient = MegaCrit.Sts2.Core.Multiplayer.Transport.Steam.SteamClient;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Transport.Steam;
using MegaCrit.Sts2.Core.Platform.Steam;
using Steamworks;
using System.Runtime.InteropServices;

namespace Spire2Voice;

// Observe the game's active Steam transport without touching any game messages.
internal static class LobbyWatch
{
    private static object? transport;
    private static long seen;

    private static void Observe(object instance)
    {
        transport = instance;
        seen = Environment.TickCount64;
    }

    [HarmonyPatch(typeof(SteamHost), nameof(SteamHost.Update))]
    private static class HostPatch
    {
        private static void Postfix(SteamHost __instance) => Observe(__instance);
    }

    [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.Update))]
    private static class ClientPatch
    {
        private static void Postfix(SteamClient __instance) => Observe(__instance);
    }

    public static CSteamID Current(long now)
    {
        if (!SteamInitializer.Initialized || now - seen > 1000)
        {
            transport = null;
            return default;
        }
        return transport switch
        {
            SteamHost { IsConnected: true, LobbyId: { } id } => id,
            SteamClient { IsConnected: true, LobbyId: { } id } => id,
            _ => default
        };
    }
}

internal sealed class SteamLink
{
    private const int Channel = 0x533256;
    private readonly IntPtr[] pointers = new IntPtr[32];
    private readonly HashSet<ulong> channels = [];
    private readonly HashSet<ulong> members = [];
    public int Sent { get; private set; }
    public int Rejected { get; private set; }
    public int SendErrors { get; private set; }
    public ulong Self { get; private set; }
    public IReadOnlySet<ulong> Members => members;
    public CSteamID Lobby { get; private set; }

    public bool Refresh(long now)
    {
        members.Clear();
        Lobby = LobbyWatch.Current(now);
        if (!Lobby.IsValid()) return false;
        Self = SteamUser.GetSteamID().m_SteamID;
        if ((SteamFriends.GetUserRestrictions() & (uint)EUserRestriction.k_nUserRestrictionVoiceChat) != 0) return false;
        int count = SteamMatchmaking.GetNumLobbyMembers(Lobby);
        if (count is < 1 or > 4) return false;
        for (int i = 0; i < count; i++)
        {
            CSteamID id = SteamMatchmaking.GetLobbyMemberByIndex(Lobby, i);
            if (!id.IsValid()) return false;
            members.Add(id.m_SteamID);
        }
        return members.Count == count && members.Remove(Self);
    }

    public void Advertise(ulong epoch) => SteamMatchmaking.SetLobbyMemberData(Lobby, Wire.Key, Wire.Advertise(epoch));

    public Presence PresenceOf(ulong id, out ulong epoch)
    {
        var steamId = new CSteamID(id);
        epoch = 0;
        if (!members.Contains(id) || SteamFriends.GetFriendRelationship(steamId) is
            EFriendRelationship.k_EFriendRelationshipBlocked or EFriendRelationship.k_EFriendRelationshipIgnored or
            EFriendRelationship.k_EFriendRelationshipIgnoredFriend) return Presence.Missing;
        return Wire.Parse(SteamMatchmaking.GetLobbyMemberData(Lobby, steamId, Wire.Key), out epoch);
    }

    public void Send(Peer peer, byte[] packet, bool hello)
    {
        if (PresenceOf(peer.Id, out ulong epoch) != Presence.Connecting || epoch != peer.Epoch) return;
        SteamNetworkingIdentity identity = default;
        identity.SetSteamID64(peer.Id);
        // Sending a hello to a verified peer implicitly accepts their session.
        // Never globally accept session requests or close the game's session.
        int flags = hello ? Constants.k_nSteamNetworkingSend_UnreliableNoNagle |
            Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession : Constants.k_nSteamNetworkingSend_UnreliableNoDelay;
        var pinned = GCHandle.Alloc(packet, GCHandleType.Pinned);
        try
        {
            channels.Add(peer.Id);
            var result = SteamNetworkingMessages.SendMessageToUser(ref identity, pinned.AddrOfPinnedObject(),
                (uint)packet.Length, flags, Channel);
            if (result != EResult.k_EResultOK) SendErrors++;
            else if (!hello) Sent++;
        }
        finally { pinned.Free(); }
    }

    public void Pump(ulong local, IReadOnlyDictionary<ulong, Peer> peers, long now, Action<ulong, byte[]> onVoice)
    {
        int count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, pointers, pointers.Length);
        try
        {
            long clock = SteamNetworkingUtils.GetLocalTimestamp().m_SteamNetworkingMicroseconds;
            for (int i = 0; i < count; i++)
            {
                var message = SteamNetworkingMessage_t.FromIntPtr(pointers[i]);
                ulong id = message.m_identityPeer.GetSteamID64();
                if (message.m_nChannel != Channel || message.m_cbSize is < Wire.Header or > Wire.MaxPacket ||
                    message.m_pData == IntPtr.Zero || !members.Contains(id) || !peers.TryGetValue(id, out var peer) ||
                    clock - message.m_usecTimeReceived.m_SteamNetworkingMicroseconds > 150000)
                {
                    Rejected++;
                    continue;
                }
                var bytes = new byte[message.m_cbSize];
                Marshal.Copy(message.m_pData, bytes, 0, bytes.Length);
                switch (peer.Accept(bytes, local, now))
                {
                    case Kind.Voice: onVoice(id, bytes[Wire.Header..]); break;
                    case null: Rejected++; break;
                }
            }
        }
        finally
        {
            for (int i = 0; i < count; i++) SteamNetworkingMessage_t.Release(pointers[i]);
        }
    }

    public void Close(ulong id)
    {
        if (!channels.Remove(id) || !SteamInitializer.Initialized) return;
        SteamNetworkingIdentity identity = default;
        identity.SetSteamID64(id);
        SteamNetworkingMessages.CloseChannelWithUser(ref identity, Channel);
    }
}
