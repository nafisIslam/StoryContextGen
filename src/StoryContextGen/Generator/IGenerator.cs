namespace StoryContextGen.Generator;

public interface IGenerator
{
  /// <param name="repoRoot">The repository root directory.</param>
  /// <param name="allowedFolders">List of normalized relative folder paths to include.</param>
  /// <param name="configPath">Path to the config JSON (for metadata comment).</param>
  void Generate(string repoRoot, List<string> allowedFolders, string configPath);
}
