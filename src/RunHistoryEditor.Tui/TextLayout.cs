// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text;

namespace RunHistoryEditor.Tui;

internal static class TextLayout
{
    /// <summary>Pads or shortens text to exactly <paramref name="width"/> terminal cells.</summary>
    public static string Fit(string text, int width)
    {
        if (width <= 0)
        {
            return string.Empty;
        }

        var total = text.EnumerateRunes().Sum(CellWidth);
        var limit = total > width ? width - 1 : width;
        var result = new StringBuilder();
        var used = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            var cells = CellWidth(rune);
            if (used + cells > limit)
            {
                break;
            }

            result.Append(Rune.IsControl(rune) ? "\u00B7" : rune.ToString());
            used += cells;
        }

        if (total > width)
        {
            result.Append('\u2026');
            used++;
        }

        return result.Append(' ', width - used).ToString();
    }

    public static int CellWidth(string text) => text.EnumerateRunes().Sum(CellWidth);

    private static int CellWidth(Rune rune)
    {
        return Rune.GetUnicodeCategory(rune) switch
        {
            System.Globalization.UnicodeCategory.NonSpacingMark or
            System.Globalization.UnicodeCategory.EnclosingMark or
            System.Globalization.UnicodeCategory.Format => 0,
            _ => rune.Value is
                (>= 0x1100 and <= 0x115F) or
                (>= 0x2E80 and <= 0xA4CF) or
                (>= 0xAC00 and <= 0xD7A3) or
                (>= 0xF900 and <= 0xFAFF) or
                (>= 0xFE30 and <= 0xFE6F) or
                (>= 0xFF00 and <= 0xFF60) or
                (>= 0xFFE0 and <= 0xFFE6) or
                (>= 0x1F300 and <= 0x1FAFF) or
                (>= 0x20000 and <= 0x3FFFD) ? 2 : 1,
        };
    }
}
