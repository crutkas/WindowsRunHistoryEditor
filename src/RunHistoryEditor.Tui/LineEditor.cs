// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace RunHistoryEditor.Tui;

/// <summary>Single-line text input state.</summary>
internal sealed class LineEditor(string text)
{
    public string Text { get; private set; } = text;

    public int Cursor { get; private set; } = text.Length;

    public void Handle(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
                Cursor = Previous();
                break;
            case ConsoleKey.RightArrow:
                Cursor = Next();
                break;
            case ConsoleKey.Home:
                Cursor = 0;
                break;
            case ConsoleKey.End:
                Cursor = Text.Length;
                break;
            case ConsoleKey.Backspace:
                var start = Previous();
                Text = Text.Remove(start, Cursor - start);
                Cursor = start;
                break;
            case ConsoleKey.Delete:
                Text = Text.Remove(Cursor, Next() - Cursor);
                break;
            default:
                if (!char.IsControl(key.KeyChar))
                {
                    Text = Text.Insert(Cursor, key.KeyChar.ToString());
                    Cursor++;
                }

                break;
        }
    }

    private int Previous()
    {
        var index = Math.Max(Cursor - 1, 0);
        return index > 0 && char.IsLowSurrogate(Text[index]) ? index - 1 : index;
    }

    private int Next()
    {
        var index = Math.Min(Cursor + 1, Text.Length);
        return index < Text.Length && char.IsLowSurrogate(Text[index]) ? index + 1 : index;
    }
}
