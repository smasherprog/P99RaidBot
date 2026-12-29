namespace P99RaidBot.Tests;

public sealed class ChainPauseTests : SessionTest
{
    [Fact]
    public async Task Pause_goes_quiet_allows_changes_and_resumes_from_the_same_place()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(1);
        Press(1, 4, 8);
        _session.Start();
        await _voice.WaitForAsync(3);
        _session.Pause();
        await Task.Delay(1300);
        Assert.Equal(["joined", "starting", "1"], _voice.Clips);

        Press(4, 5);
        _session.SetSpeaker("us-man");
        _session.Resume();
        await _voice.WaitForAsync(6);

        Assert.Equal(["5", "8", "1"], _voice.Clips.Skip(3).Take(3));
        Assert.All(_voice.Spoken.Skip(3), s => Assert.Equal("us-man", s.Speaker));
    }
}

public sealed class ChainPauseStateTests : SessionTest
{
    [Fact]
    public async Task Pause_and_resume_do_nothing_until_the_chain_has_started()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.Pause();
        Assert.False(_session.State.IsPaused);
        _session.Resume();
        Assert.Equal(["joined"], _voice.Clips);
    }

    [Fact]
    public async Task Pressing_the_same_button_twice_does_not_undo_it()
    {
        await _session.JoinAsync(VoiceChannel);
        Press(1);
        _session.Start();
        _session.Start();
        Assert.True(_session.State.IsRunning);
        _session.Pause();
        _session.Pause();
        Assert.True(_session.State.IsPaused);
        Assert.Equal([1], _session.State.Numbers);
    }

    [Fact]
    public async Task Stop_while_paused_is_announced_and_clears_everything()
    {
        await _session.JoinAsync(VoiceChannel);
        Press(1);
        _session.Start();
        _session.Pause();
        _session.Stop();

        Assert.Equal("stopping", _voice.Clips.Last());
        Assert.Equal((false, false), (_session.State.IsRunning, _session.State.IsPaused));
        Assert.Empty(_session.State.Numbers);
    }

    [Fact]
    public async Task A_paused_chain_stays_paused_after_a_restart_and_keeps_its_place()
    {
        await _session.JoinAsync(VoiceChannel);
        Press(1, 4);
        _session.Start();
        await _voice.WaitForAsync(3);
        _session.Pause();

        var restarted = NewSession(Assert.Single(_store.LoadAll()));
        Assert.True(await restarted.ReconnectAsync());
        Assert.Equal(3, _voice.Spoken.Count);

        restarted.Resume();
        await _voice.WaitForAsync(4);
        restarted.Stop();
        Assert.Equal("4", _voice.Clips.ElementAt(3));
    }
}
