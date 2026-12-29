using System.Collections.Concurrent;
using Discord;
using Discord.Net;
using Discord.WebSocket;
using P99RaidBot.Audio;

namespace P99RaidBot.Chain;

/// <summary>Keeps every server's session and panel in step with what happens on Discord.</summary>
public sealed class ChainService
{
    private readonly DiscordSocketClient _client;
    private readonly ChainStore _store;
    private readonly DiscordVoice _voice;
    private readonly ILogger<ChainService> _logger;
    private readonly ConcurrentDictionary<ulong, ChainSession> _sessions;
    private volatile bool _shuttingDown;

    public ChainService(DiscordSocketClient client, ChainStore store, DiscordVoice voice, ILogger<ChainService> logger)
    {
        _client = client;
        _store = store;
        _voice = voice;
        _logger = logger;
        _sessions = new(store.LoadAll().ToDictionary(state => state.GuildId, NewSession));

        client.UserVoiceStateUpdated += (user, before, after) =>
        {
            if (user.Id == client.CurrentUser.Id && (after.VoiceChannel ?? before.VoiceChannel) is { Guild.Id: var guildId })
            {
                RunInBackground(() => SyncVoiceAsync(guildId));
            }

            return Task.CompletedTask;
        };
        client.MessageDeleted += (message, _) => OnDeletedAsync([message.Id]);
        client.MessagesBulkDeleted += (messages, _) => OnDeletedAsync(messages.Select(m => m.Id));
        voice.Dropped += guildId => RunInBackground(() => RecoverVoiceAsync(guildId));
    }

    public ChainSession Get(ulong guildId) =>
        _sessions.GetOrAdd(guildId, id => NewSession(new ChainState { GuildId = id }));

    /// <summary>Picks up where each server left off before the bot restarted.</summary>
    public void RestoreAll()
    {
        foreach (var session in _sessions.Values)
        {
            RunInBackground(() => RestoreAsync(session));
        }
    }

    /// <summary>Stops reacting to disconnects, so shutting down doesn't clear the state needed to resume.</summary>
    public void PrepareToShutDown() => _shuttingDown = true;

    /// <summary>Puts the panel in a channel or thread, replacing the previous one.</summary>
    public async Task MovePanelAsync(ulong guildId, IMessageChannel channel)
    {
        var session = Get(guildId);
        using var _ = await session.LockAsync();

        var old = session.State;
        await PostPanelAsync(session, channel);
        if (old is { PanelChannelId: { } oldChannelId, PanelMessageId: { } oldMessageId })
        {
            try
            {
                if (await _client.GetChannelAsync(oldChannelId) is IMessageChannel oldChannel)
                {
                    await oldChannel.DeleteMessageAsync(oldMessageId);
                }
            }
            catch (HttpException ex)
            {
                _logger.LogInformation("Could not delete the old panel in server {Guild}: {Reason}", guildId, ex.Message);
            }
        }
    }

    private ChainSession NewSession(ChainState state) => new(state, _store, _voice, _logger);

    private static async Task PostPanelAsync(ChainSession session, IMessageChannel channel)
    {
        var message = await channel.SendMessageAsync(
            components: ChainPanel.Build(session.State), flags: MessageFlags.ComponentsV2);
        session.SetPanel(channel.Id, message.Id);
    }

    private async Task RefreshPanelAsync(ChainSession session)
    {
        if (session.State is not { PanelChannelId: { } channelId, PanelMessageId: { } messageId })
        {
            return;
        }

        try
        {
            if (await _client.GetChannelAsync(channelId) is IMessageChannel channel)
            {
                await channel.ModifyMessageAsync(messageId, m => m.Components = ChainPanel.Build(session.State));
            }
        }
        catch (HttpException ex) when (ex.DiscordCode == DiscordErrorCode.UnknownMessage)
        {
            // The panel was deleted while the bot was offline.
            await RepostPanelAsync(session, messageId);
        }
        catch (HttpException ex)
        {
            _logger.LogWarning(ex, "Could not update the panel in server {Guild}", session.State.GuildId);
        }
    }

    private async Task RestoreAsync(ChainSession session)
    {
        using var _ = await session.LockAsync();
        var state = session.State;
        if (state.VoiceChannelId is { } channelId)
        {
            // Only go back if someone is still there to hear it.
            var channel = _client.GetGuild(state.GuildId)?.GetVoiceChannel(channelId);
            if (channel is null || channel.ConnectedUsers.All(u => u.IsBot) || !await session.ReconnectAsync())
            {
                await session.LeaveAsync();
            }
        }

        await RefreshPanelAsync(session);
    }

    /// <summary>Handles someone else disconnecting the bot or moving it to another channel.</summary>
    private async Task SyncVoiceAsync(ulong guildId)
    {
        var session = Get(guildId);
        using var _ = await session.LockAsync();
        if (session.State.VoiceChannelId is not { } expected)
        {
            return;
        }

        var actual = _client.GetGuild(guildId)?.CurrentUser?.VoiceChannel?.Id;
        if (actual is null)
        {
            await session.LeaveAsync();
            await RefreshPanelAsync(session);
        }
        else if (actual != expected)
        {
            session.MovedTo(actual.Value);
        }
    }

    private async Task RecoverVoiceAsync(ulong guildId)
    {
        // Discord.Net often reconnects by itself, so give it a moment first.
        await Task.Delay(TimeSpan.FromSeconds(5));

        var session = Get(guildId);
        using var _ = await session.LockAsync();
        if (_shuttingDown || session.State.VoiceChannelId is null || _voice.IsConnected(guildId))
        {
            return;
        }

        _logger.LogWarning("Lost the voice connection in server {Guild}. Reconnecting.", guildId);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (await session.ReconnectAsync())
            {
                return;
            }
        }

        await session.LeaveAsync();
        await RefreshPanelAsync(session);
    }

    private Task OnDeletedAsync(IEnumerable<ulong> messageIds)
    {
        foreach (var id in messageIds)
        {
            if (_sessions.Values.FirstOrDefault(s => s.State.PanelMessageId == id) is { } session)
            {
                RunInBackground(async () =>
                {
                    using var _ = await session.LockAsync();
                    await RepostPanelAsync(session, id);
                });
            }
        }

        return Task.CompletedTask;
    }

    private async Task RepostPanelAsync(ChainSession session, ulong deletedId)
    {
        if (session.State.PanelMessageId == deletedId
            && session.State.PanelChannelId is { } channelId
            && await _client.GetChannelAsync(channelId) is IMessageChannel channel)
        {
            await PostPanelAsync(session, channel);
        }
    }

    /// <summary>Discord events must return quickly, so anything slow runs separately.</summary>
    private void RunInBackground(Func<Task> work)
    {
        if (_shuttingDown)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await work();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Background work failed");
            }
        });
    }
}
