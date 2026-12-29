using System.Diagnostics;

namespace P99RaidBot.Tests;

public sealed class ChainTimingTests : SessionTest
{
    [Fact]
    public async Task Calls_green_numbers_in_order_on_the_beat_and_loops()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(1);
        Press(8, 1, 4);
        _session.Start();
        await _voice.WaitForAsync(7);

        Assert.Equal(["joined", "starting", "1", "4", "8", "1", "4"], _voice.Clips.Take(7));
        var times = _voice.Spoken.Skip(2).Take(5).Select(s => s.Time).ToList();
        foreach (var (first, second) in times.Zip(times.Skip(1)))
        {
            Assert.InRange(Stopwatch.GetElapsedTime(first, second).TotalSeconds, 0.95, 1.25);
        }
    }
}
