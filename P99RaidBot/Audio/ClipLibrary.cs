using System.Buffers.Binary;

namespace P99RaidBot.Audio;

/// <summary>The recorded voice clips, kept in memory in the exact format Discord.Net plays.</summary>
public sealed class ClipLibrary
{
    public const string Joined = "joined";
    public const string Starting = "starting";
    public const string Stopping = "stopping";

    public const int BytesPerSecond = 48000 * 2 * 2; // 48 kHz, 16-bit, stereo
    private const int BytesPerPacket = BytesPerSecond / 50; // Discord sends audio in 20 ms packets

    private static readonly string[] Names =
        [Joined, Starting, Stopping, .. Enumerable.Range(1, Chain.ChainState.NumberCount).Select(n => $"{n}")];

    private readonly Dictionary<(string Speaker, string Clip), byte[]> _clips = [];

    /// <summary>Loads every clip for every voice, so a missing one shows up at startup and not during a raid.</summary>
    public ClipLibrary(string folder)
    {
        foreach (var speaker in Speakers.All)
        {
            foreach (var name in Names)
            {
                _clips[(speaker.Id, name)] = ReadPcm(Path.Combine(folder, speaker.Id, $"{name}.wav"));
            }
        }
    }

    /// <summary>Gets a clip, in the default voice if a saved voice no longer exists.</summary>
    public byte[] Get(string speaker, string clip) =>
        _clips.TryGetValue((speaker, clip), out var pcm) ? pcm : _clips[(Speakers.Default, clip)];

    private static byte[] ReadPcm(string file)
    {
        var wav = File.ReadAllBytes(file);
        var formatOk = false;

        // A .wav is a 12-byte header followed by chunks: a 4-letter name, a size, then the data.
        for (var pos = 12; pos + 8 <= wav.Length;)
        {
            var name = wav.AsSpan(pos, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(pos + 4));
            var body = wav.AsSpan(pos + 8, Math.Min(size, wav.Length - pos - 8));

            if (name.SequenceEqual("fmt "u8))
            {
                formatOk = BinaryPrimitives.ReadInt16LittleEndian(body) == 1 // PCM
                    && BinaryPrimitives.ReadInt16LittleEndian(body[2..]) == 2 // stereo
                    && BinaryPrimitives.ReadInt32LittleEndian(body[4..]) == 48000
                    && BinaryPrimitives.ReadInt16LittleEndian(body[14..]) == 16; // bits
            }
            else if (name.SequenceEqual("data"u8) && formatOk)
            {
                // Pad to whole packets so the end of one clip can't spill into the next.
                var pcm = new byte[(body.Length + BytesPerPacket - 1) / BytesPerPacket * BytesPerPacket];
                body.CopyTo(pcm);
                return pcm;
            }

            pos += 8 + size + (size & 1);
        }

        throw new InvalidDataException($"{file} must be a 48 kHz, 16-bit, stereo PCM .wav file.");
    }
}
