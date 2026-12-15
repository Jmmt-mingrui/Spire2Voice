using System.Security.Cryptography;

namespace Spire2Voice;

// A leave decision survives a reconnect to the same game. A new epoch is
// published on every join, even if Steam reused the lobby and player IDs.
internal sealed class Room
{
    private ulong optedOut;
    private readonly Dictionary<ulong, Peer> peers = [];
    public IReadOnlyDictionary<ulong, Peer> Peers => peers;
    public ulong Lobby { get; private set; }
    public ulong Epoch { get; private set; }
    public bool Joined => Epoch != 0;
    public Microphone Mic { get; } = new();
    public event Action<ulong>? Removed;
    public event Action? Stopped;

    public void Change(ulong lobby)
    {
        if (lobby == Lobby) return;
        Clear();
        Lobby = lobby;
        if (lobby != 0 && lobby != optedOut) Join();
    }

    public void Join()
    {
        if (Lobby == 0 || Joined) return;
        optedOut = 0;
        do Epoch = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)); while (Epoch == 0);
    }

    public void Leave()
    {
        optedOut = Lobby;
        Clear();
    }

    private void Clear()
    {
        Epoch = 0;
        Stop();
        foreach (var id in peers.Keys.ToArray()) Remove(id);
    }

    public void Stop()
    {
        Mic.Stop();
        Stopped?.Invoke();
    }

    public void Remove(ulong id)
    {
        if (!peers.Remove(id)) return;
        Removed?.Invoke(id);
        if (peers.Count == 0) Stop();
    }

    public void Observe(ulong id, ulong epoch)
    {
        if (!Joined) return;
        if (peers.TryGetValue(id, out var old) && old.Epoch == epoch) return;
        Remove(id);
        if (epoch != 0 && peers.Count < 3) peers.Add(id, new Peer(id, epoch));
    }

    public int Bitrate(long now)
    {
        int severity = 0;
        foreach (var peer in peers.Values)
            if (peer.Ready(now)) severity = Math.Max(severity, peer.Degradation);
        return severity switch { 0 => 24, 1 => 16, _ => 8 };
    }

    // Run before incoming hellos are applied. Resuming a timed-out connection
    // during this very frame must not preserve a live toggle.
    public void Expire(long now)
    {
        if (Mic.Live && !peers.Values.Any(peer => peer.Ready(now))) Stop();
    }

    public void Input(long now, bool key, bool focused, bool enabled)
    {
        bool wasLive = Mic.Live;
        if (!focused) Mic.RequireRelease();
        Mic.Update(key, Joined && focused && enabled && peers.Values.Any(peer => peer.Ready(now)));
        if (wasLive && !Mic.Live) Stopped?.Invoke();
    }
}
