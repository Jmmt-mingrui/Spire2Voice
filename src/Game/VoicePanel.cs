using Godot;
using MegaCrit.Sts2.Core.Combat;

namespace Spire2Voice;

internal sealed class VoicePanel
{
    private readonly PanelContainer panel = new() { Visible = false };
    private readonly VBoxContainer details = new();
    private readonly Button header;
    private readonly Button mode;
    private readonly Button leave;
    private readonly Button stop;
    private readonly Label hint;
    private readonly List<Row> rows = [];
    private bool expanded;
    private bool combat;
    private TalkMode current;
    private bool zh;
    private long nextUpdate;
    private bool live;

    private static Button AddButton(Control parent, Action pressed)
    {
        var button = new Button { FocusMode = Control.FocusModeEnum.None, Flat = true };
        button.AddThemeFontSizeOverride("font_size", 18);
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    private static Label AddLabel(Control parent, int size = 16)
    {
        var label = new Label();
        label.AddThemeFontSizeOverride("font_size", size);
        parent.AddChild(label);
        return label;
    }

    public VoicePanel(Node owner, Action<TalkMode> select, Action toggle, Action closeMic)
    {
        var layer = new CanvasLayer { Layer = 90 };
        owner.AddChild(layer);
        layer.AddChild(panel);
        panel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        panel.GrowHorizontal = Control.GrowDirection.Begin;
        panel.OffsetRight = -18;
        panel.OffsetTop = 116;
        var style = new StyleBoxFlat
        {
            BgColor = new Color("141c29ef"),
            BorderColor = new Color("607586"),
            ContentMarginLeft = 10, ContentMarginRight = 10,
            ContentMarginTop = 5, ContentMarginBottom = 5,
        };
        style.SetCornerRadiusAll(9);
        style.SetBorderWidthAll(1);
        panel.AddThemeStyleboxOverride("panel", style);
        var column = new VBoxContainer();
        panel.AddChild(column);
        header = AddButton(column, () => { expanded = !expanded; nextUpdate = 0; });
        column.AddChild(details);
        var buttons = new HBoxContainer();
        details.AddChild(buttons);
        mode = AddButton(buttons, () => select((TalkMode)(((int)current + 1) % 3)));
        stop = AddButton(buttons, closeMic);
        leave = AddButton(buttons, toggle);
        hint = AddLabel(details);
        hint.Modulate = new Color("aaceed");
        for (int i = 0; i < 3; i++) rows.Add(new Row(details));
    }

    public void Hide()
    {
        panel.Visible = expanded = false;
        nextUpdate = 0;
        foreach (var row in rows) row.Clear();
    }

    private string T(string chinese, string english) => zh ? chinese : english;

    public void Update(Room room, Dictionary<ulong, Teammate> people, long now,
        bool chinese, bool probe, bool faulted, bool suspended, int bitrate)
    {
        if (now < nextUpdate && room.Mic.Live == live && room.Mic.Mode == current) return;
        nextUpdate = now + 100;
        zh = chinese;
        live = room.Mic.Live;
        current = room.Mic.Mode;
        bool fighting = CombatManager.Instance?.IsInProgress == true;
        if (fighting && !combat) expanded = false;
        combat = fighting;
        panel.Visible = true;
        details.Visible = expanded;
        mode.Visible = room.Joined && !probe;
        stop.Visible = live;
        stop.Text = T("关麦", "Mic off");
        leave.Text = room.Joined ? T("退出语音", "Leave voice") : T("加入语音", "Join voice");
        mode.Text = current switch
        {
            TalkMode.Hold => T("按住 V 发言", "Hold V"),
            TalkMode.Toggle => T("V 开关麦", "Toggle V"),
            _ => T("仅收听", "Listen only")
        };
        mode.TooltipText = T("切换发言模式，切换时关麦", "Cycle mic mode and close mic");
        string state = !room.Joined ? T("已退出语音", "Voice off") :
            probe ? T("网络测试", "Network test") :
            suspended ? T("语音已暂停", "Mic paused") :
            live ? T("● 正在发言", "● Mic live") :
            faulted ? T("无输入 · 仅收听", "No input · Listening") : mode.Text;
        var speaking = people.Values.Where(p => p.Output.SpeakingUntil > now).Select(p => Shorten(p.Name));
        header.Text = string.Join("  ·  ", speaking.Prepend(state)) + (expanded ? "  −" : "  +");
        header.Modulate = live ? new Color("ffab85") : new Color("b6e7e3");
        if (expanded)
        {
            hint.Text = !room.Joined ? T("只保留游戏连接", "Still in game") :
                probe ? T("仅发送测试消息，不采集声音", "Test messages only • mic disabled") :
                faulted ? T("检查输入设备与权限，切换模式重试", "Check mic access, then change mode") :
                suspended ? T("处理超时，切换模式恢复", "Audio overload • change mode to retry") :
                T($"本地静音不影响对方听到你  ·  {bitrate} kbps", $"Muted players can hear you  ·  {bitrate} kbps");
            int i = 0;
            foreach (var person in people.Values) rows[i++].Show(person, this, now, room.Joined && !probe);
            while (i < rows.Count) rows[i++].Clear();
        }
        panel.ResetSize();
    }

    private static string Shorten(string name)
    {
        string clean = new(name.Where(c => !char.IsControl(c)).Take(15).ToArray());
        return clean.TrimEnd().TrimEnd(clean.Length > 0 && char.IsHighSurrogate(clean[^1]) ? clean[^1] : '\0');
    }

    private sealed class Row
    {
        private readonly VBoxContainer box = new();
        private readonly Label name;
        private readonly Label volume;
        private readonly HSlider slider = new()
        {
            MinValue = 0, MaxValue = 200, Step = 5, FocusMode = Control.FocusModeEnum.None,
            CustomMinimumSize = new Vector2(165, 22)
        };
        private readonly Button mute;
        private Teammate? person;

        public Row(Control parent)
        {
            parent.AddChild(box);
            name = AddLabel(box, 18);
            var controls = new HBoxContainer();
            box.AddChild(controls);
            controls.AddChild(slider);
            volume = AddLabel(controls);
            mute = AddButton(controls, () =>
            {
                if (person == null) return;
                person.Muted = !person.Muted;
                if (person.Muted) person.Output.Silence();
            });
            slider.ValueChanged += v =>
            {
                if (person == null) return;
                person.Volume = (int)v;
                if (v == 0) person.Output.Silence();
            };
        }

        public void Clear()
        {
            person = null;
            box.Visible = false;
        }

        public void Show(Teammate teammate, VoicePanel ui, long now, bool audio)
        {
            person = teammate;
            box.Visible = true;
            string state = teammate.State switch
            {
                Presence.Ready when teammate.Output.SpeakingUntil > now => ui.T("发言中", "Speaking"),
                Presence.Ready => ui.T("已连接", "Connected"),
                Presence.Connecting => ui.T("检测中", "Connecting"),
                Presence.Incompatible => ui.T("版本不兼容", "Incompatible"),
                Presence.Left => ui.T("已退出", "Left"),
                _ => ui.T("未发现", "Not detected")
            };
            name.Text = $"{Shorten(teammate.Name)}   ·   {state}";
            slider.GetParent<Control>().Visible = audio && teammate.State == Presence.Ready;
            slider.SetValueNoSignal(teammate.Volume);
            volume.Text = $"{teammate.Volume}%";
            mute.Text = teammate.Muted ? ui.T("取消静音", "Unmute") : ui.T("静音", "Mute");
        }
    }
}
