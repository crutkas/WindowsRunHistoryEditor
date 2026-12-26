// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Security;
using System.Text;
using RunHistoryEditor.Core;

namespace RunHistoryEditor.Tui;

internal sealed class Screen(RunHistory history, Terminal terminal, bool isDemo)
{
    private const string Reset = "\e[0m";
    private const string Bold = "\e[1m";
    private const string Dim = "\e[90m";
    private const string Selected = "\e[7m";
    private const string Warning = "\e[33m";
    private const string Error = "\e[31m";

    // Title, blank, list..., blank, status, keys.
    private const int ChromeHeight = 5;

    private static readonly (string Key, string Label)[] ListKeys =
    [
        ("A", "Add"), ("E", "Edit"), ("D", "Delete"), ("J/K", "Move"), ("U", "Undo"),
        ("S", "Save"), ("Q", "Quit"), ("C", "Clear all"), ("R", "Reload"),
    ];

    private static readonly (string Key, string Label)[] InputKeys = [("Enter", "OK"), ("Esc", "Cancel")];

    private int _selected;
    private int _top;
    private string? _message;
    private bool _messageIsError;
    private LineEditor? _input;
    private int? _editIndex;

    private enum Choice
    {
        Yes,
        No,
        Cancel,
    }

    public void Run()
    {
        while (true)
        {
            var key = NextKey(null);
            _message = null;
            if (_input is not null)
            {
                HandleInput(key);
            }
            else if (!HandleCommand(key))
            {
                return;
            }

            _selected = Math.Clamp(_selected, 0, Math.Max(history.Entries.Count - 1, 0));
        }
    }

