using Discord;
using P99RaidBot.Chain;

namespace P99RaidBot.Tests;

public class ChainPanelTests
{
    private static readonly ChainState Idle = new() { GuildId = 1 };

    private static List<ButtonComponent> Buttons(ChainState state) =>
        [.. ChainPanel.Build(state).Components.OfType<ActionRowComponent>().SelectMany(r => r.Components).OfType<ButtonComponent>()];

    private static SelectMenuComponent Menu(ChainState state, string id) => ChainPanel.Build(state).Components
        .OfType<ActionRowComponent>().SelectMany(r => r.Components).OfType<SelectMenuComponent>().Single(m => m.CustomId == id);

    [Fact]
    public void Voice_menu_lists_every_voice_with_the_current_one_selected()
    {
        var menu = Menu(Idle with { Speaker = "british-man" }, ChainPanel.SpeakerId);

        Assert.Equal(["US woman", "US man", "British woman", "British man", "Windows voice"], menu.Options.Select(o => o.Label));
        Assert.Equal("British man", Assert.Single(menu.Options, o => o.IsDefault == true).Label);
    }

    [Fact]
    public void Out_of_voice_only_join_can_be_pressed()
    {
        var enabled = Assert.Single(Buttons(Idle), b => !b.IsDisabled);
        Assert.Equal("Join Voice", enabled.Label);
        Assert.Equal(28, Buttons(Idle).Count);
        Assert.Equal(25, Buttons(Idle).Count(b => b.CustomId.StartsWith(ChainPanel.NumberId) && b.Style == ButtonStyle.Danger));
    }

    [Theory]
    [InlineData(false, false, "Start", "Pause (off)")]
    [InlineData(true, false, "Stop", "Pause")]
    [InlineData(true, true, "Stop", "Resume")]
    public void Controls_match_the_chain(bool running, bool paused, string first, string second)
    {
        var state = Idle with { VoiceChannelId = 2, IsRunning = running, IsPaused = paused, Numbers = [1, 25] };
        var all = Buttons(state);
        var numbers = all.Where(b => b.CustomId.StartsWith(ChainPanel.NumberId)).ToList();
        var controls = all.Except(numbers).Select(b => b.Label + (b.IsDisabled ? " (off)" : ""));

        Assert.Equal([first, second, "Leave Voice"], controls);
        Assert.Equal(["001", "025"], numbers.Where(b => b.Style == ButtonStyle.Success).Select(b => b.Label));
        Assert.All(numbers, b => Assert.False(b.IsDisabled));
    }
    [Fact]
    public void Delay_offers_one_to_ten_seconds_with_the_current_one_selected()
    {
        var menu = Menu(Idle, ChainPanel.DelayId);

        Assert.Equal(Enumerable.Range(1, 10).Select(n => $"{n} sec"), menu.Options.Select(o => o.Label));
        Assert.Equal("4 sec", Assert.Single(menu.Options, o => o.IsDefault == true).Label);
    }
}
