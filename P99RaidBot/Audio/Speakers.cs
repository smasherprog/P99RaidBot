namespace P99RaidBot.Audio;

/// <summary>A voice the bot can speak with. The ID is its folder name in Audio/Clips.</summary>
public sealed record Speaker(string Id, string Name);

public static class Speakers
{
    public const string Default = "us-woman";

    /// <summary>The voices in the panel's dropdown, in order. Discord allows up to 25.</summary>
    public static readonly IReadOnlyList<Speaker> All =
    [
        new("us-woman", "US woman"),
        new("us-man", "US man"),
        new("british-woman", "British woman"),
        new("british-man", "British man"),
        new("windows", "Windows voice")
    ];
}
