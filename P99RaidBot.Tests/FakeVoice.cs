using System.Collections.Concurrent;
using System.Diagnostics;
using P99RaidBot.Audio;

namespace P99RaidBot.Tests;

/// <summary>Records what the bot would say, and when.</summary>
public sealed class FakeVoice : IVoice
{
    private readonly SemaphoreSlim _said = new(0);

    public ConcurrentQueue<(string Speaker, string Clip, long Time)> Spoken { get; } = new();
    public ulong? ConnectedTo { get; private set; }
    public bool FailToConnect { get; set; }
    public bool FailToSpeak { get; set; }

    /// <summary>How long a clip hangs before failing, as it does when the connection drops.</summary>
    public TimeSpan HangBeforeFailing { get; set; }

    public IEnumerable<string> Clips => Spoken.Select(s => s.Clip);

    public Task ConnectAsync(ulong guildId, ulong channelId)
    {
        if (FailToConnect)
        {
            throw new TimeoutException();
        }

        ConnectedTo = channelId;
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(ulong guildId)
    {
        ConnectedTo = null;
        return Task.CompletedTask;
    }

    public async Task SayAsync(ulong guildId, string speaker, string clip, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Spoken.Enqueue((speaker, clip, Stopwatch.GetTimestamp()));
        _said.Release();
        if (FailToSpeak)
        {
            await Task.Delay(HangBeforeFailing, CancellationToken.None);
            throw new InvalidOperationException("Not connected to voice.");
        }
    }

    /// <summary>Waits until this many clips in total have been spoken.</summary>
    public async Task WaitForAsync(int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (Spoken.Count < count)
        {
            await _said.WaitAsync(timeout.Token);
        }
    }
}
