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
    }
}
