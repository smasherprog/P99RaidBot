namespace P99RaidBot.Tests;

public sealed class ChainDropoutTests : SessionTest
{
    [Theory]
    [InlineData("pause")]
    [InlineData("stop")]
    [InlineData("leave")]
    public async Task The_chain_still_works_after_a_button_is_pressed_during_a_dropout(string button)
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(1);
        Press(1, 2);
        _voice.HangBeforeFailing = TimeSpan.FromSeconds(1);
        _voice.FailToSpeak = true;
        _session.Start();
        await _voice.WaitForAsync(3); // the first number is now stuck

        switch (button)
        {
            case "pause":
                _session.Pause();
                break;
            case "stop":
                _session.Stop();
                break;
            case "leave":
                await _session.LeaveAsync();
                break;
        }

        await Task.Delay(1500);
        _voice.FailToSpeak = false;
        _voice.Spoken.Clear();

        if (button == "pause")
        {
            _session.Resume();
            await _voice.WaitForAsync(1);
            Assert.Equal("2", _voice.Clips.First());
            return;
        }

        if (button == "leave")
        {
            await _session.JoinAsync(VoiceChannel);
        }

        Press(1, 2);
        _session.Start();
        await _voice.WaitForAsync(button == "leave" ? 3 : 2);
        Assert.Equal(["starting", "1"], _voice.Clips.Where(c => c != "joined").Take(2));
    }
}
