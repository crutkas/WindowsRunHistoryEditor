// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace RunHistoryEditor.Core;

public enum SaveResult
{
    Saved,

    /// <summary>The stored history changed after it was loaded; nothing was written.</summary>
    Conflict,
}

/// <summary>An editable copy of the Run dialog history. Nothing is written until <see cref="Save"/>.</summary>
public sealed class RunHistory(IRunMruStore store)
{
    public const int MaxEntries = 26;

    // The Run dialog's edit box holds MAX_PATH - 1 characters.
    public const int MaxCommandLength = 259;

    private readonly Stack<RunEntry[]> _undo = new();
    private RunMruData _loaded = RunMruData.Empty;
    private RunEntry[] _original = [];
    private RunEntry[] _entries = [];

    public IReadOnlyList<RunEntry> Entries => _entries;

    public bool IsDirty => !_entries.SequenceEqual(_original);

    public bool CanUndo => _undo.Count > 0;

    public void Load()
    {
        var data = store.Read();
        SetLoaded(data);
    }

    /// <summary>Checks a command before it is added, or before it replaces the entry at <paramref name="editIndex"/>.</summary>
    /// <returns>A message to show the user, or null when the command is valid.</returns>
    public string? Validate(string command, int? editIndex = null)
    {
        command = command.Trim();
        if (command.Length == 0)
        {
            return "Enter a command.";
        }

        if (command.Length > MaxCommandLength)
        {
            return $"Commands can be at most {MaxCommandLength} characters.";
        }

        if (command.Any(char.IsControl))
        {
            return "Commands can't contain line breaks or control characters.";
        }

        if (editIndex is null && _entries.Length >= MaxEntries)
        {
            return $"Run keeps at most {MaxEntries} entries. Delete one first.";
        }

        for (var i = 0; i < _entries.Length; i++)
        {
            if (i != editIndex && string.Equals(_entries[i].Command, command, StringComparison.OrdinalIgnoreCase))
            {
                return "That command is already in the list.";
            }
        }

        return null;
    }

    public void Add(string command)
    {
        ThrowIfInvalid(command, null);
        Apply([new RunEntry(command.Trim(), RunEntry.DefaultSuffix, null), .. _entries]);
    }

    public void Edit(int index, string command)
    {
        ThrowIfInvalid(command, index);
        var entry = _entries[index];
        var next = _entries.ToArray();

        // Without a suffix, a command that itself ends in "\1" would be misread on the next load.
        next[index] = entry with
        {
            Command = command.Trim(),
            Suffix = entry.Suffix.Length > 0 ? entry.Suffix : RunEntry.DefaultSuffix,
        };
        Apply(next);
    }

    public void Remove(int index) => Apply([.. _entries[..index], .. _entries[(index + 1)..]]);

    public void Move(int from, int to)
    {
        var next = _entries.ToList();
        var entry = next[from];
        next.RemoveAt(from);
        next.Insert(to, entry);
        Apply([.. next]);
    }

    public void Clear() => Apply([]);

    public void Undo()
    {
        if (_undo.TryPop(out var previous))
        {
            _entries = previous;
        }
    }

    /// <param name="overwrite">Save even if the stored history changed after it was loaded.</param>
    public SaveResult Save(bool overwrite = false)
    {
        var current = store.Read();
        if (!overwrite && !current.ContentEquals(_loaded))
        {
            return SaveResult.Conflict;
        }

        var next = BuildData();
        store.Write(current, next);
        SetLoaded(next);
        return SaveResult.Saved;
    }

    private void Apply(RunEntry[] next)
    {
        if (next.SequenceEqual(_entries))
        {
            return;
        }

        _undo.Push(_entries);
        _entries = next;
    }

    private void ThrowIfInvalid(string command, int? editIndex)
    {
        if (Validate(command, editIndex) is { } error)
        {
            throw new ArgumentException(error, nameof(command));
        }
    }

    private void SetLoaded(RunMruData data)
    {
        _loaded = data;
        _original = data.Order
            .Distinct()
            .Where(data.Values.ContainsKey)
            .Select(slot => RunEntry.Parse(slot, data.Values[slot]))
            .Where(entry => entry.Command.Length > 0)
            .ToArray();
        _entries = _original;
        _undo.Clear();
    }

    // Existing entries keep their slot, so a reorder only rewrites MRUList.
    private RunMruData BuildData()
    {
        var used = _entries.Where(entry => entry.Slot is not null).Select(entry => entry.Slot!.Value).ToHashSet();
        var free = new Queue<char>(Enumerable.Range('a', MaxEntries).Select(c => (char)c).Where(c => !used.Contains(c)));
        var values = new Dictionary<char, string>();
        var order = string.Empty;
        foreach (var entry in _entries)
        {
            var slot = entry.Slot ?? free.Dequeue();
            values[slot] = entry.RawValue;
            order += slot;
        }

        return new RunMruData(order, values);
    }
}
