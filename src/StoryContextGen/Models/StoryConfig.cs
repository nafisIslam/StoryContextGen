using System.Text.Json;
using System.Text.Json.Serialization;

namespace StoryContextGen.Models;

/// <summary>
/// Configuration model for story context generation.
/// Represents the root JSON structure containing a list of folders to include.
/// </summary>
public sealed class StoryConfig
{
  /// <summary>
  /// Repository root directory. All folder paths in the config are relative to this.
  /// </summary>
  [JsonPropertyName("repoRoot")]
  public string RepoRoot { get; set; } = "";

  /// <summary>
  /// List of folder entries that should be included in the story context.
  /// </summary>
  [JsonPropertyName("folders")]
  public List<FolderEntry> Folders { get; set; } = new();
}

/// <summary>
/// Represents a single folder entry in the configuration.
/// </summary>
public sealed class FolderEntry
{
  /// <summary>
  /// Relative path to the folder from the repository root.
  /// Can use forward slashes or backslashes; will be normalized.
  /// </summary>
  [JsonPropertyName("path")]
  public string Path { get; set; } = "";
}

public static class StoryConfigExtensions
{
  /// <summary>
  /// Reads and deserializes the JSON configuration file.
  /// </summary>
  /// <param name="jsonPath">Path to the JSON configuration file.</param>
  /// <returns>Deserialized StoryConfig object, or an empty config if deserialization fails.</returns>
  public static StoryConfig ReadConfig(string jsonPath)
  {
    var json = File.ReadAllText(jsonPath);
    var cfg = JsonSerializer.Deserialize<StoryConfig>(json, new JsonSerializerOptions
    {
      PropertyNameCaseInsensitive = true
    });

    return cfg ?? new StoryConfig();
  }
}
