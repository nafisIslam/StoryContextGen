# StoryContextGen

A .NET console application that generates VS Code settings and Cursor ignore files to create focused "story contexts" by excluding folders not relevant to a specific story or feature.

## Overview

When working on large codebases, it's often helpful to focus on only the folders and files relevant to your current work. StoryContextGen helps you:

- **Hide irrelevant folders** in VS Code's file explorer
- **Exclude irrelevant folders** from Cursor's AI context
- **Maintain a clean workspace** focused on your current story/feature

## How It Works

1. You provide a JSON configuration file listing the folders you want to **include** in your story context
2. StoryContextGen generates:
   - `.vscode/settings.json` - Configures VS Code to hide folders not in your allowlist
   - `.cursorignore` - Configures Cursor to exclude folders not in your allowlist from AI context

## Usage

```bash
dotnet run -- "<path-to-json-config>"
```

### Example

```bash
dotnet run -- "D:\StoryContextGen\story-woms.json"
```

Or if you've built the executable:

```bash
StoryContextGen.exe "D:\StoryContextGen\story-woms.json"
```

## Configuration File Format

Create a JSON file with the following structure:

```json
{
  "folders": [
    { "path": "Functions/woms-proposal" },
    { "path": "MatrixWeb/src/Matrix.API.ComponentTests" },
    { "path": "MatrixWeb/src/Matrix.API" },
    { "MatrixWeb/src/Matrix.Web" },
    { "path": "MatrixWeb/src/Matrix.Domain" }
  ]
}
```

### Configuration Rules

- Paths are **relative** to the repository root
- Paths can use forward slashes (`/`) or backslashes (`\`) - they will be normalized
- Paths containing `..` (parent directory) are rejected for security
- Empty or whitespace-only paths are ignored
- Duplicate paths are automatically deduplicated

## Generated Files

### `.vscode/settings.json`

Configures VS Code's file explorer to hide folders not in your allowlist. The generated settings:

- Hide top-level directories that aren't needed to reach your allowed folders
- Always keep `.vscode` visible
- Hide common build artifacts (`bin`, `obj`, `.vs`, `node_modules`) anywhere in the repo
- Hide `.git` folder by default

### `.cursorignore`

Uses an allowlist strategy to exclude everything except your specified folders from Cursor's AI context:

- Ignores everything by default (`**`)
- Allows the `.cursorignore` file itself
- Allows all parent directories needed to navigate to your folders
- Allows all files within your specified folders

## Requirements

- .NET 8.0 SDK
- The repository root directory must exist (currently hardcoded to `D:\Matrix-v2`)

## Configuration

To change the repository root, edit the `RepoRoot` constant in `Program.cs`:

```csharp
private const string RepoRoot = @"D:\Matrix-v2";
```

## Error Handling

The application returns different exit codes:

- `0` - Success
- `1` - Unexpected error (exception occurred)
- `2` - Usage error (missing arguments, file not found, repo root not found)
- `3` - Validation error (some configured folders don't exist)

## Example Workflow

1. Create a JSON config file for your story (e.g., `story-woms.json`)
2. List the folders relevant to your work
3. Run StoryContextGen with the config file
4. Open the repository in VS Code or Cursor
5. You'll see only the folders you specified, making it easier to focus on your work

## Notes

- The application validates that all specified folders exist before generating files
- If any folder is missing, the operation fails and no files are written
- Parent directories are automatically included to ensure navigation works correctly
- The `.vscode` folder is always kept visible for settings management


