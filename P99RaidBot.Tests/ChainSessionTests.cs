using P99RaidBot.Chain;

namespace P99RaidBot.Tests;

public sealed class ChainSessionTests : SessionTest
{
    [Fact]
    public void Starts_with_all_numbers_red_and_a_four_second_delay()
    {
        Assert.Empty(_session.State.Numbers);
        Assert.Equal(4, _session.State.DelaySeconds);
    }

    [Fact]
    public void Numbers_and_start_need_the_bot_in_voice()
    {
        Assert.NotNull(_session.ToggleNumber(1));
        Assert.NotNull(_session.Start());
        Assert.Empty(_session.State.Numbers);
        Assert.False(_session.State.IsRunning);
    }

    [Fact]
    public async Task Joining_is_announced_and_lets_numbers_toggle()
    {
        Assert.Null(await _session.JoinAsync(VoiceChannel));
        Press(4, 1, 8);
        Press(8);

        Assert.Equal(["joined"], _voice.Clips);
        Assert.Equal([1, 4], _session.State.Numbers);
    }

    [Fact]
    public async Task Must_leave_before_joining_another_channel()
    {
        await _session.JoinAsync(VoiceChannel);
        Assert.NotNull(await _session.JoinAsync(21));
        Assert.Equal(VoiceChannel, _voice.ConnectedTo);

        await _session.LeaveAsync();
        Assert.Null(await _session.JoinAsync(21));
        Assert.Equal(21ul, _voice.ConnectedTo);
    }

    [Fact]
    public async Task A_failed_join_leaves_the_bot_out_of_voice()
    {
        _voice.FailToConnect = true;
        Assert.NotNull(await _session.JoinAsync(VoiceChannel));
        Assert.Null(_session.State.VoiceChannelId);
    }

    [Fact]
    public async Task Leaving_turns_numbers_red_and_ends_the_chain()
    {
        await _session.JoinAsync(VoiceChannel);
        Press(1, 2);
        _session.Start();
        await _session.LeaveAsync();

        Assert.Null(_voice.ConnectedTo);
        Assert.Null(_session.State.VoiceChannelId);
        Assert.False(_session.State.IsRunning);
        Assert.Empty(_session.State.Numbers);
    }

    [Fact]
    public async Task State_is_saved_and_a_running_chain_resumes_after_a_restart()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetPanel(10, 11);
        _session.SetDelay(7);
        Press(3, 9);
        _session.Start();
        await _voice.WaitForAsync(2);

        var saved = Assert.Single(_store.LoadAll());
        Assert.Equal((10ul, 11ul, VoiceChannel), (saved.PanelChannelId, saved.PanelMessageId, saved.VoiceChannelId));
        Assert.Equal(7, saved.DelaySeconds);
        Assert.Equal([3, 9], saved.Numbers);
        Assert.True(saved.IsRunning);

        _voice.Spoken.Clear();
        var restarted = NewSession(saved);
        Assert.True(await restarted.ReconnectAsync());
        while (!_voice.Clips.Contains("starting"))
        {
            await Task.Delay(20);
        }

        restarted.Stop();
    }

    [Fact]
    public void Servers_are_saved_separately()
    {
        _session.SetDelay(2);
        NewSession(new ChainState { GuildId = 2 }).SetDelay(9);

        Assert.Equal([(1ul, 2), (2ul, 9)], _store.LoadAll().OrderBy(s => s.GuildId).Select(s => (s.GuildId, s.DelaySeconds)));
    }
}
