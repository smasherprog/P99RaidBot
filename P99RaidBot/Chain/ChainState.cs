using System.Collections.Immutable;
using P99RaidBot.Audio;

namespace P99RaidBot.Chain;

/// <summary>Everything the bot remembers about one Discord server.</summary>
public sealed record ChainState
{
    public const int NumberCount = 25;
    public const int DefaultDelaySeconds = 4;
    public const int MaxDelaySeconds = 10;

    public required ulong GuildId { get; init; }

    /// <summary>The channel or thread the bot manages, and its panel message there.</summary>
    public ulong? PanelChannelId { get; init; }
    public ulong? PanelMessageId { get; init; }

    /// <summary>The voice channel the bot is in, or null when it isn't in one.</summary>
    public ulong? VoiceChannelId { get; init; }

    /// <summary>True from Start until Stop, including while paused.</summary>
    public bool IsRunning { get; init; }
    public bool IsPaused { get; init; }

    /// <summary>The number called last before pausing, so resuming carries on from there. 0 if none.</summary>
    public int PausedAfter { get; init; }
    public int DelaySeconds { get; init; } = DefaultDelaySeconds;

    /// <summary>The ID of the voice that speaks, from <see cref="Speakers"/>.</summary>
    public string Speaker { get; init; } = Speakers.Default;

    /// <summary>The green numbers.</summary>
    public ImmutableSortedSet<int> Numbers { get; init; } = [];

    /// <summary>The same settings with the chain stopped and every number red.</summary>
    public ChainState Cleared() => this with { IsRunning = false, IsPaused = false, PausedAfter = 0, Numbers = [] };

    /// <summary>The next green number after <paramref name="current"/>, wrapping to the lowest. Null if all are red.</summary>
    public int? NextNumber(int current)
    {
        foreach (var number in Numbers)
        {
            if (number > current)
            {
                return number;
            }
        }

        return Numbers.IsEmpty ? null : Numbers.Min;
    }
}
