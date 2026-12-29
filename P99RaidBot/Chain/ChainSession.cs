using System.Diagnostics;
using P99RaidBot.Audio;

namespace P99RaidBot.Chain;

/// <summary>
/// Runs the chain for one server. Hold <see cref="LockAsync"/> while calling anything that changes it.
/// Methods that return a string return a message for the user when the action isn't possible.
/// </summary>
public sealed class ChainSession(ChainState state, ChainStore store, IVoice voice, ILogger logger)
{
    private static readonly TimeSpan PauseBeforeFirstNumber = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private volatile ChainState _state = state;
    private CancellationTokenSource? _chain;
    private Task _chainTask = Task.CompletedTask;
    private int _current = state.PausedAfter;

    public ChainState State => _state;

    public async Task<IDisposable> LockAsync()
    {
        await _lock.WaitAsync();
        return new Releaser(_lock);
    }

    public void SetPanel(ulong channelId, ulong messageId) =>
        Update(_state with { PanelChannelId = channelId, PanelMessageId = messageId });

    /// <summary>Forgets the panel and leaves voice, because without a panel nobody could stop the chain.</summary>
    public async Task RemovePanelAsync()
    {
        Update(_state with { PanelChannelId = null, PanelMessageId = null });
        await LeaveAsync();
    }

    public void SetDelay(int seconds) =>
        Update(_state with { DelaySeconds = Math.Clamp(seconds, 1, ChainState.MaxDelaySeconds) });

    public void SetSpeaker(string id)
    {
        if (Speakers.All.Any(s => s.Id == id))
        {
            Update(_state with { Speaker = id });
        }
    }

    public string? ToggleNumber(int number)
    {
        if (_state.VoiceChannelId is null)
        {
            return "I need to join voice before you can pick numbers.";
        }

        if (number is < 1 or > ChainState.NumberCount)
        {
            return "That number isn't part of the chain.";
        }

        var numbers = _state.Numbers;
        Update(_state with { Numbers = numbers.Contains(number) ? numbers.Remove(number) : numbers.Add(number) });
        return null;
    }

    public async Task<string?> JoinAsync(ulong channelId)
    {
        if (_state.VoiceChannelId is { } current)
        {
            return $"I'm already in <#{current}>. I have to leave it before joining another channel.";
        }

        if (!await TryConnectAsync(channelId))
        {
            return $"I couldn't connect to <#{channelId}>. Please try again.";
        }

        Update(_state.Cleared() with { VoiceChannelId = channelId });
        Announce(ClipLibrary.Joined);
        return null;
    }

    public async Task LeaveAsync()
    {
        StopChain();
        Update(_state.Cleared() with { VoiceChannelId = null });
        await voice.DisconnectAsync(_state.GuildId);
    }

    public string? Start()
    {
        if (_state.VoiceChannelId is null)
        {
            return "I need to join voice before starting the chain.";
        }

        if (!_state.IsRunning)
        {
            Update(_state with { IsRunning = true });
            RunChain(fromStart: true);
        }

        return null;
    }

    public void Stop()
    {
        if (_state.IsRunning)
        {
            StopChain();
            Update(_state.Cleared());
            Announce(ClipLibrary.Stopping);
        }
    }

    /// <summary>Goes quiet but keeps everything, so numbers, delay and voice can be changed before resuming.</summary>
    public void Pause()
    {
        if (_state is { IsRunning: true, IsPaused: false })
        {
            StopChain();
            Update(_state with { IsPaused = true, PausedAfter = _current });
        }
    }

    /// <summary>Carries on with the next green number after the last one called.</summary>
    public void Resume()
    {
        if (_state is { IsRunning: true, IsPaused: true })
        {
            Update(_state with { IsPaused = false });
            RunChain(fromStart: false);
        }
    }

    /// <summary>Records that someone moved the bot to a different voice channel.</summary>
    public void MovedTo(ulong channelId) => Update(_state with { VoiceChannelId = channelId });

    /// <summary>Reconnects to the saved voice channel and carries on, e.g. after a restart or a dropped connection.</summary>
    public async Task<bool> ReconnectAsync()
    {
        if (_state.VoiceChannelId is not { } channelId || !await TryConnectAsync(channelId))
        {
            return false;
        }

        // The chain keeps running through a dropped connection, but not through a restart.
        if (_state is { IsRunning: true, IsPaused: false } && _chain is null)
        {
            RunChain(fromStart: true);
        }

        return true;
    }

    private async Task<bool> TryConnectAsync(ulong channelId)
    {
        try
        {
            await voice.ConnectAsync(_state.GuildId, channelId);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not connect to voice channel {Channel}", channelId);
            return false;
        }
    }

    private void Update(ChainState state)
    {
        _state = state;
        store.Save(state);
    }

    private void RunChain(bool fromStart)
    {
        _chain = new CancellationTokenSource();
        _chainTask = RunChainAsync(fromStart, _chainTask, _chain.Token);
    }

    private void StopChain()
    {
        _chain?.Cancel();
        _chain = null;
    }

    private void Announce(string clip) => _ = SayAsync(clip, CancellationToken.None);

    private async Task RunChainAsync(bool fromStart, Task previous, CancellationToken stop)
    {
        // Let the last run finish its number, so two can never count at once.
        await previous;
        try
        {
            if (fromStart)
            {
                _current = 0;
                await SayAsync(ClipLibrary.Starting, stop);
                await Task.Delay(PauseBeforeFirstNumber, stop);
            }

            while (true)
            {
                // Reads the latest state every time, so number and delay changes apply while running.
                if (_state.NextNumber(_current) is not { } next)
                {
                    await Task.Delay(100, stop);
                    continue;
                }

                var beat = Stopwatch.GetTimestamp();
                stop.ThrowIfCancellationRequested();
                _current = next;
                await SayAsync($"{next}", stop);

                // The delay runs from the start of one number to the start of the next.
                var wait = TimeSpan.FromSeconds(_state.DelaySeconds) - Stopwatch.GetElapsedTime(beat);
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, stop);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
    }

    private async Task SayAsync(string clip, CancellationToken stop)
    {
        try
        {
            await voice.SayAsync(_state.GuildId, _state.Speaker, clip, stop);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stop.IsCancellationRequested)
        {
            // Keep the chain going: the connection may be about to recover.
            logger.LogWarning(ex, "Could not play {Clip} in server {Guild}", clip, _state.GuildId);
        }
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }
}
