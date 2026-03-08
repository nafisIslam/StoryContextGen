using StoryContextGen.Models;

namespace StoryContextGen.Helpers;

static internal class ConfigurationHelper
{
  public static bool TryLoadConfig(string jsonPath, out StoryConfig config, out string repoRoot)
  {
    config = StoryConfigExtensions.ReadConfig(jsonPath);

    repoRoot = (config.RepoRoot ?? string.Empty).Trim();
    if (string.IsNullOrWhiteSpace(repoRoot))
    {
      Console.Error.WriteLine("repoRoot is missing or empty in JSON config.");
      return false;
    }

    repoRoot = Path.GetFullPath(repoRoot);
    if (!Directory.Exists(repoRoot))
    {
      Console.Error.WriteLine($"Repo root not found: {repoRoot}");
      return false;
    }

    return true;
  }
}
