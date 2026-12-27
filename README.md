# Run History Editor

View, add, edit, reorder and delete the entries in the Windows Run dialog (Win+R).

| Project | What it is |
| --- | --- |
| `RunHistoryEditor.Core` | Editing model and registry access, shared by both front ends |
| `RunHistoryEditor.UI` | WinUI 3 app |
| `RunHistoryEditor.Tui` | Terminal app, `runhistory.exe` |

## Build and run (Windows, .NET 11 SDK)

```powershell
dotnet build .\src\RunHistoryEditor.UI -p:Platform=x64
dotnet run --project .\src\RunHistoryEditor.UI -p:Platform=x64 -- --demo
dotnet run --project .\src\RunHistoryEditor.Tui -- --demo
dotnet test --project .\tests\RunHistoryEditor.Core.Tests
```

For Arm64, use `-p:Platform=ARM64`. Run the TUI in Windows Terminal.
Both examples use `--demo`: loading and saving use only in-memory sample data, never the registry.
Demo changes last until the app exits. Omit `-- --demo` only when you want to edit your actual Run history.

## How it works

The history is stored in `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU`: up to 26 values
named `a` to `z`, plus `MRUList`, which holds their order. Each command ends in a backslash and a show-command
digit, which is hidden while editing and kept on save.

- Nothing is written until you save.
- If the history changed after it was loaded, saving asks before overwriting it.
- Saving also removes leftover values that `MRUList` no longer references.
