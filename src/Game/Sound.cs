using Godot;

namespace Spire2Voice;

internal sealed class Capture() : IDisposable
{
    private const string Enable = "audio/driver/enable_input";
    private AudioStreamMicrophone? microphone;
    private AudioStreamPlayback? source;
    private bool restoreInput;
    private long nextBlock;
    private long lastSignal;
    private long openingMs;
    private int skipped;
    private int block;
    private string[] devices = [];
    private long nextDeviceCheck;
    private bool signal;
    private readonly Codec<(short[] Pcm, int Kbps, long At), (byte[] Data, long At)> encoder = new(() =>
    {
        var encode = Audio.Encoder();
        return input => (encode((input.Pcm, input.Kbps)), input.At);
    });
    private int baselineErrors;
    public bool Active => source != null;
    public int Frames { get; private set; }
    public int Level { get; private set; }
    public int Peak { get; private set; }
    public string Stats => $"mixHz={block * 50} openMs={openingMs} frames={Frames} skipped={skipped} peak={Peak} encodeP95ms={encoder.P95:F2} queuePeak={encoder.Peak} dropped={encoder.Dropped} errors={encoder.Failures}";
    public double Cost => encoder.P95;
    public int Dropped => encoder.Dropped;

    private void Start(long now)
    {
        restoreInput = !ProjectSettings.GetSetting(Enable).AsBool();
        if (restoreInput) ProjectSettings.SetSetting(Enable, true);
        // Pull exactly one stream. A bus effect can receive several stereo pairs
        // per mix interval on surround systems, interleaving them into its buffer.
        microphone = new AudioStreamMicrophone();
        source = microphone.InstantiatePlayback();
        source.Start();
        openingMs = System.Environment.TickCount64 - now;
        now = System.Environment.TickCount64;
        nextBlock = now + 20;
        lastSignal = now;
        block = (int)Math.Round(AudioServer.GetMixRate() / 50);
        devices = AudioServer.GetInputDeviceList();
        nextDeviceCheck = now + 250;
        signal = false;
        baselineErrors = encoder.Failures;
    }

    public void Tick(long now, int bitrate, Action<byte[], long> send)
    {
        if (!Active) { Start(now); return; }
        if (!source!.IsPlaying() || now >= nextDeviceCheck && !AudioServer.GetInputDeviceList().SequenceEqual(devices))
            throw new InvalidOperationException("Microphone changed");
        if (now >= nextDeviceCheck) nextDeviceCheck = now + 250;
        if (encoder.Failures != baselineErrors) throw new InvalidOperationException("Encoder failed");
        // A stalled main thread must not replay old audio on recovery.
        if (now - nextBlock > 500) throw new InvalidOperationException("Capture suspended");
        if (now - nextBlock >= 100)
        {
            int stale = (int)((now - nextBlock) / 20);
            source.MixAudio(1, block * stale);
            skipped += stale;
            nextBlock += stale * 20;
            encoder.Reset();
        }
        while (now >= nextBlock)
        {
            long capturedAt = nextBlock - 20;
            nextBlock += 20;
            var input = source.MixAudio(1, block);
            if (input.Length != block) throw new InvalidOperationException("No microphone input");
            var samples = new short[Audio.Samples];
            int peak = 0;
            // Average each interval of the engine mix into one mono voice sample.
            for (int n = 0; n < samples.Length; n++)
            {
                int from = n * block / samples.Length;
                int end = Math.Max(from + 1, (n + 1) * block / samples.Length);
                float total = 0;
                for (int k = from; k < end; k++) total += (input[k].X + input[k].Y) * .5f;
                int value = (int)(Math.Clamp(total / (end - from), -1f, 1f) * short.MaxValue);
                peak = Math.Max(peak, Math.Abs(value));
                samples[n] = (short)value;
            }
            Level = peak;
            Peak = Math.Max(peak, Peak);
            if (peak > 0) lastSignal = now;
            signal |= peak > 0;
            Frames++;
            // A disabled device can return all zeros. Do not send those as speech.
            if (signal) encoder.Write((samples, bitrate, capturedAt));
        }
        if (now - lastSignal > 3000) throw new InvalidOperationException("No input signal");
        while (encoder.Read(out var frame)) send(frame.Data, frame.At);
    }

    public void Stop()
    {
        encoder.Reset();
        Level = 0;
        try
        {
            source?.Stop();
        }
        finally
        {
            if (restoreInput) ProjectSettings.SetSetting(Enable, false);
            restoreInput = false;
            source?.Dispose();
            source = null;
            microphone?.Dispose();
            microphone = null;
        }
    }

    public void Dispose()
    {
        Stop();
        encoder.Dispose();
    }
}

internal sealed class Speaker(Node parent) : IDisposable
{
    private readonly Codec<byte[], short[]> decoder = new(Audio.Decoder);
    private AudioStreamPlayer? player;
    private AudioStreamGeneratorPlayback? stream;
    private readonly Vector2[] stereo = new Vector2[Audio.Samples];
    public int Played { get; private set; }
    private int full;
    private int peak;
    public long SpeakingUntil { get; private set; }
    public string Stats => $"skips={stream?.GetSkips()} played={Played} full={full} decodedPeak={peak} decodeP95ms={decoder.P95:F2} queuePeak={decoder.Peak} dropped={decoder.Dropped} errors={decoder.Failures}";

    public void Feed(byte[] data) => decoder.Write(data);

    public void Tick(long now, float gain)
    {
        while (decoder.Read(out short[] samples))
        {
            if (player == null)
            {
                player = new AudioStreamPlayer
                {
                    MixTarget = AudioStreamPlayer.MixTargetEnum.Surround,
                    Stream = new AudioStreamGenerator
                    {
                        MixRateMode = AudioStreamGenerator.AudioStreamGeneratorMixRate.Custom,
                        MixRate = Audio.Rate, BufferLength = .08f
                    }
                };
                parent.AddChild(player);
                player.Play();
                stream = (AudioStreamGeneratorPlayback)player.GetStreamPlayback();
            }
            bool audible = false;
            for (int i = 0; i < samples.Length; i++)
            {
                peak = Math.Max(peak, Math.Abs((int)samples[i]));
                float value = Math.Clamp(samples[i] * gain / 32768f, -1f, 1f);
                audible |= Math.Abs(value) > .004f;
                stereo[i] = new Vector2(value, value);
            }
            if (stream!.PushBuffer(stereo))
            {
                Played++;
                if (audible) SpeakingUntil = now + 240;
            }
            else full++;
        }
    }

    public void Silence()
    {
        decoder.Reset();
        SpeakingUntil = 0;
        player?.Stop();
        player?.QueueFree();
        player = null;
        stream = null;
    }

    public void Dispose()
    {
        Silence();
        decoder.Dispose();
    }
}
