using System.Reflection;
using MegaCrit.Sts2.Core.Multiplayer.Transport.Steam;
using Spire2Voice;
using Steamworks;
using Bus = Steamworks.SteamNetworkingMessages;

internal static class TransportTests
{
    private const int Channel = 0x533256;

    private static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception("Steam simulation failed: " + description);
    }

    private sealed class Endpoint(ulong id, ulong other)
    {
        public readonly SteamLink Link = new();
        public readonly Room Room = new();
        public Peer Peer => Room.Peers[other];

        public void Select() => SteamUser.Current = id;

        public bool Refresh(ulong lobby)
        {
            Select();
            object connection = id == 1 ? new SteamHost(new CSteamID(lobby)) : new SteamClient(new CSteamID(lobby));
            // Supply the observation normally made by Harmony on the game thread.
            typeof(LobbyWatch).GetMethod("Observe", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [connection]);
            return Link.Refresh(Environment.TickCount64);
        }

        public void Enter(ulong lobby)
        {
            Check(Refresh(lobby), "roster");
            Room.Change(lobby);
            Link.Advertise(Room.Epoch);
        }

        public void Hello()
        {
            Select();
            Check(Link.PresenceOf(other, out var remote) == Presence.Connecting, "missing advertisement");
            Room.Observe(other, remote);
            Link.Send(Peer, Peer.Probe(Room.Epoch), true);
        }

        public void Send(byte[] data)
        {
            Select();
            Link.Send(Peer, Peer.Media(Room.Epoch, data), false);
        }

        public void Pump(Action<ulong, byte[]>? deliver = null)
        {
            Select();
            Link.Pump(Room.Epoch, Room.Peers, 100, deliver ?? ((_, _) => throw new Exception("Unexpected media")));
            Check(SteamNetworkingMessage_t.Pending == 0, "receive buffer leak");
        }
    }

    public static void Verify()
    {
        var a = new Endpoint(2, 3);
        var b = new Endpoint(3, 2);
        a.Room.Removed += a.Link.Close;
        b.Room.Removed += b.Link.Close;
        a.Enter(90);
        b.Enter(90);
        Check(a.Link.Members.SetEquals([1UL, 3UL]), "self in member set");
        Check(a.Link.PresenceOf(1, out _) == Presence.Missing, "vanilla host");
        a.Hello();
        b.Hello();
        Check(Bus.Transit.Count == 2 && Bus.Transit.All(p => p.To != 1 && p.Channel == Channel), "hello routing");
        a.Pump();
        b.Pump();
        Check(a.Peer.Ready(100) && b.Peer.Ready(100), "bidirectional handshake");

        var tone = Enumerable.Range(0, Audio.Samples)
            .Select(n => (short)(12000 * Math.Sin(2 * Math.PI * 440 * n / Audio.Rate))).ToArray();
        byte[] encoded = Audio.Encoder()((tone, 24));
        a.Send(encoded);
        b.Send(encoded);
        Check(Bus.Transit.Count == 2 && Bus.Transit.All(p => p.To != 1 && p.Channel == Channel), "media routing");
        int heard = 0;
        void Listen(ulong sender, byte[] payload)
        {
            Check(sender + SteamUser.Current == 5 && payload.SequenceEqual(encoded), "media identity");
            Check(Audio.Decoder()(payload).Any(sample => sample != 0), "Opus payload");
            heard++;
        }
        a.Pump(Listen);
        b.Pump(Listen);
        Check(heard == 2 && Bus.Transit.Count == 0, "missing or repeated media");

        a.Send(encoded);
        var packet = Bus.Transit.Single();
        Bus.Transit.Clear();
        Bus.Transit.Add(packet with { Channel = 77 });
        Bus.Transit.Add(packet with { From = 1 });
        Bus.Transit.Add(packet with { From = 99 });
        Bus.Transit.Add(packet with { Data = new byte[Wire.MaxPacket + 1] });
        Bus.Transit.Add(packet with { AgeUs = 150001 });
        Bus.Transit.Add(packet with { AgeUs = 150000 });
        Bus.Transit.Add(packet);
        b.Pump(Listen);
        Check(heard == 3 && b.Link.Expired == 1 && b.Link.Unrecognized == 3 && b.Link.Invalid == 1,
            "age boundary, unknown sender, length or duplicate check");
        Check(Bus.Transit.Single().Channel == 77, "foreign channel consumed");
        Bus.Transit.Clear();

        // The whole batch belongs to the receiver even if the first callback fails.
        a.Send(encoded);
        a.Send(encoded);
        bool failed = false;
        try { b.Pump((_, _) => throw new InvalidDataException()); }
        catch (InvalidDataException) { failed = true; }
        Check(failed && SteamNetworkingMessage_t.Pending == 0, "exception during playback");

        SteamFriends.Blocked = 3;
        a.Send(encoded);
        SteamFriends.Blocked = 0;
        Check(Bus.Transit.Count == 0, "blocked peer");
        Bus.Result = EResult.Failed;
        a.Send(encoded);
        Bus.Result = EResult.k_EResultOK;
        Check(a.Link.SendErrors == 1 && a.Link.Sent == 4, "failed media counted as sent");

        b.Select();
        b.Room.Leave();
        b.Link.Advertise(0);
        a.Send(encoded);
        Check(Bus.Transit.Count == 0 && a.Link.PresenceOf(3, out _) == Presence.Left, "sent after exit");
        Check(Bus.Closed.Count == 1 && Bus.Closed[0] == (3UL, 2UL, Channel), "closed wrong channel");
        b.Room.Join();
        b.Select();
        b.Link.Advertise(b.Room.Epoch);
        a.Send(encoded);
        Check(Bus.Transit.Count == 0, "sent before new handshake");

        a.Enter(91);
        b.Enter(91);
        a.Hello();
        b.Hello();
        a.Pump();
        b.Pump();
        Bus.Transit.Add(packet);
        b.Pump();
        Check(b.Link.Invalid == 2, "old room packet reached playback");
        a.Send(encoded);
        b.Pump(Listen);
        Check(heard == 4, "new room media");

        SteamFriends.Restrictions = (uint)EUserRestriction.k_nUserRestrictionVoiceChat;
        Check(!a.Refresh(91), "Steam voice restriction");
        SteamFriends.Restrictions = 0;
        SteamMatchmaking.Roster = [1, 2, 2];
        Check(!a.Refresh(91), "duplicate member");
        SteamMatchmaking.Roster = [1, 3];
        Check(!a.Refresh(91), "local user removed");
        SteamMatchmaking.Roster = [1, 2, 3];
        var host = new Endpoint(1, 2);
        Check(host.Refresh(91) && !host.Link.Refresh(Environment.TickCount64 + 1001), "host observation timeout");
        Console.WriteLine("PASS simulated SteamLink: vanilla host, Opus both ways, filtering, cleanup, room change");
    }
}
