namespace P99RaidBot.Tests;

public sealed class ChainStopTests : SessionTest
{
    [Fact]
    public async Task Stop_is_announced_turns_numbers_red_and_ends_the_chain()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(1);
        Press(1, 2);
        _session.Start();
        await _voice.WaitForAsync(3);
        _session.Stop();
        await Task.Delay(1500);

        Assert.Equal(["joined", "starting", "1", "stopping"], _voice.Clips);
        Assert.Empty(_session.State.Numbers);
        Assert.False(_session.State.IsRunning);
        Assert.Equal(VoiceChannel, _session.State.VoiceChannelId);
    }

    [Fact]
    public async Task The_chain_survives_a_voice_dropout()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(1);
        Press(1, 2);
        _voice.FailToSpeak = true;
        _session.Start();
        await _voice.WaitForAsync(3);
        _voice.FailToSpeak = false;
        Assert.True(await _session.ReconnectAsync());
        await _voice.WaitForAsync(4);

        Assert.Equal(["joined", "starting", "1", "2"], _voice.Clips.Take(4));
    }
}
