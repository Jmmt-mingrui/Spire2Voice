using System.Buffers.Binary;
using System.Globalization;

namespace Spire2Voice;

// Lobby membership and sender identity come from Steam, never from this packet.
internal enum Kind : byte { Hello = 1, Voice = 2 }
internal enum Presence { Missing, Incompatible, Left, Connecting, Ready }

internal static class Wire
{
    public const string Key = "spire2voice";
    private const uint Signature = 0x01325653; // SV2, version 1
    public const int Header = 29;
    public const int MaxPayload = 256;
    public const int MaxPacket = Header + MaxPayload;
    public const int Expiry = 2200;
    public const int MediaLifetime = 150;

    // Probe-only clients must never make a normal client's microphone eligible.
    public static string Advertise(ulong epoch, bool probe = false) =>
        epoch == 0 ? "off" : probe ? $"p1:{epoch:x16}" : $"1:{epoch:x16}";

    public static Presence Parse(string? value, out ulong epoch, bool probe = false)
    {
        epoch = 0;
        if (string.IsNullOrEmpty(value)) return Presence.Missing;
        if (value == "off") return Presence.Left;
        string prefix = probe ? "p1:" : "1:";
        return value.Length == prefix.Length + 16 && value.StartsWith(prefix, StringComparison.Ordinal) &&
            ulong.TryParse(value.AsSpan(prefix.Length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out epoch) &&
            epoch != 0 ? Presence.Connecting : Presence.Incompatible;
    }

    public static byte[] Build(Kind kind, ulong source, ulong destination, uint sequence,
        uint received, ReadOnlySpan<byte> payload = default)
    {
        var data = new byte[Header + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(data, Signature);
        data[4] = (byte)kind;
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(5), source);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(13), destination);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(21), sequence);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(25), received);
        payload.CopyTo(data.AsSpan(Header));
        return data;
    }

    public static bool Read(ReadOnlySpan<byte> data, ulong source, ulong destination,
        out Kind kind, out uint sequence, out uint received)
    {
        kind = default;
        sequence = received = 0;
        if (data.Length is < Header or > MaxPacket || source == 0 || destination == 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(data) != Signature ||
            BinaryPrimitives.ReadUInt64LittleEndian(data[5..]) != source ||
            BinaryPrimitives.ReadUInt64LittleEndian(data[13..]) != destination) return false;

        kind = (Kind)data[4];
        sequence = BinaryPrimitives.ReadUInt32LittleEndian(data[21..]);
        received = BinaryPrimitives.ReadUInt32LittleEndian(data[25..]);
        return kind switch
        {
            Kind.Hello => data.Length == Header,
            Kind.Voice => data.Length > Header,
            _ => false
        };
    }
}

internal sealed class Peer(ulong id, ulong epoch)
{
    public readonly ulong Id = id;
    public readonly ulong Epoch = epoch;
    private long lastHello = -Wire.Expiry;
    private long readySince;
    private uint helloSeq, voiceSeq, sentHello, sentVoice;
    private long window;
    private int packets;
    private uint reported, sentAtReport;
    public uint Received { get; private set; }
    public uint Probes { get; private set; }
    public uint LostProbes { get; private set; }
    public uint Duplicates { get; private set; }
    public int Degradation { get; private set; }

    public bool Ready(long now) => now - lastHello < Wire.Expiry;
    // A queued frame must not reach someone who joined or reconnected
    // while the encoder was processing it.
    public bool CanSend(long capturedAt, long now) =>
        Ready(now) && capturedAt >= readySince && capturedAt <= now && now - capturedAt <= Wire.MediaLifetime;

    public byte[] Probe(ulong local) => Wire.Build(Kind.Hello, local, Epoch, ++sentHello, Received);
    public byte[] Media(ulong local, byte[] frame) => Wire.Build(Kind.Voice, local, Epoch, ++sentVoice, Received, frame);

    public Kind? Accept(byte[] data, ulong local, long now)
    {
        if (now - window >= 1000) { packets = 0; window = now; }
        if (++packets > 80 || !Wire.Read(data, Epoch, local, out var kind, out uint seq, out uint count))
            return null;

        ref uint previous = ref (kind == Kind.Hello ? ref helloSeq : ref voiceSeq);
        int distance = unchecked((int)(seq - previous));
        if (distance <= 0) { Duplicates++; return null; }
        if (kind == Kind.Hello)
        {
            if (helloSeq != 0) LostProbes += (uint)distance - 1;
            Probes++;
            if (!Ready(now)) readySince = now;
            lastHello = now;
            // Evaluate cumulative acknowledgements over at least one second of speech.
            if (sentVoice - sentAtReport >= 50 && count >= reported && count <= sentVoice)
            {
                double ratio = (double)(count - reported) / (sentVoice - sentAtReport);
                Degradation = Math.Clamp(Degradation + (ratio < 0.85 ? 1 : ratio > 0.95 ? -1 : 0), 0, 2);
                reported = count;
                sentAtReport = sentVoice;
            }
        }
        else
        {
            if (!Ready(now)) return null;
            Received++;
        }
        previous = seq;
        return kind;
    }
}
