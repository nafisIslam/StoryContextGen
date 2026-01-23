using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Configuration model for story context generation.
/// Represents the root JSON structure containing a list of folders to include.
/// </summary>
internal sealed class StoryConfig
{
  /// <summary>
  /// List of folder entries that should be included in the story context.
  /// </summary>
  [JsonPropertyName("folders")]
  public List<FolderEntry> Folders { get; set; } = new();
}

/// <summary>
/// Represents a single folder entry in the configuration.
/// </summary>
internal sealed class FolderEntry
{
  /// <summary>
  /// Relative path to the folder from the repository root.
  /// Can use forward slashes or backslashes; will be normalized.
  /// </summary>
  [JsonPropertyName("path")]
  public string Path { get; set; } = "";
}

/// <summary>
/// Main program class for StoryContextGen.
/// Generates VS Code settings and Cursor ignore files based on folder allowlists.
/// </summary>
internal static class Program
{
  /// <summary>
  /// Repository root directory. All folder paths in the config are relative to this.
  /// </summary>
  private const string RepoRoot = @"D:\Matrix-v2";

  /// <summary>
  /// Main entry point for the application.
  /// </summary>
  /// <param name="args">Command-line arguments. First argument should be the path to the JSON configuration file.</param>
  /// <returns>Exit code: 0 = success, 1 = error, 2 = usage error, 3 = validation error</returns>
  /// <example>
  /// <code>dotnet run -- "D:\StoryContextGen\story-woms.json"</code>
  /// </example>
  public static int Main(string[] args)
  {
    try
    {
      if (args.Length < 1)
      {
        Console.Error.WriteLine("Usage: StoryContextGen <path-to-json>");
        Console.Error.WriteLine(@"Example: StoryContextGen D:\Matrix-v2\story.json");
        return 2;
      }

      var jsonPath = args[0];
      if (!File.Exists(jsonPath))
      {
        Console.Error.WriteLine($"JSON file not found: {jsonPath}");
        return 2;
      }

      if (!Directory.Exists(RepoRoot))
      {
        Console.Error.WriteLine($"Repo root not found: {RepoRoot}");
        return 2;
      }

      var config = ReadConfig(jsonPath);
      var normalized = NormalizeAndValidate(config, RepoRoot, out var missing);

      if (missing.Count > 0)
      {
        Console.Error.WriteLine("Some configured folders do not exist under repo root:");
        foreach (var m in missing)
          Console.Error.WriteLine($" - {m}");
        Console.Error.WriteLine("No files were written. Fix paths and re-run.");
        return 3;
      }

      WriteVsCodeSettings(RepoRoot, normalized);
      WriteCursorIgnore(RepoRoot, normalized);

      Console.WriteLine("Generated:");
      Console.WriteLine($@" - {Path.Combine(RepoRoot, ".vscode", "settings.json")}");
      Console.WriteLine($@" - {Path.Combine(RepoRoot, ".cursorignore")}");
      return 0;
    }
    catch (Exception ex)
    {
      Console.Error.WriteLine("Error:");
      Console.Error.WriteLine(ex);
      return 1;
    }
  }

  /// <summary>
  /// Reads and deserializes the JSON configuration file.
  /// </summary>
  /// <param name="jsonPath">Path to the JSON configuration file.</param>
  /// <returns>Deserialized StoryConfig object, or an empty config if deserialization fails.</returns>
  private static StoryConfig ReadConfig(string jsonPath)
  {
    var json = File.ReadAllText(jsonPath);
    var cfg = JsonSerializer.Deserialize<StoryConfig>(json, new JsonSerializerOptions
    {
      PropertyNameCaseInsensitive = true
    });

    return cfg ?? new StoryConfig();
  }

