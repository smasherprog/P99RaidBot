namespace P99RaidBot.Tests;

public sealed class ChainToggleTests : SessionTest
{
    [Fact]
    public async Task Numbers_toggled_while_running_join_and_leave_the_chain()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(1);
        _session.Start();
        await _voice.WaitForAsync(2);

        Press(5);
        await _voice.WaitForAsync(3);
        Press(7);
        await _voice.WaitForAsync(4);
        Press(5);
        await _voice.WaitForAsync(5);

        Assert.Equal(["joined", "starting", "5", "7", "7"], _voice.Clips.Take(5));
    }
}

public sealed class ChainSpeakerTests : SessionTest
{
    [Fact]
    public async Task Voice_and_delay_can_change_while_running()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(2);
        Press(1, 2);
        _session.Start();
        await _voice.WaitForAsync(3);
        _session.SetSpeaker("british-man");
        _session.SetDelay(1);
        _session.SetSpeaker("no-such-voice");
        await _voice.WaitForAsync(5);

        Assert.Equal([("us-woman", "1"), ("british-man", "2"), ("british-man", "1")],
            _voice.Spoken.Skip(2).Take(3).Select(s => (s.Speaker, s.Clip)));
        Assert.True(_session.State.IsRunning);
    }
}
