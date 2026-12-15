using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace Spire2Voice;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    public static void Initialize()
    {
        GD.Print($"[Spire2Voice] loading {typeof(Entry).Assembly.GetName().Version?.ToString(3)}");
        Callable.From(Attach).CallDeferred();
    }

    private static void Attach()
    {
        try
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            GD.Print($"[Spire2Voice] attached inputEnabled={ProjectSettings.GetSetting("audio/driver/enable_input")} mixHz={AudioServer.GetMixRate()} channels={AudioServer.GetBusChannels(0)}");
            var owner = new Node { Name = "Spire2Voice", ProcessMode = Node.ProcessModeEnum.Always };
            tree.Root.AddChild(owner);
            if (OS.GetCmdlineUserArgs().Contains("--spire2voice-self-test"))
                new SelfTest(tree, owner).Attach();
            else if (OS.GetCmdlineUserArgs().Contains("--spire2voice-local-test"))
                new LocalTest(tree, owner).Attach();
            else
                new Call(tree, owner, OS.GetCmdlineUserArgs().Contains("--spire2voice-probe")).Attach();
        }
        catch (Exception error) { GD.PrintErr($"[Spire2Voice] startup failed: {error.GetType().Name}"); }
    }
}

// Explicit launch option only. The test does not submit any media to Steam.
internal sealed class LocalTest(SceneTree tree, Node owner)
{
    private readonly Capture input = new();
    private Speaker speaker = new(owner);
    private readonly Label label = new() { Position = new Vector2(40, 80) };
    private static bool observerAttached;
    private static bool repeatHeld;
    private long start;
    private long deadline;
    private long nextReading;
    private bool playedTone;
    private float maxOutput = -200;
    private int toneFrames;

    private void Chime()
    {
        // A quiet 440 Hz WAV followed by 660 Hz through the real voice decoder.
        var data = new byte[Audio.Rate];
        for (int i = 0; i < data.Length / 2; i++)
        {
            short value = (short)(3500 * Math.Sin(2 * Math.PI * 440 * i / Audio.Rate));
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 2), value);
        }
        var player = new AudioStreamPlayer
        {
            MixTarget = AudioStreamPlayer.MixTargetEnum.Surround,
            Stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Audio.Rate, Data = data }
        };
        owner.AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
        playedTone = true;
    }

    private readonly Lazy<Func<(short[], int), byte[]>> tone = new(Audio.Encoder);
    private void SecondTone(long now)
    {
        while (toneFrames < 25 && now - start >= -2000 + toneFrames * 20)
        {
            short[] pcm = new short[Audio.Samples];
            for (int j = 0; j < pcm.Length; j++)
                pcm[j] = (short)(9000 * Math.Sin(2 * Math.PI * 660 * (toneFrames * pcm.Length + j) / Audio.Rate));
            speaker.Feed(tone.Value((pcm, 24)));
            toneFrames++;
        }
        speaker.Tick(now, .4f);
    }

    private void Meter()
    {
        for (int channel = 0; channel < AudioServer.GetBusChannels(0); channel++)
            maxOutput = Math.Max(maxOutput, AudioServer.GetBusPeakVolumeLeftDb(0, channel));
    }

    public void Attach()
    {
        var layer = new CanvasLayer { Layer = 98 };
        owner.AddChild(layer);
        layer.AddChild(label);
        label.AddThemeFontSizeOverride("font_size", 24);
        start = System.Environment.TickCount64 + 10000;
        deadline = start + 90000;
        tree.ProcessFrame += Tick;
        owner.TreeExiting += Cancel;
        tree.Root.FocusExited += LostFocus;
    }

    private void Cancel() => Finish("exiting");

    private void LostFocus()
    {
        if (input.Active) Finish("focus lost");
    }

    private void Tick()
    {
        try
        {
            long now = System.Environment.TickCount64;
            if (now > deadline || Input.IsKeyPressed(Key.Escape)) { Finish("cancelled"); return; }
            if (!tree.Root.HasFocus() && !input.Active)
            {
                label.Text = "Spire2Voice • 等待窗口聚焦 / Waiting for focus • Esc 取消";
                start = now + 10000;
                return;
            }
            if (now < start)
            {
                if (now >= start - 3200 && !playedTone)
                {
                    GD.Print($"[Spire2Voice] master muted={AudioServer.IsBusMute(0)} db={AudioServer.GetBusVolumeDb(0)} defaultOutput={AudioServer.OutputDevice == "Default"}");
                    Chime();
                }
                if (playedTone) Meter();
                if (now >= start - 2000) SecondTone(now);
                label.Text = $"Spire2Voice • 耳机回放测试 / Headphones required • {(start - now) / 1000 + 1}s • Esc 取消";
                return;
            }
            if (!tree.Root.HasFocus()) { Finish("unfocused"); return; }
            if (now - start >= 5000) { Finish("finished"); return; }
            label.Text = $"Spire2Voice • 本地回放 / Mic test • {input.Level} • Esc 停止";
            if (!input.Active)
            {
                GD.Print($"[Spire2Voice] chime outputDb={maxOutput:F1} {speaker.Stats}");
                speaker.Dispose();
                speaker = new(owner);
                maxOutput = -200;
            }
            Meter();
            input.Tick(now, 24, (data, _) => speaker.Feed(data));
            speaker.Tick(now, .4f);
            if (now >= nextReading)
            {
                GD.Print($"[Spire2Voice] local check {input.Stats} {speaker.Stats}");
                nextReading = now + 1000;
            }
        }
        catch (Exception e) { Finish(e.GetType().Name + " " + e.Message); }
    }

    private void Finish(string result)
    {
        tree.ProcessFrame -= Tick;
        owner.TreeExiting -= Cancel;
        tree.Root.FocusExited -= LostFocus;
        var playback = speaker.Stats;
        input.Dispose();
        speaker.Dispose();
        label.Text = "Spire2Voice • 麦克风已关闭 / Mic off";
        GD.Print($"[Spire2Voice] test {result} {input.Stats} {playback} outputDb={maxOutput:F1} inputRestored={ProjectSettings.GetSetting("audio/driver/enable_input")}");
        if (result == "exiting") return;
        label.Text += "  •  F8 重试 / Retry";
        tree.CreateTimer(5).Timeout += label.GetParent().QueueFree;
        tree.ProcessFrame += Retry;
        if (!observerAttached && OS.GetCmdlineUserArgs().Contains("--spire2voice-probe"))
        {
            try { observerAttached = true; new Call(tree, owner, true).Attach(); }
            catch (Exception e) { GD.PrintErr($"[Spire2Voice] observer failed: {e.GetType().Name}"); }
        }
    }

    private void Retry()
    {
        bool key = Input.IsKeyPressed(Key.F8);
        bool pressed = key && !repeatHeld;
        repeatHeld = key;
        if (!pressed || !tree.Root.HasFocus()) return;
        tree.ProcessFrame -= Retry;
        new LocalTest(tree, owner).Attach();
    }
}