  /// <summary>
  /// Normalizes folder paths and validates that they exist in the repository.
  /// </summary>
  /// <param name="config">The story configuration containing folder paths.</param>
  /// <param name="repoRoot">The repository root directory.</param>
  /// <param name="missing">Output parameter containing list of paths that don't exist.</param>
  /// <returns>List of normalized, validated, and deduplicated folder paths.</returns>
  private static List<string> NormalizeAndValidate(StoryConfig config, string repoRoot, out List<string> missing)
  {
    missing = new List<string>();

    var result = config.Folders
        .Select(f => (f.Path ?? "").Trim())
        .Where(p => !string.IsNullOrWhiteSpace(p))
        .Select(NormalizeRelPath)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    foreach (var rel in result)
    {
      var full = Path.Combine(repoRoot, rel);
      if (!Directory.Exists(full))
        missing.Add(rel);
    }

    return result;
  }

  /// <summary>
  /// Normalizes a relative path by converting backslashes to forward slashes
  /// and removing leading/trailing slashes. Also validates that the path
  /// doesn't contain parent directory references (..) for security.
  /// </summary>
  /// <param name="path">The path to normalize.</param>
  /// <returns>Normalized path using forward slashes.</returns>
  /// <exception cref="InvalidOperationException">Thrown if the path contains '..' segments.</exception>
  private static string NormalizeRelPath(string path)
  {
    // normalize to forward slashes for glob/ignore files
    path = path.Replace('\\', '/').Trim('/');

    // Basic safety: prevent writing ignores outside repoRoot via .. segments
    if (path.Split('/').Any(seg => seg == ".."))
      throw new InvalidOperationException($"Invalid path containing '..': {path}");

    return path;
  }

