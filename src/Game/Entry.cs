using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace Spire2Voice;

[ModInitializer(nameof(Initialize))]
public static class Entry
{
    public static void Initialize()
    {
        GD.Print("[Spire2Voice] loading 0.1.0");
        Callable.From(Attach).CallDeferred();
    }

    private static void Attach()
    {
        try
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            GD.Print($"[Spire2Voice] attached inputEnabled={ProjectSettings.GetSetting("audio/driver/enable_input")} mixHz={AudioServer.GetMixRate()}");
            var owner = new Node { Name = "Spire2Voice", ProcessMode = Node.ProcessModeEnum.Always };
            tree.Root.AddChild(owner);
            if (OS.GetCmdlineUserArgs().Contains("--spire2voice-local-test"))
                new LocalTest(tree, owner).Attach();
            else
                new Call(tree, owner, OS.GetCmdlineUserArgs().Contains("--spire2voice-probe")).Attach();
        }
        catch (Exception error) { GD.PrintErr($"[Spire2Voice] startup failed: {error.GetType().Name}"); }
    }
}

// Explicit launch option only. This path never starts the network adapter.
internal sealed class LocalTest(SceneTree tree, Node owner)
{
    private readonly Capture input = new(owner);
    private readonly Speaker speaker = new(owner);
    private readonly Label label = new() { Position = new Vector2(40, 80) };
    private long start;
    private long deadline;
    private long nextReading;

    public void Attach()
    {
        var layer = new CanvasLayer { Layer = 98 };
        owner.AddChild(layer);
        layer.AddChild(label);
        label.AddThemeFontSizeOverride("font_size", 24);
        start = System.Environment.TickCount64 + 10000;
        deadline = start + 90000;
        tree.ProcessFrame += Tick;
        tree.Root.FocusExited += LostFocus;
    }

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
                label.Text = $"Spire2Voice • 耳机回放测试 / Headphones required • {(start - now) / 1000 + 1}s • Esc 取消";
                return;
            }
            if (!tree.Root.HasFocus()) { Finish("unfocused"); return; }
            if (now - start >= 5000) { Finish("finished"); return; }
            label.Text = $"Spire2Voice • 本地回放 / Mic test • {input.Level} • Esc 停止";
            input.Tick(now, 24, speaker.Feed);
            speaker.Tick(now, .25f);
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
        tree.Root.FocusExited -= LostFocus;
        input.Dispose();
        speaker.Dispose();
        label.Text = "Spire2Voice • 麦克风已关闭 / Mic off";
        GD.Print($"[Spire2Voice] test {result} {input.Stats} {speaker.Stats} inputRestored={ProjectSettings.GetSetting("audio/driver/enable_input")}");
        tree.CreateTimer(3).Timeout += label.QueueFree;
        if (OS.GetCmdlineUserArgs().Contains("--spire2voice-probe"))
        {
            try { new Call(tree, owner, true).Attach(); }
            catch (Exception e) { GD.PrintErr($"[Spire2Voice] observer failed: {e.GetType().Name}"); }
        }
    }
}
