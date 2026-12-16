using Spire2Voice;

if (args is ["--check-build", var binary, var version, var revision])
{
    AssemblyChecks.VerifyBuild(binary, version, revision);
    return;
}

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

var encoders = Enumerable.Range(0, 4).Select(_ => Audio.Encoder()).ToArray();
var decoders = Enumerable.Range(0, 12).Select(_ => Audio.Decoder()).ToArray();
foreach (int rate in new[] { 24, 16, 8 })
{
    long energy = 0;
    int total = 0;
    for (int t = 0; t < 100; t++)
    for (int sender = 0; sender < 4; sender++)
    {
        var pcm = new short[Audio.Samples];
        for (int n = 0; n < pcm.Length; n++)
            pcm[n] = (short)(12000 * Math.Sin(2 * Math.PI * (300 + sender * 100) * n / Audio.Rate));
        byte[] bytes = encoders[sender]((pcm, rate));
        Check(bytes.Length is > 0 and <= Wire.MaxPayload, "bounded Opus frame");
        total += bytes.Length;
        for (int i = 0; i < 3; i++)
        {
            short[] decoded = decoders[sender * 3 + i](bytes);
            energy += decoded.Sum(x => (long)x * x);
        }
    }
    Console.WriteLine($"energy {energy}, bytes {total}");
    Check(energy > 100000000, "non-silent output");
    Console.WriteLine($"PASS Opus {rate} kbps, 4 encoders → 12 decoders, mean {total / 400.0:F1} bytes");
}

using var entered = new ManualResetEventSlim();
using var release = new ManualResetEventSlim();
using var worker = new Codec<int, int>(() => n =>
{
    if (n == 1) { entered.Set(); release.Wait(2000); }
    if (n == -1) throw new InvalidDataException();
    return n;
});
worker.Write(1);
Check(entered.Wait(2000), "worker started");
for (int i = 0; i < 100; i++) worker.Write(i);
Check(worker.Peak == 5 && worker.Dropped == 95, "queue limit");
worker.Reset();
release.Set();
worker.Write(-1);
worker.Write(999);
Check(SpinWait.SpinUntil(() => worker.Processed == 1, 2000), "worker recovered");
Check(worker.Failures == 1 && worker.Read(out var output) && output == 999 && !worker.Read(out _), "flush in-flight");
worker.Write(123);
Check(SpinWait.SpinUntil(() => worker.Processed == 2, 2000), "worker ready");
Thread.Sleep(130);
Check(!worker.Read(out _), "expired audio");
Console.WriteLine("PASS bounded worker, in-flight cancellation, error recovery, expiry");

var room = new Room();
room.Change(100);
ulong old = room.Epoch;
room.Observe(2, 12);
var remote = new Peer(1, old);
room.Input(0, true, true, true);
Check(!room.Mic.Live, "metadata is not a handshake");
room.Peers[2].Accept(remote.Probe(12), old, 0);
room.Input(1, false, true, true);
room.Input(2, true, true, true);
Check(room.Mic.Live, "room speech");
room.Remove(2);
Check(!room.Mic.Live, "last remote left");
room.Leave();
room.Change(0);
room.Change(100);
Check(!room.Joined, "stay out on reconnect");
room.Join();
Check(room.Epoch != old && !room.Mic.Live, "fresh session");
room.Change(300);
Check(room.Joined && room.Peers.Count == 0 && !room.Mic.Live, "new room");
Console.WriteLine("PASS room lifecycle and explicit leave");

int cases = 0;
for (int count = 2; count <= 4; count++)
for (int mask = 0; mask < 1 << count; mask++)
{
    var clients = Enumerable.Range(0, count).Select(i => new Room()).ToArray();
    for (int i = 0; i < count; i++)
        if ((mask & (1 << i)) != 0) clients[i].Change(1);
    for (int i = 0; i < count; i++)
    for (int j = 0; j < count; j++)
        if (j != i) clients[i].Observe((ulong)j, clients[j].Epoch);
    for (int i = 0; i < count; i++)
    {
        var sender = clients[i];
        foreach (var (id, peer) in sender.Peers)
        {
            var receiver = clients[id];
            var other = receiver.Peers[(ulong)i];
            Check(other.Accept(peer.Probe(sender.Epoch), receiver.Epoch, 0) == Kind.Hello, "matrix discovery");
            Check(other.Accept(peer.Media(sender.Epoch, [1]), receiver.Epoch, 10) == Kind.Voice, "matrix media");
        }
    }
    foreach (var client in clients)
    {
        client.Input(20, true, true, true);
        bool expected = client.Joined && clients.Count(c => c.Joined) > 1;
        Check(client.Mic.Live == expected, "voice eligibility");
        client.Input(3000, true, true, true);
        Check(!client.Mic.Live, "timeout");
    }
    cases++;
}
Console.WriteLine($"PASS {cases} simulated installation permutations");

var senderPeer = new Peer(2, 20);
var receiverPeer = new Peer(1, 10);
for (int t = 0; t < 4; t++)
{
    long at = t * 1000;
    receiverPeer.Accept(senderPeer.Probe(10), 20, at);
    for (int j = 0; j < 50; j++)
    {
        byte[] media = senderPeer.Media(10, [1]);
        if (t > 1 || j % 2 == 0)
            receiverPeer.Accept(media, 20, at + j * 20);
    }
    senderPeer.Accept(receiverPeer.Probe(20), 10, at + 999);
    Check(senderPeer.Degradation == new[] {1, 2, 1, 0}[t], "loss adaptation");
}
Console.WriteLine("PASS adaptive bitrate loss and recovery");

Privacy.Verify();
TransportTests.Verify();
AssemblyChecks.Verify(typeof(Concentus.Structs.OpusEncoder).Assembly.Location);
foreach (var file in args.Where(a => a is not ("--stress" or "--realtime"))) AssemblyChecks.Verify(file);
if (args.Contains("--realtime")) Realtime.Run();
if (args.Contains("--stress")) Stress.Run();
