namespace P99RaidBot.Audio;

/// <summary>The bot's voice connection in each server.</summary>
public interface IVoice
{
    Task ConnectAsync(ulong guildId, ulong channelId);

    Task DisconnectAsync(ulong guildId);

    /// <summary>
    /// Plays a clip and completes when it has finished. Clips in the same server never overlap.
    /// Cancelling skips a clip that hasn't started, but doesn't cut one off partway.
    /// </summary>
    Task SayAsync(ulong guildId, string speaker, string clip, CancellationToken cancellationToken = default);
}
