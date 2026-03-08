using StoryContextGen.Generator;
using StoryContextGen.Helpers;
using StoryContextGen.Validators;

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
    if (!JsonPathHelper.TryGetJsonPath(args, out var jsonPath))
      return ExitCode.UsageError;

    if (!ConfigurationHelper.TryLoadConfig(jsonPath, out var config, out var repoRoot))
      return ExitCode.ValidationError;

    if (!FolderValidator.TryNormalizeAndValidateFolders(config, repoRoot, out var normalized, out var missing, out var validationError))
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
}
