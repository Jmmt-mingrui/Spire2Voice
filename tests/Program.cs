using Spire2Voice;

static void Check(bool value, string description)
{
    if (!value) throw new Exception(description);
}

foreach (TalkMode mode in Enum.GetValues<TalkMode>())
{
    var mic = new Microphone();
    mic.SetMode(mode);
    mic.Update(true, false);
    mic.Update(true, true);
    Check(!mic.Live, "held before joining");
    mic.Update(false, true);
    mic.Update(true, true);
    Check(mic.Live == (mode != TalkMode.Listen), "press");
    int generation = mic.Generation;
    mic.Update(true, false);
    mic.Update(true, true);
    Check(!mic.Live, "reacquiring focus");
    Check((generation == mic.Generation) == (mode == TalkMode.Listen), "invalidate pending audio");
    mic.Update(false, true);
    mic.Update(true, true);
    mic.Update(false, true);
    Check(mic.Live == (mode == TalkMode.Toggle), "release");
    mic.Update(true, true);
    Check(mic.Live == (mode == TalkMode.Hold), "second press");
    mic.SetMode(TalkMode.Toggle);
    mic.Update(true, true);
    Check(!mic.Live, "mode change");
}
Console.WriteLine("PASS microphone state transitions");

Check(Wire.Parse(null, out _) == Presence.Missing && Wire.Parse("off", out _) == Presence.Left, "discovery");
Check(Wire.Parse("2:0000000000000001", out _) == Presence.Incompatible, "version");
Check(Wire.Parse(Wire.Advertise(123), out ulong value) == Presence.Connecting && value == 123, "epoch");

var a = new Peer(2, 22);
var b = new Peer(1, 11);
Check(a.Accept(b.Media(22, [1]), 11, 0) == null, "no voice before hello");
Check(a.Accept(b.Probe(22), 11, 0) == Kind.Hello, "hello");
var frame = b.Media(22, [9]);
Check(a.Accept(frame, 11, 0) == Kind.Voice, "valid frame");
Check(a.Accept(frame, 11, 0) == null, "duplicate");
Check(a.Accept(b.Media(22, [1]), 12, 0) == null, "previous local session");
Check(a.Accept(b.Media(23, [1]), 11, 0) == null, "previous remote session");
Check(a.Accept(b.Media(22, []), 11, 0) == null, "empty");
Check(a.Accept(b.Media(22, new byte[257]), 11, 0) == null, "oversize");
Check(a.Accept(b.Media(22, [1]), 11, 2200) == null, "expired");
Check(a.Accept(b.Probe(22), 11, 2201) == Kind.Hello, "resume");
int accepted = 0;
for (int i = 0; i < 1000; i++)
    if (a.Accept(b.Media(22, [1]), 11, 2202) == Kind.Voice) accepted++;
Check(accepted <= 80 && accepted >= 50, "bounded packet budget");
var rng = new Random(42);
for (int i = 0; i < 10000; i++)
{
    var bytes = new byte[rng.Next(512)];
    rng.NextBytes(bytes);
    Check(!Wire.Read(bytes, 1, 2, out _, out _, out _), "invalid wire data");
}
Console.WriteLine("PASS discovery, session isolation, rate limits, 10000 invalid packets");
