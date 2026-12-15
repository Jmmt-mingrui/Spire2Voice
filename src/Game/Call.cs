using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using Steamworks;

namespace Spire2Voice;

internal sealed class Teammate(string name, Node owner) : IDisposable
{
    public string Name { get; } = name;
    public Speaker Output { get; } = new(owner);
    public Presence State { get; set; }
    public int Volume { get; set; } = 100;
    public bool Muted { get; set; }
    public void Dispose() => Output.Dispose();
}

internal sealed class Call(SceneTree tree, Node owner, bool probe)
{
    private readonly SteamLink link = new(probe);
    private readonly Room room = new();
    private readonly Capture capture = new();
    private readonly Dictionary<ulong, Teammate> people = [];
    private VoicePanel panel = null!;
    private long nextProbe, nextStatus, nextHealth;
    private int previousDrops;
    private bool suspended;
    private bool faulted;
    private int overload;
    private long lastFrame;

    public void Attach()
    {
        panel = new VoicePanel(owner, ChangeMode, Toggle, Stop);
        room.Stopped += capture.Stop;
        room.Removed += id =>
        {
            if (people.TryGetValue(id, out var person)) person.Output.Silence();
            link.Close(id);
        };
        new Harmony("Spire2Voice.Lobby").PatchAll(typeof(Entry).Assembly);
        tree.ProcessFrame += Tick;
        tree.Root.FocusExited += LoseFocus;
        owner.TreeExiting += Shutdown;
        GD.Print($"[Spire2Voice] lobby observer ready probe={probe}");
    }

    private void Stop() => room.Stop();

    private void LoseFocus()
    {
        room.Mic.RequireRelease();
        Stop();
    }

    private void ChangeMode(TalkMode mode)
    {
        Stop();
        room.Mic.SetMode(mode);
        suspended = false;
        overload = 0;
    }

    private void Toggle()
    {
        if (room.Joined) room.Leave();
        else room.Join();
        nextProbe = 0;
        if (room.Lobby != 0 && link.Lobby.m_SteamID == room.Lobby)
            link.Advertise(room.Epoch);
    }

    private void Reset(ulong id)
    {
        room.Change(id);
        foreach (var person in people.Values) person.Dispose();
        people.Clear();
        panel.Hide();
        nextProbe = nextStatus = nextHealth = 0;
        if (id != 0) link.Advertise(room.Epoch);
    }

    private void Discover(long now)
    {
        foreach (ulong id in people.Keys)
        {
            if (link.Members.Contains(id)) continue;
            room.Remove(id);
            people[id].Dispose();
            people.Remove(id);
        }
        foreach (ulong id in link.Members)
        {
            if (!people.TryGetValue(id, out var person))
            {
                string name = SteamFriends.GetFriendPersonaName(new CSteamID(id));
                person = people[id] = new Teammate(name, owner);
            }
            var state = link.PresenceOf(id, out ulong remote);
            room.Observe(id, state == Presence.Connecting ? remote : 0);
            if (room.Peers.TryGetValue(id, out var peer))
            {
                if (now >= nextProbe) link.Send(peer, peer.Probe(room.Epoch), true);
                if (peer.Ready(now)) state = Presence.Ready;
            }
            if (person.State == Presence.Ready && state != Presence.Ready) person.Output.Silence();
            person.State = state;
        }
        if (now >= nextProbe) nextProbe = now + 400;
    }

    private void Receive(ulong id, byte[] frame)
    {
        var target = people[id];
        if (!probe && room.Joined && !target.Muted && target.Volume > 0) target.Output.Feed(frame);
    }

    private void Send(byte[] data, long capturedAt)
    {
        long now = System.Environment.TickCount64;
        if (!room.Mic.Live || !tree.Root.HasFocus() || LobbyWatch.Current(now).m_SteamID != room.Lobby) return;
        foreach (var peer in room.Peers.Values)
            if (peer.CanSend(capturedAt, now)) link.Send(peer, peer.Media(room.Epoch, data), false);
    }

    private void Tick()
    {
        try { Process(); }
        catch (Exception e)
        {
            // Stop touching the game's network if a platform API failed.
            tree.ProcessFrame -= Tick;
            Stop();
            foreach (var person in people.Values) person.Dispose();
            people.Clear();
            panel.Hide();
            GD.PrintErr($"[Spire2Voice] voice disabled: {e.GetType().Name}");
        }
    }

    private void Process()
    {
        long now = System.Environment.TickCount64;
        if (now - lastFrame > 500) Stop();
        lastFrame = now;
        bool key = Input.IsKeyPressed(Key.V);
        if (!link.Refresh(now))
        {
            if (room.Lobby != 0) Reset(0);
            room.Input(now, key, false, false);
            return;
        }
        if (room.Lobby != link.Lobby.m_SteamID) Reset(link.Lobby.m_SteamID);
        Discover(now);
        room.Expire(now);
        if (room.Joined) link.Pump(room.Epoch, room.Peers, now, Receive);
        bool focus = tree.Root.HasFocus() && tree.Root.GuiGetFocusOwner() is not (LineEdit or TextEdit);
        room.Input(now, key, focus, !probe && !suspended);
        int bitrate = room.Bitrate(now);
        if (room.Mic.Live)
        {
            try { capture.Tick(now, bitrate, Send); }
            catch (Exception e)
            {
                ChangeMode(TalkMode.Listen);
                faulted = true;
                GD.PrintErr($"[Spire2Voice] input unavailable: {e.GetType().Name}");
            }
            if (now >= nextHealth)
            {
                nextHealth = now + 1000;
                overload = capture.Cost > 20 || capture.Dropped - previousDrops > 10 ? overload + 1 : 0;
                previousDrops = capture.Dropped;
                if (overload >= 3) { suspended = true; Stop(); }
            }
        }

        foreach (var person in people.Values)
            if (person.State == Presence.Ready && !person.Muted && person.Volume > 0)
                person.Output.Tick(now, person.Volume * .01f);

        if (room.Mic.Mode != TalkMode.Listen) faulted = false;
        bool chinese = LocManager.Instance?.Language is "zhs" or "zht";
        panel.Update(room, people, now, chinese, probe, faulted, suspended, bitrate);
        if (now >= nextStatus && probe)
        {
            nextStatus = now + 5000;
            GD.Print($"[Spire2Voice] probe members={people.Count + 1} peers={room.Peers.Count} " +
                $"received={room.Peers.Values.Sum(p => (long)p.Probes)} gaps={room.Peers.Values.Sum(p => (long)p.LostProbes)} " +
                $"duplicates={room.Peers.Values.Sum(p => (long)p.Duplicates)} rejected={link.Rejected} " +
                $"sendErrors={link.SendErrors} mediaSent={link.Sent} captured={capture.Frames}");
        }
    }

    private void Shutdown()
    {
        tree.ProcessFrame -= Tick;
        tree.Root.FocusExited -= LoseFocus;
        Reset(0);
        capture.Dispose();
    }
}
