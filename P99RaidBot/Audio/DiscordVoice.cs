using System.Collections.Concurrent;
using System.Diagnostics;
using Discord;
using Discord.Audio;
using Discord.WebSocket;

namespace P99RaidBot.Audio;

public sealed class DiscordVoice(DiscordSocketClient client, ClipLibrary clips) : IVoice
{
    private sealed class Link(SocketVoiceChannel channel, IAudioClient audio)
    {
        public SocketVoiceChannel Channel { get; } = channel;
        public IAudioClient Audio { get; } = audio;
        public SemaphoreSlim Speaking { get; } = new(1, 1);
        public AudioOutStream? Stream { get; set; }
    }

    private readonly ConcurrentDictionary<ulong, Link> _links = new();

    /// <summary>Raised with the server ID when a voice connection drops without the bot asking to leave.</summary>
    public event Action<ulong>? Dropped;

    public bool IsConnected(ulong guildId) =>
        _links.TryGetValue(guildId, out var link) && link.Audio.ConnectionState == ConnectionState.Connected;

    public async Task ConnectAsync(ulong guildId, ulong channelId)
    {
        var channel = client.GetGuild(guildId)?.GetVoiceChannel(channelId)
            ?? throw new InvalidOperationException($"Voice channel {channelId} no longer exists.");

        _links.TryRemove(guildId, out _);
        var link = new Link(channel, await channel.ConnectAsync(selfDeaf: true));
        _links[guildId] = link;
        link.Audio.Disconnected += _ =>
        {
            if (_links.TryGetValue(guildId, out var current) && current == link)
            {
                Dropped?.Invoke(guildId);
            }

            return Task.CompletedTask;
        };

        // Encryption is still being set up when ConnectAsync returns, and anything said before then is lost.
        await Task.Delay(TimeSpan.FromSeconds(1));
    }

    public async Task DisconnectAsync(ulong guildId)
    {
        if (_links.TryRemove(guildId, out var link))
        {
            await link.Channel.DisconnectAsync();
        }
    }

    public async Task SayAsync(ulong guildId, string speaker, string clip, CancellationToken cancellationToken = default)
    {
        if (!_links.TryGetValue(guildId, out var link))
        {
            throw new InvalidOperationException("Not connected to voice.");
        }

        var pcm = clips.Get(speaker, clip);
        await link.Speaking.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var started = Stopwatch.GetTimestamp();
            await PlayAsync(link, pcm);

            // Writing finishes slightly before the listener hears the end.
            var remaining = TimeSpan.FromSeconds((double)pcm.Length / ClipLibrary.BytesPerSecond) - Stopwatch.GetElapsedTime(started);
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, CancellationToken.None);
            }
        }
        finally
        {
            link.Speaking.Release();
        }
    }

    private static async Task PlayAsync(Link link, byte[] pcm)
    {
        for (var retried = false; ; retried = true)
        {
            // A short buffer keeps the numbers in time with the clock.
            link.Stream ??= link.Audio.CreatePCMStream(AudioApplication.Voice, bufferMillis: 200);
            try
            {
                await link.Stream.WriteAsync(pcm, 0, pcm.Length, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
                return;
            }
            catch (Exception)
            {
                // The stream stops working if Discord moves or reconnects the bot, so try once more with a new one.
                var broken = link.Stream;
                link.Stream = null;
                await broken.DisposeAsync();
                if (retried)
                {
                    throw;
                }
            }
        }
    }
}