    private static bool IsControlC(ConsoleKeyInfo key) =>
        key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control);

    private bool HandleCommand(ConsoleKeyInfo key)
    {
        if (IsControlC(key))
        {
            return !ConfirmQuit();
        }

        var hasSelection = history.Entries.Count > 0;
        var moves = (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Shift | ConsoleModifiers.Alt)) != 0;
        switch (key.Key)
        {
            case ConsoleKey.UpArrow when moves:
            case ConsoleKey.K:
                Move(-1);
                break;
            case ConsoleKey.DownArrow when moves:
            case ConsoleKey.J:
                Move(1);
                break;
            case ConsoleKey.UpArrow:
                _selected--;
                break;
            case ConsoleKey.DownArrow:
                _selected++;
                break;
            case ConsoleKey.PageUp:
                _selected -= ListHeight();
                break;
            case ConsoleKey.PageDown:
                _selected += ListHeight();
                break;
            case ConsoleKey.Home:
                _selected = 0;
                break;
            case ConsoleKey.End:
                _selected = history.Entries.Count - 1;
                break;
            case ConsoleKey.A:
                _editIndex = null;
                _input = new LineEditor(string.Empty);
                break;
            case ConsoleKey.E or ConsoleKey.Enter or ConsoleKey.F2 when hasSelection:
                _editIndex = _selected;
                _input = new LineEditor(history.Entries[_selected].Command);
                break;
            case ConsoleKey.D or ConsoleKey.Delete when hasSelection:
                history.Remove(_selected);
                break;
            case ConsoleKey.C when hasSelection:
                history.Clear();
                _message = "Cleared. Press S to save or U to undo.";
                break;
            case ConsoleKey.U or ConsoleKey.Z:
                if (history.CanUndo)
                {
                    history.Undo();
                }
                else
                {
                    _message = "Nothing to undo.";
                }

                break;
            case ConsoleKey.S:
                Save();
                break;
            case ConsoleKey.R:
                if (!history.IsDirty || Ask("Reload and lose unsaved changes?", "Reload", null) == Choice.Yes)
                {
                    Try(history.Load, "Reloaded.");
                }

                break;
            case ConsoleKey.Q or ConsoleKey.Escape:
                return !ConfirmQuit();
        }

        return true;
    }

    private void HandleInput(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Escape || IsControlC(key))
        {
            _input = null;
            return;
        }

        if (key.Key != ConsoleKey.Enter)
        {
            _input!.Handle(key);
            return;
        }

        var text = _input!.Text;
        if (history.Validate(text, _editIndex) is { } error)
        {
            ShowError(error);
            return;
        }

        if (_editIndex is { } index)
        {
            history.Edit(index, text);
        }
        else
        {
            history.Add(text);
            _selected = 0;
        }

        _input = null;
    }

    private void Move(int offset)
    {
        var target = _selected + offset;
        if (target >= 0 && target < history.Entries.Count)
        {
            history.Move(_selected, target);
            _selected = target;
        }
    }

    private bool Save()
    {
        if (!history.IsDirty)
        {
            _message = "No changes to save.";
            return true;
        }

        var result = SaveResult.Conflict;
        if (!Try(() => result = history.Save(), "Saved."))
        {
            return false;
        }

        if (result == SaveResult.Saved)
        {
            return true;
        }

        _message = null;
        switch (Ask("The Run history changed since it was loaded.", "Overwrite", "Reload"))
        {
            case Choice.Yes:
                return Try(() => history.Save(overwrite: true), "Saved.");
            case Choice.No:
                Try(history.Load, "Reloaded. Your unsaved changes were dropped.");
                return false;
            default:
                return false;
        }
    }

    private bool ConfirmQuit()
    {
        if (!history.IsDirty)
        {
            return true;
        }

        return Ask("Save changes before quitting?", "Save", "Don't save") switch
        {
            Choice.Yes => Save(),
            Choice.No => true,
            _ => false,
        };
    }

    private bool Try(Action action, string success)
    {
        try
        {
            action();
            _message = success;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            ShowError(ex.Message);
            return false;
        }
    }

    private void ShowError(string message)
    {
        _message = message;
        _messageIsError = true;
    }

    /// <summary>Asks a question answered by the first letter of a label, or Esc to cancel.</summary>
    private Choice Ask(string question, string yes, string? no)
    {
        (string, string)[] keys = no is null
            ? [(yes[..1], yes), ("Esc", "Cancel")]
            : [(yes[..1], yes), (no[..1], no), ("Esc", "Cancel")];
        while (true)
        {
            _message = question;
            var key = NextKey(keys);
            _message = null;
            var pressed = char.ToUpperInvariant(key.KeyChar);
            if (key.Key == ConsoleKey.Escape || IsControlC(key))
            {
                return Choice.Cancel;
            }

            if (pressed == yes[0])
            {
                return Choice.Yes;
            }

            if (pressed == no?[0])
            {
                return Choice.No;
            }
        }
    }

    private ConsoleKeyInfo NextKey((string Key, string Label)[]? promptKeys)
    {
        while (true)
        {
            var size = terminal.Size;
            terminal.Write(Render(size.Width, size.Height, promptKeys));
            _messageIsError = false;
            if (terminal.ReadKey(size) is { } key)
            {
                return key;
            }
        }
    }

    private int ListHeight() => Math.Max(terminal.Size.Height - ChromeHeight, 1);

    private string Render(int width, int height, (string Key, string Label)[]? promptKeys)
    {
        var lines = new List<string>();
        var title = isDemo ? "Run history (demo)" : "Run history";
        var count = $"{history.Entries.Count} of {RunHistory.MaxEntries}";
        var state = history.IsDirty ? "  Unsaved changes" : string.Empty;
        lines.Add($"{Bold}{title}{Reset}  {Dim}{count}{Reset}{Warning}{state}{Reset}");
        lines.Add(string.Empty);

        var listHeight = Math.Max(height - ChromeHeight, 1);
        _top = Math.Clamp(_top, Math.Max(_selected - listHeight + 1, 0), _selected);
        _top = Math.Min(_top, Math.Max(history.Entries.Count - listHeight, 0));
        for (var row = 0; row < listHeight; row++)
        {
            var index = _top + row;
            if (index < history.Entries.Count)
            {
                var text = TextLayout.Fit($" {index + 1,2}  {history.Entries[index].Command}", width);
                lines.Add(index == _selected ? Selected + text + Reset : text);
            }
            else
            {
                lines.Add(row == 0 ? $"{Dim} The Run history is empty.{Reset}" : string.Empty);
            }
        }

        lines.Add(_input is not null && _message is not null ? Error + TextLayout.Fit(_message, width) + Reset : string.Empty);

        var cursorColumn = 0;
        if (_input is not null)
        {
            lines.Add(RenderInput(width, out cursorColumn));
        }
        else
        {
            var color = _messageIsError ? Error : promptKeys is not null ? Warning : string.Empty;
            lines.Add(color + TextLayout.Fit(_message ?? string.Empty, width) + Reset);
        }

        lines.Add(RenderKeys(promptKeys ?? (_input is not null ? InputKeys : ListKeys), width));

        var frame = new StringBuilder("\e[?25l");
        for (var i = 0; i < Math.Min(lines.Count, height); i++)
        {
            frame.Append($"\e[{i + 1};1H\e[2K").Append(lines[i]);
        }

        if (_input is not null && height >= lines.Count)
        {
            frame.Append($"\e[{lines.Count - 1};{cursorColumn}H\e[?25h");
        }

        return frame.ToString();
    }

    private string RenderInput(int width, out int cursorColumn)
    {
        var label = _editIndex is null ? "Add: " : "Edit: ";
        var space = Math.Max(width - label.Length - 1, 1);
        var start = 0;
        while (TextLayout.CellWidth(_input!.Text[start.._input.Cursor]) > space)
        {
            start++;
        }

        cursorColumn = label.Length + TextLayout.CellWidth(_input.Text[start.._input.Cursor]) + 1;
        return Bold + label + Reset + TextLayout.Fit(_input.Text[start..], space);
    }

    private static string RenderKeys((string Key, string Label)[] keys, int width)
    {
        var line = new StringBuilder();
        var used = 0;
        foreach (var (key, label) in keys)
        {
            var cells = key.Length + label.Length + 3;
            if (used + cells > width)
            {
                break;
            }

            line.Append($"{Bold}{key}{Reset} {Dim}{label}{Reset}  ");
            used += cells;
        }

        return line.ToString();
    }
}
