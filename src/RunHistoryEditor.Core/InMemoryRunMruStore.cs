// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace RunHistoryEditor.Core;

/// <summary>Backs demo mode and tests; never touches the registry.</summary>
public sealed class InMemoryRunMruStore(RunMruData data) : IRunMruStore
{
    public RunMruData Data { get; set; } = data;

    public static InMemoryRunMruStore CreateDemo()
    {
        return new InMemoryRunMruStore(new RunMruData("cadbfeg", new Dictionary<char, string>
        {
            ['a'] = "regedit\\1",
            ['b'] = "\\\\fileserver\\builds\\nightly\\1",
            ['c'] = "wt\\1",
            ['d'] = "%LOCALAPPDATA%\\Microsoft\\PowerToys\\1",
            ['e'] = "control appwiz.cpl\\1",
            ['f'] = "notepad C:\\Windows\\System32\\drivers\\etc\\hosts\\1",
            ['g'] = "services.msc\\1",
        }));
    }

    public RunMruData Read() => Data;

    public void Write(RunMruData current, RunMruData next) => Data = next;
}
