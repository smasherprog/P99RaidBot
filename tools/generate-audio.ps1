# Regenerates the voice clips in P99RaidBot/Audio/Clips using the voices built into Windows.
# Run with Windows PowerShell:  powershell -File tools/generate-audio.ps1 [-Voice "Microsoft Zira Desktop"]
#
# You can replace any clip with your own recording. Clips must be 48 kHz, 16-bit, stereo PCM .wav files,
# and number clips should be under one second so they fit the shortest delay.
param(
    [string]$Voice = "Microsoft David Desktop",
    [int]$Rate = 1
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Speech
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Text;

public static class Clip
{
    const int BytesPerFrame = 4; // 16-bit stereo

    // Trims silence from both ends, raises the volume to a consistent peak, and writes a 48 kHz stereo .wav.
    public static double Save(byte[] pcm, string path)
    {
        int frames = pcm.Length / BytesPerFrame, first = -1, last = -1, peak = 1;
        for (int i = 0; i < frames; i++)
        {
            int level = Math.Abs((int)BitConverter.ToInt16(pcm, i * BytesPerFrame));
            peak = Math.Max(peak, level);
            // Low enough to keep soft openings such as the "th" in "three".
            if (level > 12) { if (first < 0) first = i; last = i; }
        }
        if (first < 0) throw new InvalidDataException("The clip is silent: " + path);

        first = Math.Max(0, first - 1440);           // keep 30 ms before
        last = Math.Min(frames - 1, last + 1920);    // and 40 ms after, so words aren't clipped
        double gain = 0.9 * short.MaxValue / peak;
        int length = (last - first + 1) * BytesPerFrame;

        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(48000); w.Write(48000 * BytesPerFrame);
            w.Write((short)BytesPerFrame); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(length);
            for (int i = first * 2; i < (last + 1) * 2; i++)
                w.Write((short)(BitConverter.ToInt16(pcm, i * 2) * gain));
        }
        return length / (48000.0 * BytesPerFrame);
    }
}
'@

$clips = [ordered]@{
    joined   = "Raid bot has joined"
    starting = "Starting C H chain"
    stopping = "Stopping C H chain"
}
1..25 | ForEach-Object { $clips["$_"] = "$_" }

$folder = Join-Path $PSScriptRoot "..\P99RaidBot\Audio\Clips"
$format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(48000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Stereo)
$synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
try {
    $synth.SelectVoice($Voice)
    $synth.Rate = $Rate
    foreach ($name in $clips.Keys) {
        $stream = New-Object System.IO.MemoryStream
        $synth.SetOutputToAudioStream($stream, $format)
        $synth.Speak($clips[$name])
        $synth.SetOutputToNull()
        $seconds = [Clip]::Save($stream.ToArray(), (Join-Path (Resolve-Path $folder) "$name.wav"))
        "{0,-10} {1:N2} s" -f $name, $seconds
    }
}
finally { $synth.Dispose() }
