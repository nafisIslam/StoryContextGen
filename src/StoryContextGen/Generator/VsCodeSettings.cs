using System.Text;
using System.Text.Json;

namespace StoryContextGen.Generator;

public class VsCodeSettings : IGenerator
{
  /// <summary>
  /// Generates VS Code settings.json file to hide folders not in the allowlist.
  /// Uses a selective exclusion strategy: hides directories at all levels that aren't
  /// needed to reach allowed folders, rather than excluding everything and then
  /// un-excluding (which VS Code doesn't handle reliably).
  /// </summary>
  /// <param name="repoRoot">The repository root directory.</param>
  /// <param name="allowedFolders">List of normalized relative folder paths to include.</param>
  /// <param name="configPath">Path to the config JSON (for metadata comment).</param>
  public void Generate(string repoRoot, List<string> allowedFolders, string configPath)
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
    return allowedPaths.Any(allowed =>
      path.StartsWith(allowed + "/", StringComparison.OrdinalIgnoreCase) ||
      path.Equals(allowed, StringComparison.OrdinalIgnoreCase));
  }
}
