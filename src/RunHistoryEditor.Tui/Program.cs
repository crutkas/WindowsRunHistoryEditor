// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Security;
using RunHistoryEditor.Core;
using RunHistoryEditor.Tui;

const string Usage = """
    Edit the Windows Run dialog (Win+R) history.

    Usage: runhistory [--demo]

      --demo    Use sample data and leave the registry alone
      --help    Show this help
    """;

if (args is ["--help" or "-h" or "-?" or "/?"])
{
    Console.WriteLine(Usage);
    return 0;
}

if (args is not ([] or ["--demo"]))
{
    Console.Error.WriteLine(Usage);
    return 2;
}

if (Console.IsInputRedirected || Console.IsOutputRedirected)
{
    Console.Error.WriteLine("runhistory needs an interactive terminal.");
    return 2;
}

IRunMruStore store;
if (args.Length > 0)
{
    store = InMemoryRunMruStore.CreateDemo();
}
else if (OperatingSystem.IsWindows())
{
    store = new RegistryRunMruStore();
}
else
{
    Console.Error.WriteLine("The Run history only exists on Windows. Try --demo.");
    return 2;
}

var history = new RunHistory(store);
try
{
    history.Load();
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
{
    Console.Error.WriteLine($"Couldn't read the Run history: {ex.Message}");
    return 1;
}

using var terminal = new Terminal();
new Screen(history, terminal, isDemo: args.Length > 0).Run();
return 0;
