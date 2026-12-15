using Godot;

namespace Spire2Voice;

internal sealed class Capture(Node parent) : IDisposable
{
    private const string Enable = "audio/driver/enable_input";
    private const string Bus = "Spire2Voice.Input";
    private AudioStreamPlayer? player;
    private AudioEffectCapture? effect;
    private bool restoreInput;
    private bool ownsBus;
    private int block;
    private string[] devices = [];
    private long nextDeviceCheck;
    private long started;
    private bool signal;
    private readonly Codec<(short[], int), byte[]> encoder = new(Audio.Encoder);
    public bool Active => player != null;
    public int Frames { get; private set; }
    public int Level { get; private set; }
    public int Peak { get; private set; }
    public string Stats => $"inputHz={block * 50} frames={Frames} peak={Peak} encodeP95ms={encoder.P95:F2} queuePeak={encoder.Peak} dropped={encoder.Dropped} errors={encoder.Failures}";
    public double Cost => encoder.P95;
    public int Dropped => encoder.Dropped;

    private void Start(long now)
    {
        if (AudioServer.GetBusIndex(Bus) >= 0) throw new InvalidOperationException("Input bus already in use");
        restoreInput = !ProjectSettings.GetSetting(Enable).AsBool();
        if (restoreInput) ProjectSettings.SetSetting(Enable, true);
        int index = AudioServer.BusCount;
        AudioServer.AddBus();
        AudioServer.SetBusName(index, Bus);
        ownsBus = true;
        // Capture precedes the bus mute. Never route the microphone directly to speakers.
        AudioServer.SetBusMute(index, true);
        effect = new AudioEffectCapture { BufferLength = .15f };
        AudioServer.AddBusEffect(index, effect);
        player = new AudioStreamPlayer { Bus = Bus, Stream = new AudioStreamMicrophone() };
        parent.AddChild(player);
        player.Play();
        block = (int)Math.Round(AudioServer.GetMixRate() / 50);
        devices = AudioServer.GetInputDeviceList();
        started = now;
        nextDeviceCheck = now + 250;
        signal = false;
    }

    public void Tick(long now, int bitrate, Action<byte[]> send)
    {
        if (!Active) Start(now);
        if (!player!.Playing || now >= nextDeviceCheck && !AudioServer.GetInputDeviceList().SequenceEqual(devices))
            throw new InvalidOperationException("Microphone changed");
        if (now >= nextDeviceCheck) nextDeviceCheck = now + 250;
        if (encoder.Failures > 0) throw new InvalidOperationException("Encoder failed");
        int available = effect!.GetFramesAvailable();
        if (available > 4 * block) effect.GetBuffer(available - 4 * block);
        for (int i = 0; i < 4 && effect.CanGetBuffer(block); i++)
        {
            var input = effect.GetBuffer(block);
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
            signal |= peak > 0;
            Frames++;
            // A disabled device can return all zeros. Do not send those as speech.
            if (signal) encoder.Write((samples, bitrate));
        }
        if (!signal && now - started > 3000) throw new InvalidOperationException("No input signal");
        while (encoder.Read(out byte[] data)) send(data);
    }

    public void Stop()
    {
        encoder.Reset();
        Level = 0;
        if (player != null)
        {
            player.Stop();
            player.QueueFree();
            player = null;
        }
        if (ownsBus)
        {
            int index = AudioServer.GetBusIndex(Bus);
            if (index > 0) AudioServer.RemoveBus(index);
            ownsBus = false;
        }
        effect?.Dispose();
        effect = null;
        if (restoreInput) ProjectSettings.SetSetting(Enable, false);
        restoreInput = false;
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
    public long SpeakingUntil { get; private set; }
    public string Stats => $"played={Played} decodeP95ms={decoder.P95:F2} queuePeak={decoder.Peak} dropped={decoder.Dropped} errors={decoder.Failures}";

    public void Feed(byte[] data) => decoder.Write(data);

    public void Tick(long now, float gain)
    {
        while (decoder.Read(out short[] samples))
        {
            if (player == null)
            {
                player = new AudioStreamPlayer
                {
                    Stream = new AudioStreamGenerator { MixRate = Audio.Rate, BufferLength = .08f }
                };
                parent.AddChild(player);
                player.Play();
                stream = (AudioStreamGeneratorPlayback)player.GetStreamPlayback();
            }
            bool audible = false;
            for (int i = 0; i < samples.Length; i++)
            {
                float value = Math.Clamp(samples[i] * gain / 32768f, -1f, 1f);
                audible |= Math.Abs(value) > .004f;
                stereo[i] = new Vector2(value, value);
            }
            if (stream!.PushBuffer(stereo))
            {
                Played++;
                if (audible) SpeakingUntil = now + 240;
            }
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