  /// <summary>
  /// Generates VS Code settings.json file to hide folders not in the allowlist.
  /// Uses a selective exclusion strategy: hides directories at all levels that aren't
  /// needed to reach allowed folders, rather than excluding everything and then
  /// un-excluding (which VS Code doesn't handle reliably).
  /// </summary>
  /// <param name="repoRoot">The repository root directory.</param>
  /// <param name="allowedFolders">List of normalized relative folder paths to include.</param>
  private static void WriteVsCodeSettings(string repoRoot, List<string> allowedFolders)
  {
    var vsCodeDir = Path.Combine(repoRoot, ".vscode");
    Directory.CreateDirectory(vsCodeDir);

    // Build a set of all allowed paths (including parents) for quick lookup
    var allowedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    
    // always keep .vscode visible
    allowedPaths.Add(".vscode");

    // Also keep track of which paths are actually allowed folders (not just parents)
    var actualAllowedFolders = new HashSet<string>(allowedFolders, StringComparer.OrdinalIgnoreCase);

    foreach (var rel in allowedFolders)
    {
      // Add the folder itself and all its parent paths
      var parts = rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
      var currentPath = "";
      foreach (var part in parts)
      {
        currentPath = string.IsNullOrEmpty(currentPath) ? part : currentPath + "/" + part;
        allowedPaths.Add(currentPath);
      }
    }

    // Build files.exclude map
    var exclude = new SortedDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

    // Hide .git by default
    exclude[".git"] = true;

    // Only scan directories that are parents of allowed paths
    // For each parent, we'll check its direct children and exclude those not in the allowlist
    var parentDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    
    // Add root as a parent (for top-level directories)
    parentDirectories.Add("");
    
    // Add all parent directories of allowed paths, and also directories that are directly allowed
    // (so we can scan their children to exclude siblings)
    foreach (var allowed in allowedPaths)
    {
      var parts = allowed.Split('/', StringSplitOptions.RemoveEmptyEntries);
      if (parts.Length > 1)
      {
        // Add the parent directory
        var parent = string.Join("/", parts.Take(parts.Length - 1));
        parentDirectories.Add(parent);
      }
      // Also add the directory itself if it might have children we need to check
      // (This ensures we scan Functions to find Functions/crm-reporting, etc.)
      if (Directory.Exists(Path.Combine(repoRoot, allowed)))
      {
        parentDirectories.Add(allowed);
      }
    }
    
    // For each parent directory, scan its direct children
    foreach (var parentRelPath in parentDirectories)
    {
      var parentFullPath = string.IsNullOrEmpty(parentRelPath) 
        ? repoRoot 
        : Path.Combine(repoRoot, parentRelPath);
      
      if (!Directory.Exists(parentFullPath))
        continue;
      
      // Debug output
      Console.WriteLine($"Scanning parent: '{parentRelPath}'");
      
      try
      {
        var children = Directory.GetDirectories(parentFullPath);
        foreach (var childFullPath in children)
        {
          var childName = Path.GetFileName(childFullPath);
          
          // Skip special directories
          if (childName.Equals(".vscode", StringComparison.OrdinalIgnoreCase) ||
              childName.Equals(".git", StringComparison.OrdinalIgnoreCase))
            continue;
          
          // Build relative path
          var childRelPath = string.IsNullOrEmpty(parentRelPath)
            ? childName
            : parentRelPath + "/" + childName;
          
          // Check if this child is allowed:
          // 1. Directly in the allowed set
          // 2. Is a parent of an allowed path (needed to navigate)
          // 3. Is a descendant of an ACTUAL allowed folder (not just a parent directory)
          var isDirectlyAllowed = allowedPaths.Contains(childRelPath);
          var isParentOfAllowed = IsAnyChildAllowed(childRelPath, allowedPaths);
          var isDescendantOfAllowed = IsDescendantOfAllowed(childRelPath, actualAllowedFolders);
          var isAllowed = isDirectlyAllowed || isParentOfAllowed || isDescendantOfAllowed;
          
          // Debug output
          if (parentRelPath == "Functions")
          {
            Console.WriteLine($"  Child: {childRelPath}, Allowed: {isAllowed} (direct: {isDirectlyAllowed}, parent: {isParentOfAllowed}, descendant: {isDescendantOfAllowed})");
          }
          
          if (!isAllowed)
          {
            // Hide this directory
            exclude[childRelPath] = true;
          }
        }
      }
      catch (UnauthorizedAccessException)
      {
        // Skip directories we can't access
      }
      catch (DirectoryNotFoundException)
      {
        // Skip directories that don't exist
      }
    }

    // Also optionally hide common noise anywhere:
    exclude["**/bin"] = true;
    exclude["**/obj"] = true;
    exclude["**/.vs"] = true;
    exclude["**/node_modules"] = true;

    var settingsObj = new
    {
      // VS Code expects "files.exclude" object with true/false
      files = new
      {
        exclude
      },
      explorer = new
      {
        excludeGitIgnore = false
      }
    };

    // We want the JSON structure:
    // { "files.exclude": {...}, "explorer.excludeGitIgnore": false }
    // But writing nested object is cleaner; we’ll flatten manually for exact keys.
    var flat = new Dictionary<string, object>
    {
      ["files.exclude"] = exclude,
      ["explorer.excludeGitIgnore"] = false
    };

    var json = JsonSerializer.Serialize(flat, new JsonSerializerOptions
    {
      WriteIndented = true
    });

    File.WriteAllText(Path.Combine(vsCodeDir, "settings.json"), json, new UTF8Encoding(false));
  }

  /// <summary>
  /// Generates a .cursorignore file using an allowlist strategy.
  /// Excludes everything by default, then explicitly allows the specified folders
  /// and their parent directories (for navigation).
  /// </summary>
  /// <param name="repoRoot">The repository root directory.</param>
  /// <param name="allowedFolders">List of normalized relative folder paths to include.</param>
  private static void WriteCursorIgnore(string repoRoot, List<string> allowedFolders)
  {
    var sb = new StringBuilder();

    // Allowlist strategy
    sb.AppendLine("# Auto-generated by StoryContextGen");
    sb.AppendLine("# Ignore everything by default");
    sb.AppendLine("**");
    sb.AppendLine();
    sb.AppendLine("# Allow this ignore file");
    sb.AppendLine("!.cursorignore");
    sb.AppendLine();

    // Collect all unique parent paths to avoid duplicates
    var uniqueParents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var rel in allowedFolders)
    {
      foreach (var parent in GetAllParents(rel))
        uniqueParents.Add(parent);
    }

    // Write parent directories (sorted for consistency)
    var sortedParents = uniqueParents.OrderBy(p => p.Length).ThenBy(p => p, StringComparer.OrdinalIgnoreCase);
    foreach (var parent in sortedParents)
    {
      sb.AppendLine("!" + parent + "/");
    }

