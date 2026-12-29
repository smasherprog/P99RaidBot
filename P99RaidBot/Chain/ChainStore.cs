using System.Text.Json;

namespace P99RaidBot.Chain;

/// <summary>Saves each server's state to its own JSON file, so it survives restarts.</summary>
public sealed class ChainStore(string folder, ILogger<ChainStore> logger)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public IReadOnlyList<ChainState> LoadAll()
    {
        Directory.CreateDirectory(folder);
        var states = new List<ChainState>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<ChainState>(File.ReadAllText(file), Json) is { } state)
                {
                    states.Add(state);
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                logger.LogError(ex, "Could not read saved state from {File}", file);
            }
        }

        return states;
    }

    public void Save(ChainState state)
    {
        var file = Path.Combine(folder, $"{state.GuildId}.json");
        try
        {
            // Write to a temporary file first so a crash can't leave a half-written one.
            Directory.CreateDirectory(folder);
            File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(state, Json));
            File.Move(file + ".tmp", file, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Keep a raid going even if the disk is unavailable.
            logger.LogError(ex, "Could not save state to {File}", file);
        }
    }
}
