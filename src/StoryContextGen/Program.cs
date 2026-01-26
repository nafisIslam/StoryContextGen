using StoryContextGen.Generator;
using StoryContextGen.Models;

namespace StoryContextGen;

/// <summary>
/// Main program class for StoryContextGen.
/// Generates VS Code settings and Cursor ignore files based on folder allowlists.
/// </summary>
internal static class Program
{
  private enum ExitCode
  {
    Success = 0,
    Error = 1,
    UsageError = 2,
    ValidationError = 3
  }

  public static int Main(string[] args)
  {
    try
    {
      return (int)Run(args);
    }
    catch (Exception ex)
    {
      Console.Error.WriteLine("Error:");
      Console.Error.WriteLine(ex);
      return (int)ExitCode.Error;
    }
  }

  private static ExitCode Run(string[] args)
  {
    if (!TryGetJsonPath(args, out var jsonPath))
      return ExitCode.UsageError;

    if (!TryLoadConfig(jsonPath, out var config, out var repoRoot))
      return ExitCode.ValidationError;

    if (!TryNormalizeAndValidateFolders(config, repoRoot, out var normalized, out var missing, out var validationError))
    {
      if (!string.IsNullOrWhiteSpace(validationError))
        Console.Error.WriteLine(validationError);

      if (missing.Count > 0)
      {
        Console.Error.WriteLine("Some configured folders do not exist under repo root:");
        foreach (var m in missing)
          Console.Error.WriteLine($" - {m}");
        Console.Error.WriteLine("No files were written. Fix paths and re-run.");
      }

      return ExitCode.ValidationError;
    }

    foreach (var generator in GetGenerators())
      generator.Generate(repoRoot, normalized, jsonPath);

    PrintGeneratedFiles(repoRoot);
    return ExitCode.Success;
  }

  private static bool TryGetJsonPath(string[] args, out string jsonPath)
  {
    jsonPath = string.Empty;

    if (args.Length < 1)
    {
      Console.Error.WriteLine("Usage: StoryContextGen <path-to-json>");
      Console.Error.WriteLine(@"Example: StoryContextGen D:\Matrix-v2\story.json");
      return false;
    }

    jsonPath = args[0];

    if (!File.Exists(jsonPath))
    {
      Console.Error.WriteLine($"JSON file not found: {jsonPath}");
      return false;
    }

    return true;
  }

  private static bool TryLoadConfig(string jsonPath, out StoryConfig config, out string repoRoot)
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


  private static IEnumerable<IGenerator> GetGenerators() =>
    [
      new VsCodeSettings(),
      new CursorIgnore()
    ];

  private static void PrintGeneratedFiles(string repoRoot)
  {
    Console.WriteLine("Generated:");
    Console.WriteLine($@" - {Path.Combine(repoRoot, ".vscode", "settings.json")}");
    Console.WriteLine($@" - {Path.Combine(repoRoot, ".cursorignore")}");
  }

  private static bool TryNormalizeAndValidateFolders(
  StoryConfig config,
  string repoRoot,
  out List<string> normalized,
  out List<string> missing,
  out string? validationError)
  {
    normalized = new List<string>();
    missing = new List<string>();
    validationError = null;

    try
    {
      normalized = NormalizeFolders(config.Folders);
    }
    catch (InvalidOperationException ex)
    {
      validationError = ex.Message;
      return false;
    }

    missing = FindMissingFolders(repoRoot, normalized);
    return missing.Count == 0;
  }

  private static List<string> NormalizeFolders(List<FolderEntry>? folders)
  {
    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var entry in folders ?? new List<FolderEntry>())
    {
      var raw = (entry.Path ?? string.Empty).Trim();
      if (string.IsNullOrWhiteSpace(raw))
        continue;

      set.Add(NormalizeRelPath(raw));
    }

    return set.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
  }

  private static List<string> FindMissingFolders(string repoRoot, List<string> normalizedRelPaths)
  {
    var missing = new List<string>();

    foreach (var rel in normalizedRelPaths)
    {
      var full = Path.Combine(repoRoot, ToOsRelativePath(rel));
      if (!Directory.Exists(full))
        missing.Add(rel);
    }

    return missing;
  }

  /// <summary>
  /// Normalizes a relative path by converting backslashes to forward slashes
  /// and removing leading/trailing slashes. Also validates that the path
  /// doesn't contain parent directory references (..) for security.
  /// </summary>
  private static string NormalizeRelPath(string path)
  {
    // normalize to forward slashes for glob/ignore files
    path = path.Replace('\\', '/').Trim('/');

    if (Path.IsPathRooted(path))
      throw new InvalidOperationException($"Invalid absolute path: {path}");

    // Basic safety: prevent writing ignores outside repoRoot via .. segments
    if (path.Split('/').Any(seg => seg == ".."))
      throw new InvalidOperationException($"Invalid path containing '..': {path}");

    return path;
  }

  // Convert "a/b/c" into OS-native "a\b\c" for filesystem checks.
  private static string ToOsRelativePath(string relForwardSlash) =>
    relForwardSlash.Replace('/', Path.DirectorySeparatorChar);
}
