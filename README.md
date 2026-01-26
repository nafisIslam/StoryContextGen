# StoryContextGen

A .NET console application that generates VS Code settings and Cursor ignore files to create focused "story contexts" by excluding folders not relevant to a specific story or feature.

## Usage

```bash
StoryContextGen.exe "<path-to-json-config>"
```

## Configuration File Format

```json
{
  "repoRoot": "D:/Matrix-v2",
  "folders": [
    { "path": "Functions/woms-proposal" },
    { "path": "MatrixWeb/src/Matrix.API" }
  ]
}
```

## Generated Files

- `.vscode/settings.json` - Hides folders not in your allowlist from VS Code explorer
- `.cursorignore` - Excludes folders not in your allowlist from Cursor AI context
