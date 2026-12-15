using Spire2Voice;

internal static class Privacy
{
    public static void Verify()
    {
        foreach (bool mode in new[] { true, false })
        {
            var ad = Wire.Advertise(123, mode);
            if (Wire.Parse(ad, out var epoch, mode) != Presence.Connecting || epoch != 123 ||
                Wire.Parse(ad, out var other, !mode) != Presence.Incompatible || other != 0)
                throw new Exception("Voice and diagnostics must not recognize each other as peers");
        }
        foreach (var mode in new[] { TalkMode.Toggle, TalkMode.Hold })
        {
            var call = new Room();
            call.Mic.SetMode(mode);
            call.Change(10);
            call.Observe(2, 12);
            var remote = new Peer(1, call.Epoch);
            call.Peers[2].Accept(remote.Probe(12), call.Epoch, 0);
            int stops = 0;
            call.Stopped += () => stops++;
            call.Input(1, true, true, true);
            if (!call.Mic.Live) throw new Exception("initial press");
            call.Input(2, false, false, true); // synthetic key release
            call.Input(3, true, true, true);
            call.Input(4, true, true, true);
            if (call.Mic.Live || stops != 1) throw new Exception("held through focus change");
            call.Input(5, false, true, true);
            call.Input(6, true, true, true);
            if (!call.Mic.Live) throw new Exception("fresh key press");
        }
        Console.WriteLine("PASS probe isolation and focus loss with simulated key-up");
        VerifyRecipients();
    }

    private static void VerifyRecipients()
    {
        var call = new Room();
        call.Change(12);
        call.Mic.SetMode(TalkMode.Toggle);
        call.Observe(2, 22);
        var b = call.Peers[2];
        var fromB = new Peer(1, call.Epoch);
        b.Accept(fromB.Probe(22), call.Epoch, 0);
        call.Input(1, true, true, true);
        call.Input(2, false, true, true);
        call.Observe(3, 33);
        var c = call.Peers[3];
        var fromC = new Peer(1, call.Epoch);
        c.Accept(fromC.Probe(33), call.Epoch, 80);
        if (!call.Mic.Live || !b.CanSend(60, 90) || c.CanSend(60, 90) || !c.CanSend(80, 110))
            throw new Exception("frame arrived before recipient handshake");
        if (c.CanSend(80, 231) || b.CanSend(100, 99))
            throw new Exception("out-of-window capture timestamp");
        call.Remove(2);
        if (!call.Mic.Live) throw new Exception("unrelated player leaving interrupted speech");
        call.Expire(2300);
        c.Accept(fromC.Probe(33), call.Epoch, 2300);
        call.Input(2300, false, true, true);
        if (call.Mic.Live || c.CanSend(2280, 2320)) throw new Exception("stale audio after reconnect");
        call.Input(2350, true, true, true);
        if (!call.Mic.Live || !c.CanSend(2360, 2380)) throw new Exception("new speech rejected");
        Console.WriteLine("PASS no pre-join, stale or pre-reconnect audio for a new receiver");
    }
}
