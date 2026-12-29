// Makes the voice clips in P99RaidBot/Audio/Clips. Run from the repo folder:
//
//   dotnet run --project tools/GenerateClips                 all voices
//   dotnet run --project tools/GenerateClips -- us-man       just one
//
// The human voices come from Kokoro (Apache 2.0, https://huggingface.co/hexgrad/Kokoro-82M), which runs on this PC.
// The first run downloads its 320 MB model. To add a voice, add it to Speakers.cs and to the list below.

using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using KokoroSharp;
using KokoroSharp.Processing;
using P99RaidBot.Audio;

const int SourceRate = 24000;
const double LongestNumber = 0.9; // seconds, so numbers fit a 1-second delay

var kokoroVoices = new Dictionary<string, string>
{
    ["us-woman"] = "af_heart",
    ["us-man"] = "am_michael",
    ["british-woman"] = "bf_emma",
    ["british-man"] = "bm_george"
};

string[] ones = ["", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve",
    "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen", "twenty"];
var script = Enumerable.Range(1, 25).ToDictionary(n => $"{n}", n => n <= 20 ? ones[n] : $"twenty-{ones[n - 20]}");
script["joined"] = "Raid bot has joined";
script["starting"] = "Starting C H chain";
script["stopping"] = "Stopping C H chain";

var clipsFolder = Path.GetFullPath(Path.Combine("P99RaidBot", "Audio", "Clips"));
if (!Directory.Exists("P99RaidBot"))
{
    Console.Error.WriteLine("Run this from the repo folder.");
    return 1;
}

KokoroWavSynthesizer? kokoro = null;
foreach (var speaker in Speakers.All.Where(s => args.Length == 0 || args.Contains(s.Id)))
{
    var folder = Directory.CreateDirectory(Path.Combine(clipsFolder, speaker.Id)).FullName;
    var longest = 0.0;
    var fastest = 1.0f;
    foreach (var (name, text) in script)
    {
        // Speak faster, if needed, until a number is short enough.
        for (var speed = 1.0f; ; speed += 0.1f)
        {
            var clip = Polish(await SpeakAsync(speaker.Id, text, speed));
            var seconds = clip.Length / (double)SourceRate;
            if (char.IsDigit(name[0]) && seconds > LongestNumber && speed < 1.6f)
            {
                continue;
            }

            if (char.IsDigit(name[0]))
            {
                longest = Math.Max(longest, seconds);
                fastest = Math.Max(fastest, speed);
            }

            WriteWav(Path.Combine(folder, $"{name}.wav"), clip);
            break;
        }
    }

    Console.WriteLine($"{speaker.Name}: {script.Count} clips, longest number {longest:N2} s, top speed {fastest:N1}x");
}

return 0;

async Task<float[]> SpeakAsync(string speakerId, string text, float speed)
{
    byte[] pcm;
    if (kokoroVoices.TryGetValue(speakerId, out var voice))
    {
        kokoro ??= await LoadKokoroAsync();
        pcm = await kokoro.SynthesizeAsync($"{text}.", KokoroVoiceManager.GetVoice(voice), new KokoroTTSPipelineConfig { Speed = speed });
    }
    else
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The Windows voice can only be made on Windows.");
        }

        using var windows = new SpeechSynthesizer { Rate = 1 + (int)((speed - 1) * 10) };
        using var output = new MemoryStream();
        windows.SelectVoice("Microsoft David Desktop");
        windows.SetOutputToAudioStream(output, new SpeechAudioFormatInfo(SourceRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
        windows.Speak(text);
        pcm = output.ToArray();
    }

    var samples = new float[pcm.Length / 2];
    for (var i = 0; i < samples.Length; i++)
    {
        samples[i] = BitConverter.ToInt16(pcm, i * 2) / 32768f;
    }

    return samples;
}

static async Task<KokoroWavSynthesizer> LoadKokoroAsync()
{
    // Kokoro downloads its model to the current folder, so keep it out of the repo.
    var original = Directory.GetCurrentDirectory();
    var cache = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "p99raidbot-kokoro")).FullName;
    Directory.SetCurrentDirectory(cache);
    try
    {
        Console.WriteLine("Loading Kokoro (the first time downloads 320 MB)...");
        return new KokoroWavSynthesizer(Path.Combine(cache, await KokoroLoader.DownloadModelAsync()));
    }
    finally
    {
        Directory.SetCurrentDirectory(original);
    }
}

// Trims silence and evens out the loudness, so every clip starts on the beat and no voice is louder than another.
static float[] Polish(float[] samples)
{
    // Kokoro leaves faint noise around words, so measure loudness in 10 ms steps and compare it with the loudest one.
    // 1% at the start is low enough to keep soft openings such as the "th" in "three".
    const int step = SourceRate / 100;
    var steps = samples.Chunk(step).Select(c => Math.Sqrt(c.Average(s => (double)s * s))).ToArray();
    var loudest = steps.Max();
    if (loudest < 0.001)
    {
        throw new InvalidDataException("The voice produced silence.");
    }

    var first = Math.Max(0, Array.FindIndex(steps, s => s > loudest * 0.01) - 3) * step;
    var last = Math.Min(samples.Length, (Array.FindLastIndex(steps, s => s > loudest * 0.02) + 5) * step);
    var clip = samples[first..last];

    var loudness = Math.Sqrt(clip.Average(s => (double)s * s));
    var gain = Math.Min(0.12 / loudness, 0.95 / clip.Max(Math.Abs));
    var fade = SourceRate * 5 / 1000;
    for (var i = 0; i < clip.Length; i++)
    {
        var edge = Math.Min(1.0, Math.Min(i, clip.Length - 1 - i) / (double)fade);
        clip[i] = (float)(clip[i] * gain * edge);
    }

    return clip;
}

// Writes the format Discord plays: 48 kHz, 16-bit, stereo.
static void WriteWav(string file, float[] samples)
{
    const int channels = 2, rate = SourceRate * 2, bytesPerFrame = channels * 2;
    var length = samples.Length * 2 * bytesPerFrame;
    using var w = new BinaryWriter(File.Create(file));
    w.Write("RIFF"u8); w.Write(36 + length); w.Write("WAVEfmt "u8);
    w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * bytesPerFrame);
    w.Write((short)bytesPerFrame); w.Write((short)16);
    w.Write("data"u8); w.Write(length);

    for (var i = 0; i < samples.Length * 2; i++)
    {
        var sample = (short)Math.Clamp(Between(samples, i) * 32767, short.MinValue, short.MaxValue);
        w.Write(sample);
        w.Write(sample);
    }
}

// Doubles the sample rate: even positions are the original samples, odd ones are interpolated with a windowed sinc.
static double Between(float[] samples, int position)
{
    var index = position / 2;
    if (position % 2 == 0)
    {
        return samples[index];
    }

    const int reach = 12;
    double sum = 0;
    for (var k = -reach + 1; k <= reach; k++)
    {
        if (index + k >= 0 && index + k < samples.Length)
        {
            var x = Math.PI * (k - 0.5);
            sum += samples[index + k] * Math.Sin(x) / x * (0.5 + 0.5 * Math.Cos(x / reach));
        }
    }

    return sum;
}
