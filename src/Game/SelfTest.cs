using Godot;
using MegaCrit.Sts2.Core.Platform.Steam;

namespace Spire2Voice;

internal sealed class SelfTest(SceneTree tree, Node owner)
{
    private readonly SteamLink link = new();
    private readonly Room room = new();
    private readonly Dictionary<ulong, Teammate> members = [];
    private VoicePanel panel = null!;
    private long started, next, nextMedia;
    private readonly Codec<byte[], short[]> decoder = new(Audio.Decoder);
    private byte[]? synthetic;
    private int decoded;
    private int peak;
    private int sent, attempts;
    private ulong self;

    public void Attach()
    {
        started = System.Environment.TickCount64;
        panel = new VoicePanel(owner, _ => { }, () => { }, () => { });
        tree.ProcessFrame += Tick;
    }

    private void Tick()
    {
        try
        {
            long now = System.Environment.TickCount64;
            if (!SteamInitializer.Initialized)
            {
                if (now - started > 30000) Finish("Steam unavailable");
                return;
            }
            // Let the startup asset load finish before timing unreliable packets.
            if (self == 0 && now - started < 12000) return;
            if (self == 0)
            {
                self = link.BeginSelfTest();
                short[] samples = new short[Audio.Samples];
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = (short)(8000 * Math.Sin(2 * Math.PI * 400 * i / Audio.Rate));
                synthetic = Audio.Encoder()((samples, 24));
                nextMedia = now + 1500;
                room.Change(1);
                room.Observe(self, room.Epoch);
                members[self] = new Teammate("Steam • Self", owner) { State = Presence.Connecting };
                started = now;
            }
            var loop = room.Peers[self];
            if (now >= next && sent < 30)
            {
                link.TestPacket(loop, room.Epoch);
                next = now + 300;
                sent++;
            }
            if (loop.Ready(now) && attempts < 250 && now >= nextMedia)
            {
                attempts++;
                link.TestPacket(loop, room.Epoch, synthetic);
                nextMedia = Math.Max(nextMedia + 20, now);
            }
            link.Pump(room.Epoch, room.Peers, now, (_, data) => decoder.Write(data));
            while (decoder.Read(out var pcm))
            {
                decoded++;
                foreach (short value in pcm) peak = Math.Max(peak, Math.Abs((int)value));
            }
            if (loop.Ready(now)) members[self].State = Presence.Ready;
            panel.Update(room, members, now, true, true, false, false, 24);
            if (now - started > 14000)
                Finish($"received={loop.Probes} gaps={loop.LostProbes} duplicates={loop.Duplicates}");
        }
        catch (Exception ex) { Finish(ex.GetType().Name); }
    }

    private void Finish(string result)
    {
        tree.ProcessFrame -= Tick;
        panel.Hide();
        foreach (var person in members.Values) person.Dispose();
        decoder.Dispose();
        GD.Print($"[Spire2Voice] Steam self test sent={sent} errors={link.SendErrors} lastError={link.LastError} expired={link.Expired} " +
            $"unknown={link.Unrecognized} invalid={link.Invalid} {result} synthetic={link.Sent} decoded={decoded} peak={peak}");
        if (self != 0) link.Close(self);
    }
}
