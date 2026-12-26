// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace RunHistoryEditor.Core;

/// <param name="Suffix">The backslash and show-command digit Explorer appends to each stored command.</param>
/// <param name="Slot">The registry value name (a-z), or null until the entry is first saved.</param>
public sealed record RunEntry(string Command, string Suffix, char? Slot)
{
    public const string DefaultSuffix = "\\1";

    public override string ToString() => Command;

    internal string RawValue => Command + Suffix;

    internal static RunEntry Parse(char slot, string raw)
    {
        return raw is [.., '\\', _] && char.IsAsciiDigit(raw[^1])
            ? new RunEntry(raw[..^2], raw[^2..], slot)
            : new RunEntry(raw, string.Empty, slot);
    }
}
