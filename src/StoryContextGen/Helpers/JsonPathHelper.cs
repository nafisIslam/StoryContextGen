namespace StoryContextGen.Helpers;

static internal class JsonPathHelper
{
  public static bool TryGetJsonPath(string[] args, out string jsonPath)
  {
    jsonPath = string.Empty;

    if (args.Length == 0)
    {
      PrintUsage();
      return false;
    }

    var arg = args[0];

    if (IsHelpArg(arg))
    {
      PrintUsage(error: false);
      return false;
    }

    if (!arg.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
    {
      PrintUsage(customMessage: "The argument must point to a .json file.");
      return false;
    }

    if (!File.Exists(arg))
    {
      Console.Error.WriteLine($"JSON file not found: {arg}");
      return false;
    }

    jsonPath = arg;
    return true;
  }

  private static bool IsHelpArg(string arg) =>
      arg.Equals("help", StringComparison.OrdinalIgnoreCase) ||
      arg.Equals("--help", StringComparison.OrdinalIgnoreCase) ||
      arg.Equals("-h", StringComparison.OrdinalIgnoreCase) ||
      arg.Equals("/?", StringComparison.OrdinalIgnoreCase);

  private static void PrintUsage(bool error = true, string? customMessage = null)
  {
    var writer = error ? Console.Error : Console.Out;

    if (!string.IsNullOrWhiteSpace(customMessage))
      writer.WriteLine(customMessage);

    writer.WriteLine("Usage:");
    writer.WriteLine("  story-context-gen <path-to-json>");
    writer.WriteLine();
    writer.WriteLine("Example:");
    writer.WriteLine(@"  story-context-gen ""D:\Matrix-v2\story.json""");
  }

}
