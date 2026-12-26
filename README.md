# Run History Editor

View, add, edit, reorder and delete the entries in the Windows Run dialog (Win+R).

| Project | What it is |
| --- | --- |
| `RunHistoryEditor.Core` | Editing model and registry access, shared by both front ends |
| `RunHistoryEditor.UI` | WinUI 3 app |
| `RunHistoryEditor.Tui` | Terminal app, `runhistory.exe` |

## Build and run (Windows, .NET 11 SDK)

```powershell
dotnet run --project src/RunHistoryEditor.UI -p:Platform=x64
dotnet run --project src/RunHistoryEditor.Tui
dotnet test --project tests/RunHistoryEditor.Core.Tests
```

For Arm64, use `-p:Platform=ARM64`. To try either app without touching the registry, add `-- --demo`.

## How it works

The history is stored in `HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU`: up to 26 values
named `a` to `z`, plus `MRUList`, which holds their order. Each command ends in a backslash and a show-command
digit, which is hidden while editing and kept on save.

- Nothing is written until you save.
- If the history changed after it was loaded, saving asks before overwriting it.
- Saving also removes leftover values that `MRUList` no longer references.