    if (uniqueParents.Count > 0)
      sb.AppendLine();

    // Write allowed folders
    foreach (var rel in allowedFolders)
    {
      sb.AppendLine("!" + rel + "/**");
    }

    sb.AppendLine();

    // Add common project files that should typically be included
    sb.AppendLine("# Allow common project files");
    sb.AppendLine("!*.sln");
    sb.AppendLine("!*.csproj");
    sb.AppendLine("!*.fsproj");
    sb.AppendLine("!*.vbproj");
    sb.AppendLine("!*.props");
    sb.AppendLine("!*.targets");
    sb.AppendLine("!appsettings*.json");
    sb.AppendLine("!web.config");
    sb.AppendLine("!app.config");
    sb.AppendLine("!.gitignore");
    sb.AppendLine("!README.md");
    sb.AppendLine("!Directory.Build.props");
    sb.AppendLine("!Directory.Build.targets");
    sb.AppendLine("!global.json");
    sb.AppendLine("!nuget.config");
    sb.AppendLine("!*.editorconfig");
    sb.AppendLine("!*.md");

    File.WriteAllText(Path.Combine(repoRoot, ".cursorignore"), sb.ToString(), new UTF8Encoding(false));
  }

  /// <summary>
  /// Adds all parent directories of a relative path to the allow set.
  /// This ensures that parent directories are visible in VS Code explorer
  /// so users can navigate to the allowed folders.
  /// </summary>
  /// <param name="rel">The relative path.</param>
  /// <param name="allowSet">The set to add parent paths to.</param>
  private static void AddAllParents(string rel, HashSet<string> allowSet)
  {
    foreach (var parent in GetAllParents(rel))
    {
      allowSet.Add(parent);
      allowSet.Add(parent + "/**");
    }
  }

  /// <summary>
  /// Gets all parent directory paths for a given relative path.
  /// For example, "a/b/c" returns ["a", "a/b"].
  /// </summary>
  /// <param name="rel">The relative path.</param>
  /// <returns>Sequence of parent directory paths, from top-level to immediate parent.</returns>
  private static IEnumerable<string> GetAllParents(string rel)
  {
    var parts = rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length <= 1) yield break;

    var cur = parts[0];
    yield return cur;

    for (int i = 1; i < parts.Length - 1; i++)
    {
      cur += "/" + parts[i];
      yield return cur;
    }
  }

  /// <summary>
  /// Checks if any child path of the given path is in the allowed set.
  /// For example, if "Functions" is passed and "Functions/woms-proposal" is allowed,
  /// this returns true (Functions is a parent of an allowed path).
  /// </summary>
  /// <param name="path">The path to check.</param>
  /// <param name="allowedPaths">Set of allowed paths.</param>
  /// <returns>True if any allowed path starts with the given path (current path is a parent).</returns>
  private static bool IsAnyChildAllowed(string path, HashSet<string> allowedPaths)
  {
    var pathWithSlash = path + "/";
    return allowedPaths.Any(allowed => 
      allowed.StartsWith(pathWithSlash, StringComparison.OrdinalIgnoreCase) ||
      allowed.Equals(path, StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>
  /// Checks if the given path is a descendant (child) of any allowed path.
  /// For example, if "Functions/woms-proposal/subfolder" is passed and "Functions/woms-proposal" is allowed,
  /// this returns true (current path is a child of an allowed path).
  /// </summary>
  /// <param name="path">The path to check.</param>
  /// <param name="allowedPaths">Set of allowed paths.</param>
  /// <returns>True if the path is a descendant of any allowed path.</returns>
  private static bool IsDescendantOfAllowed(string path, HashSet<string> allowedPaths)
  {
    var pathWithSlash = path + "/";
    return allowedPaths.Any(allowed => 
      path.StartsWith(allowed + "/", StringComparison.OrdinalIgnoreCase) ||
      path.Equals(allowed, StringComparison.OrdinalIgnoreCase));
  }
}
