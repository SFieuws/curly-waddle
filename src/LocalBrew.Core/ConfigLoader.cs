using System.Text.Json;

namespace LocalBrew.Core;

/// <summary>
/// Loads game configuration from JSON files.
/// </summary>
public static class ConfigLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static GameConfig LoadFromFile(string path)
    {
        var json = File.ReadAllText(path);
        return LoadFromJson(json);
    }

    public static GameConfig LoadFromJson(string json)
    {
        var config = JsonSerializer.Deserialize<GameConfig>(json, JsonOptions)
            ?? throw new InvalidOperationException("Failed to deserialize game config.");
        return config;
    }
}
