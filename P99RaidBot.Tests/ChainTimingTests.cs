using System.Diagnostics;

namespace P99RaidBot.Tests;

/// <summary>Tests in here run by themselves, so the others can't throw off the clock.</summary>
[CollectionDefinition("Timing", DisableParallelization = true)]
public sealed class TimingCollection;

[Collection("Timing")]
public sealed class ChainTimingTests : SessionTest
{
    [Fact]
    public async Task Calls_green_numbers_in_order_on_the_beat_and_loops()
    {
        await _session.JoinAsync(VoiceChannel);
        _session.SetDelay(1);
        Press(8, 1, 4);
        _session.Start();
        await _voice.WaitForAsync(8);

        Assert.Equal(["joined", "starting", "1", "4", "8", "1", "4", "8"], _voice.Clips.Take(8));
        var times = _voice.Spoken.Skip(2).Take(6).Select(s => s.Time).ToList();
        var gaps = times.Zip(times.Skip(1), (first, second) => Stopwatch.GetElapsedTime(first, second).TotalSeconds);

        // A shared build server can hold up a number or two, so check the middle one of the five gaps.
        Assert.InRange(gaps.Order().ElementAt(2), 0.95, 1.25);
    }
}
