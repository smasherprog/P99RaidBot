using Discord;
using Discord.Interactions;
using P99RaidBot.Chain;
using P99RaidBot.Modules;

namespace P99RaidBot.Tests;

public class HelpTests
{
    private static string Text(Embed help) => string.Join('\n', [help.Description, .. help.Fields.Select(f => $"{f.Name}\n{f.Value}")]);

    [Fact]
    public void Help_covers_every_command()
    {
        var commands = typeof(HelpModule).Assembly.GetTypes().SelectMany(t => t.GetMethods())
            .SelectMany(m => m.GetCustomAttributes(typeof(SlashCommandAttribute), false)).Cast<SlashCommandAttribute>().ToList();

        Assert.NotEmpty(commands);
        Assert.All(commands, c => Assert.Contains($"**/{c.Name}**:", Text(HelpModule.Build(1))));
    }

    [Fact]
    public void Help_covers_every_control_on_the_panel()
    {
        var idle = new ChainState { GuildId = 1 };
        var labels = new[] { idle, idle with { VoiceChannelId = 2, IsRunning = true }, idle with { VoiceChannelId = 2, IsRunning = true, IsPaused = true } }
            .SelectMany(state => ChainPanel.Build(state).Components.OfType<ActionRowComponent>())
            .SelectMany(row => row.Components).OfType<ButtonComponent>()
            .Where(b => !b.CustomId.StartsWith(ChainPanel.NumberId)).Select(b => b.Label).Distinct().ToList();

        Assert.Equal(6, labels.Count);
        Assert.All(labels, label => Assert.Contains(label, Text(HelpModule.Build(1))));
    }

    [Fact]
    public void Help_says_where_the_panel_is_or_how_to_get_one()
    {
        Assert.Contains("<#42>", HelpModule.Build(42).Description);
        Assert.Contains("/setup", HelpModule.Build(null).Description);
    }
}
