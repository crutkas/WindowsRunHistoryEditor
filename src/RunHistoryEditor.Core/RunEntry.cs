// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace RunHistoryEditor.Core;

public sealed record RunEntry
{
    public const string DefaultSuffix = "\\1";

    public RunEntry(string Command, string Suffix, char? Slot)
    {
        this.Command = Command;
        this.Suffix = Suffix;
        this.Slot = Slot;
    }

    public string Command { get; }

    /// <summary>The backslash and show-command digit Explorer appends to each stored command.</summary>
    public string Suffix { get; }

    /// <summary>The registry value name (a-z), or null until the entry is first saved.</summary>
    public char? Slot { get; }

    public override string ToString() => Command;

    internal string RawValue => Command + Suffix;

    internal static RunEntry Parse(char slot, string raw)
    {
        return raw is [.., '\\', _] && char.IsAsciiDigit(raw[^1])
            ? new RunEntry(raw[..^2], raw[^2..], slot)
            : new RunEntry(raw, string.Empty, slot);
    }
}
