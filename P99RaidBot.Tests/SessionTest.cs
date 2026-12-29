using Microsoft.Extensions.Logging.Abstractions;
using P99RaidBot.Chain;

namespace P99RaidBot.Tests;

/// <summary>Sets up a session for one server with a fake voice connection and a temporary save folder.</summary>
public abstract class SessionTest : IDisposable
{
    protected const ulong Guild = 1;
    protected const ulong VoiceChannel = 20;

    private readonly string _folder = Directory.CreateTempSubdirectory("p99raidbot-").FullName;
    protected readonly FakeVoice _voice = new();
    protected readonly ChainStore _store;
    protected readonly ChainSession _session;

    protected SessionTest()
    {
        _store = new ChainStore(_folder, NullLogger<ChainStore>.Instance);
        _session = NewSession(new ChainState { GuildId = Guild });
    }

    public void Dispose()
    {
        _session.Stop();
        Directory.Delete(_folder, recursive: true);
    }

    protected ChainSession NewSession(ChainState state) => new(state, _store, _voice, NullLogger.Instance);

    protected void Press(params int[] numbers)
    {
        foreach (var number in numbers)
        {
            Assert.Null(_session.ToggleNumber(number));
        }
    }
}
