using Concentus.Enums;
using Concentus.Structs;
using System.Diagnostics;

namespace Spire2Voice;

// Only one codec thread per local or remote stream. Queues discard stale frames
// in both directions, including work already underway when the mic is closed.
internal sealed class Codec<TIn, TOut>(Func<Func<TIn, TOut>> factory) : IDisposable
{
    public const int MaxAge = 100;
    private readonly object gate = new();
    private readonly Queue<(TIn Frame, long At)> pending = new();
    private readonly Queue<(TOut Frame, long At)> ready = new();
    private int generation;
    private bool closed;
    private bool started;
    private int failures, dropped, peak, processed;
    private readonly Queue<double> timings = new();
    public int Failures => Volatile.Read(ref failures);
    public int Dropped => Volatile.Read(ref dropped);
    public int Peak => Volatile.Read(ref peak);
    public int Processed => Volatile.Read(ref processed);
    public double P95
    {
        get
        {
            lock (gate)
                return timings.Count == 0 ? 0 : timings.Order().ElementAt((int)Math.Ceiling(timings.Count * .95) - 1);
        }
    }

    public void Write(TIn frame)
    {
        lock (gate)
        {
            if (closed) return;
            if (!started)
            {
                started = true;
                new Thread(Run) { Name = "Spire2Voice codec", IsBackground = true }.Start();
            }
            if (pending.Count >= 5) { pending.Dequeue(); dropped++; }
            pending.Enqueue((frame, Environment.TickCount64));
            peak = Math.Max(peak, pending.Count);
            Monitor.Pulse(gate);
        }
    }

    public bool Read(out TOut frame)
    {
        lock (gate)
        {
            while (ready.TryDequeue(out var item))
            {
                if (Environment.TickCount64 - item.At <= MaxAge)
                {
                    frame = item.Frame;
                    return true;
                }
                dropped++;
            }
        }
        frame = default!;
        return false;
    }

    private void Run()
    {
        Func<TIn, TOut>? transform = null;
        int active = -1;
        while (true)
        {
            (TIn Frame, long At) item;
            int current;
            lock (gate)
            {
                while (!closed && pending.Count == 0) Monitor.Wait(gate);
                if (closed) return;
                current = generation;
                item = pending.Dequeue();
                if (Environment.TickCount64 - item.At > MaxAge) { dropped++; continue; }
            }
            try
            {
                if (current != active || transform == null)
                {
                    transform = factory();
                    active = current;
                }
                var start = Stopwatch.GetTimestamp();
                var result = transform(item.Frame);
                var cost = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                lock (gate)
                {
                    if (closed || generation != current) continue;
                    if (ready.Count >= 5) { ready.Dequeue(); dropped++; }
                    ready.Enqueue((result, item.At));
                    if (timings.Count == 512) timings.Dequeue();
                    timings.Enqueue(cost);
                    processed++;
                }
            }
            catch (Exception)
            {
                Interlocked.Increment(ref failures);
                transform = null;
            }
        }
    }

    public void Reset()
    {
        lock (gate)
        {
            generation++;
            pending.Clear();
            ready.Clear();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            closed = true;
            Reset();
            Monitor.Pulse(gate);
        }
    }
}

internal static class Audio
{
    public const int Rate = 16000;
    public const int Samples = Rate / 50;
    public static Func<(short[] Pcm, int Kbps), byte[]> Encoder()
    {
        var opus = new OpusEncoder(Rate, 1, OpusApplication.OPUS_APPLICATION_VOIP) { Complexity = 4 };
        var buffer = new byte[Wire.MaxPayload];
        return input =>
        {
            opus.Bitrate = input.Kbps * 1000;
            int size = opus.Encode(input.Pcm, 0, Samples, buffer, 0, buffer.Length);
            if (size <= 0) throw new InvalidDataException();
            return buffer[..size];
        };
    }

    public static Codec<(short[] Pcm, int Kbps, long At), (byte[] Data, long At)> CreateEncoderWorker() => new(() =>
    {
        var encode = Encoder();
        return input => (encode((input.Pcm, input.Kbps)), input.At);
    });

    public static Func<byte[], short[]> Decoder()
    {
        var opus = new OpusDecoder(Rate, 1);
        return data =>
        {
            if (data.Length is 0 or > Wire.MaxPayload) throw new InvalidDataException();
            var pcm = new short[Samples];
            if (opus.Decode(data, 0, data.Length, pcm, 0, Samples, false) != Samples)
                throw new InvalidDataException();
            return pcm;
        };
    }
}
