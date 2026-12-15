using System.Diagnostics;
using Spire2Voice;

internal static class Stress
{
    // Generate 90,000 frames per sender without sleeping. This measures codec
    // throughput and wire state over 30 minutes of media, not in-game wall time.
    public static void Run()
    {
        var sessions = Enumerable.Range(0, 4).Select(_ => new Room()).ToArray();
        foreach (var room in sessions) room.Change(1);
        for (int i = 0; i < 4; i++)
        for (int j = 0; j < 4; j++)
            if (i != j) sessions[i].Observe((ulong)j, sessions[j].Epoch);

        var encoders = sessions.Select(_ => Audio.Encoder()).ToArray();
        var decoders = Enumerable.Range(0, 16).Select(_ => Audio.Decoder()).ToArray();
        var inputs = Enumerable.Range(0, 4).Select(i => Enumerable.Range(0, Audio.Samples)
            .Select(n => (short)(10000 * Math.Sin(Math.PI * 2 * (i + 5) * n / Audio.Samples))).ToArray()).ToArray();
        var watch = Stopwatch.StartNew();
        long sent = 0, received = 0, dropped = 0;
        long[] power = new long[16];
        int[] rates = new int[3];
        for (int t = 0; t < 90000; t++)
        {
            long now = t * 20;
            for (int i = 0; i < 4; i++)
            {
                Room sender = sessions[i];
                int rate = sender.Bitrate(now);
                rates[rate switch { 24 => 0, 16 => 1, 8 => 2, _ => throw new Exception() }]++;
                byte[] frame = encoders[i]((inputs[i], rate));
                foreach (var pair in sender.Peers)
                {
                    var receiver = sessions[pair.Key];
                    var target = receiver.Peers[(ulong)i];
                    if (t % 20 == 0 && target.Accept(pair.Value.Probe(sender.Epoch), receiver.Epoch, now) != Kind.Hello)
                        throw new Exception("Heartbeat rejected");
                    var wire = pair.Value.Media(sender.Epoch, frame);
                    sent++;
                    if (t % 3000 < 300 && t % 4 == 0) { dropped++; continue; }
                    if (target.Accept(wire, receiver.Epoch, now) != Kind.Voice)
                        throw new Exception("Unexpected frame loss");
                    int index = i * 4 + (int)pair.Key;
                    var pcm = decoders[index](wire[Wire.Header..]);
                    foreach (var sample in pcm) power[index] += (long)sample * sample;
                    received++;
                }
            }

            if ((t + 1) % 3000 == 0)
            {
                if (power.Count(v => v > 1_000_000_000L) != 12) throw new Exception("Silent stream");
                Array.Clear(power);
            }
        }
        if (sent != 1080000 || sent != received + dropped || rates.Any(r => r == 0))
            throw new Exception("Stream accounting or bitrate adaptation failed");
        Console.WriteLine($"PASS 30 min simulated Opus, {sent} packets, {received} decoded, {dropped} deliberate losses, " +
            $"frames at 24/16/8 kbps = {string.Join('/', rates)}, elapsed {watch.Elapsed.TotalSeconds:F1}s");
    }
}
