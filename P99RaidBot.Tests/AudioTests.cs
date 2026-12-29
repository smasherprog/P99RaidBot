using System.Runtime.InteropServices;
using Discord.Audio;
using Discord.Audio.Streams;
using Discord.Interactions;
using Discord.LibDave;
using Discord.WebSocket;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using P99RaidBot.Audio;
using P99RaidBot.Chain;

namespace P99RaidBot.Tests;

public class AudioTests
{
    private static readonly ClipLibrary Clips = new(Path.Combine(AppContext.BaseDirectory, "Audio", "Clips"));

    [Fact]
    public void Every_number_fits_in_the_shortest_delay_in_every_voice()
    {
        Assert.All(Speakers.All, speaker => Assert.All(Enumerable.Range(1, ChainState.NumberCount), n =>
            Assert.InRange((double)Clips.Get(speaker.Id, $"{n}").Length / ClipLibrary.BytesPerSecond, 0.2, 0.95)));
    }

    [Fact]
    public void A_voice_that_was_removed_falls_back_to_the_default()
    {
        Assert.Same(Clips.Get(Speakers.Default, "1"), Clips.Get("removed", "1"));
    }

    [Fact]
    public void Native_voice_libraries_load()
    {
        Assert.True(Dave.CheckAvailability(), "libdave did not load");
        Assert.True(NativeLibrary.TryLoad("libsodium", typeof(DiscordSocketClient).Assembly, null, out _), "libsodium did not load");
    }

    [Fact]
    public async Task Clips_encode_to_whole_opus_packets()
    {
        var packets = new PacketCounter();
        await using var encoder = new OpusEncodeStream(packets, 96 * 1024, AudioApplication.Voice, 0);
        var pcm = Clips.Get(Speakers.Default, "25");
        await encoder.WriteAsync(pcm, 0, pcm.Length);

        Assert.Equal(pcm.Length / (ClipLibrary.BytesPerSecond / 50), packets.Count);
    }

    [Fact]
    public async Task Discord_commands_and_buttons_are_all_registered()
    {
        using var client = new DiscordSocketClient();
        using var interactions = new InteractionService(client);
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(client)
            .AddSingleton(Clips)
            .AddSingleton<DiscordVoice>()
            .AddSingleton(new ChainStore(Path.Combine(Path.GetTempPath(), "p99raidbot-empty"), NullLogger<ChainStore>.Instance))
            .AddSingleton<ChainService>()
            .BuildServiceProvider();
        await interactions.AddModulesAsync(typeof(ChainPanel).Assembly, services);

        Assert.Equal(["help", "ping", "remove", "setup", "version"], interactions.SlashCommands.Select(c => c.Name).Order());
        Assert.Equal(
            new[] { ChainPanel.NumberId + "*", ChainPanel.DelayId, ChainPanel.SpeakerId, ChainPanel.StartId, ChainPanel.StopId, ChainPanel.PauseId, ChainPanel.ResumeId, ChainPanel.JoinId, ChainPanel.LeaveId }.Order(),
            interactions.ComponentCommands.Select(c => c.Name).Order());
    }

    private sealed class PacketCounter : AudioOutStream
    {
        public int Count { get; private set; }

        public override void WriteHeader(ushort seq, uint timestamp, bool missed) { }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancelToken)
        {
            Assert.True(count > 0);
            Count++;
            return Task.CompletedTask;
        }
    }
}
