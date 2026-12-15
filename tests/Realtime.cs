using Spire2Voice;

// One room, four live microphones fed by tones and twelve independent receive
// workers. Exercise the production queues against a paced clock and jitter.
internal static class Realtime
{
    private sealed class Client(int index) : IDisposable
    {
        public readonly Room Room = new();
        public readonly Codec<(short[], int, long), (byte[] Data, long At)> Encoder = Audio.CreateEncoderWorker();
        public readonly Dictionary<int, Codec<byte[], (int Sender, short[] Audio)>> Decoders = [];
        public readonly short[] Tone = Enumerable.Range(0, Audio.Samples).Select(n =>
            (short)(10000 * Math.Sin(Math.Tau * (6 + 3 * index) * n / Audio.Samples))).ToArray();

        public void AddPeer(int remote, ulong epoch)
        {
            Room.Observe((ulong)remote, epoch);
            Decoders[remote] = new(() =>
            {
                var decode = Audio.Decoder();
                return frame => (remote, decode(frame));
            });
        }

        public void Dispose()
        {
            Encoder.Dispose();
            foreach (var decoder in Decoders.Values) decoder.Dispose();
        }
    }

    private static int StrongestTone(short[] pcm)
    {
        double best = 0;
        int speaker = -1;
        for (int i = 0; i < 4; i++)
        {
            double x = 0, y = 0;
            for (int j = 0; j < pcm.Length; j++)
            {
                var (sin, cos) = Math.SinCos(Math.Tau * (6 + 3 * i) * j / pcm.Length);
                x += pcm[j] * cos;
                y += pcm[j] * sin;
            }
            double power = x * x + y * y;
            if (power > best) { best = power; speaker = i; }
        }
        return speaker;
    }

    public static void Run()
    {
        var clients = Enumerable.Range(0, 4).Select(index => new Client(index)).ToArray();
        try { Simulate(clients); }
        finally { foreach (var client in clients) client.Dispose(); }
    }

    private static void Simulate(Client[] clients)
    {
        foreach (var client in clients) client.Room.Change(1);
        for (int i = 0; i < 4; i++)
        for (int j = 0; j < 4; j++)
            if (i != j) clients[i].AddPeer(j, clients[j].Room.Epoch);

        var network = new PriorityQueue<(int From, int To, byte[] Data), long>();
        var rng = new Random(719);
        int[,] delivered = new int[4, 4], matched = new int[4, 4];
        int injectedLoss = 0, total = 0;
        var rates = new HashSet<int>();
        long start = Environment.TickCount64;
        long nextProbe = start, nextBlock = start + 200;
        while (Environment.TickCount64 - start < 12800)
        {
            long now = Environment.TickCount64;
            if (now >= nextProbe)
            {
                for (int i = 0; i < 4; i++)
                {
                    var room = clients[i].Room;
                    foreach (var peer in room.Peers.Values)
                        network.Enqueue((i, (int)peer.Id, peer.Probe(room.Epoch)), now + rng.Next(8, 21));
                }
                nextProbe += 400;
            }
            while (network.TryPeek(out _, out long arrival) && arrival <= now)
            {
                var (from, to, packet) = network.Dequeue();
                var target = clients[to];
                var receiver = target.Room.Peers[(ulong)from];
                if (receiver.Accept(packet, target.Room.Epoch, now) == Kind.Voice)
                    target.Decoders[from].Write(packet[Wire.Header..]);
            }

            for (int i = 0; i < 4; i++)
            {
                var client = clients[i];
                var room = client.Room;
                room.Expire(now);
                room.Input(now, now - start is >= 150 and < 12300, true, true);
                if (room.Mic.Live && now >= nextBlock && now - start < 12200)
                {
                    int rate = room.Bitrate(now);
                    rates.Add(rate);
                    client.Encoder.Write((client.Tone, rate, now));
                }
                while (client.Encoder.Read(out var frame))
                {
                    foreach (var peer in room.Peers.Values)
                    {
                        if (!room.Mic.Live || !peer.CanSend(frame.At, now)) continue;
                        var packet = peer.Media(room.Epoch, frame.Data);
                        if (now - start < 4500 && rng.NextDouble() < .27) { injectedLoss++; continue; }
                        network.Enqueue((i, (int)peer.Id, packet), now + rng.Next(8, 21));
                    }
                }
                foreach (var decoder in client.Decoders.Values)
                while (decoder.Read(out var sample))
                {
                    delivered[i, sample.Sender]++;
                    if (StrongestTone(sample.Audio) == sample.Sender) matched[i, sample.Sender]++;
                    total++;
                }
            }
            if (now >= nextBlock) nextBlock = Math.Max(nextBlock + 20, now);
            Thread.Sleep(2);
        }
        if (rates.Count != 3 || clients.Any(c => c.Room.Bitrate(Environment.TickCount64) != 24 || c.Room.Mic.Live))
            throw new Exception("Bitrate recovery or PTT release failed");
        for (int i = 0; i < 4; i++)
        foreach (var (remote, decoder) in clients[i].Decoders)
        {
            if (decoder.Failures > 0 || clients[i].Encoder.Failures > 0 ||
                delivered[i, remote] < 420 || matched[i, remote] < delivered[i, remote] * .95)
                throw new Exception($"Path {remote} → {i} only matched {matched[i, remote]}/{delivered[i, remote]} frames");
        }
        Console.WriteLine($"PASS paced 12-stream run: {total} decoded, {injectedLoss} discarded by network simulation, 24→16→8→24 kbps");
    }
}
