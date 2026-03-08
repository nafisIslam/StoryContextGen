using StoryContextGen.Models;

namespace StoryContextGen.Validators;

static internal class FolderValidator
{
  public static bool TryNormalizeAndValidateFolders(
    StoryConfig config,
    string repoRoot,
    out List<string> normalized,
    out List<string> missing,
    out string? validationError)
  {
    normalized = [];
    missing = [];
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
