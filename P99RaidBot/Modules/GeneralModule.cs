using System.Diagnostics;
using Discord;
using Discord.Interactions;

namespace P99RaidBot.Modules;

public class GeneralModule : InteractionModuleBase<SocketInteractionContext>
{
    [SlashCommand("ping", "Check that the bot is online")]
    public Task PingAsync() => RespondAsync($"Pong! {Context.Client.Latency} ms", ephemeral: true);

    [SlashCommand("version", "Show which version of the bot is running and when it was deployed")]
    public Task VersionAsync()
    {
        using var process = Process.GetCurrentProcess();
        return RespondAsync(DescribeVersion(BotVersion.Current, process.StartTime), ephemeral: true);
    }

    /// <summary>Discord shows the times in each reader's own time zone.</summary>
    public static string DescribeVersion(BotVersion version, DateTimeOffset started)
    {
        var lines = new List<string> { $"**Version {version.Number}**" + (version.Commit is null ? "" : $" (commit {version.Commit})") };
        if (version.Built is { } built)
        {
            // The pipeline deploys straight after building.
            lines.Add($"Deployed {Time(built)}");
        }

        lines.Add($"Last restarted {Time(started)}");
        return string.Join('\n', lines);
    }

    private static string Time(DateTimeOffset time) =>
        $"{TimestampTag.FormatFromDateTimeOffset(time, TimestampTagStyles.LongDateTime)} ({TimestampTag.FormatFromDateTimeOffset(time, TimestampTagStyles.Relative)})";
}
