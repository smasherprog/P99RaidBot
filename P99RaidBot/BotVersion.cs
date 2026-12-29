using System.Globalization;
using System.Reflection;

namespace P99RaidBot;

/// <summary>Which build of the bot is running. The build fills this in, so there's nothing to update by hand.</summary>
public sealed record BotVersion(string Number, string? Commit, DateTimeOffset? Built)
{
    public static BotVersion Current { get; } = Read(typeof(BotVersion).Assembly);

    private static BotVersion Read(Assembly assembly)
    {
        // Looks like "20261228.3+801a82f..." from Azure Pipelines, or "local build+801a82f..." from a PC.
        var parts = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+');
        var built = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildTime")?.Value;

        return new BotVersion(
            parts[0],
            parts.Length > 1 ? parts[1][..Math.Min(7, parts[1].Length)] : null,
            built is null ? null : DateTimeOffset.Parse(built, CultureInfo.InvariantCulture));
    }
}
