namespace P99RaidBot.Tests;

public sealed class RemovePanelTests : SessionTest
{
    [Fact]
    public async Task Removing_the_panel_ends_the_chain_and_leaves_voice_but_keeps_the_settings()
    {
        _session.SetPanel(10, 11);
        _session.SetDelay(7);
        _session.SetSpeaker("british-man");
        await _session.JoinAsync(VoiceChannel);
        Press(1, 2);
        _session.Start();

        await _session.RemovePanelAsync();

        Assert.Null(_voice.ConnectedTo);
        var saved = Assert.Single(_store.LoadAll());
        Assert.Equal((null, null, null), (saved.PanelChannelId, saved.PanelMessageId, saved.VoiceChannelId));
        Assert.False(saved.IsRunning);
        Assert.Empty(saved.Numbers);
        Assert.Equal((7, "british-man"), (saved.DelaySeconds, saved.Speaker));
    }
}
