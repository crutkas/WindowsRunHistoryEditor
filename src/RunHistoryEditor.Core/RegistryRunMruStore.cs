// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Runtime.Versioning;
using Microsoft.Win32;

namespace RunHistoryEditor.Core;

[SupportedOSPlatform("windows")]
public sealed class RegistryRunMruStore(string keyPath = RegistryRunMruStore.DefaultKeyPath) : IRunMruStore
{
    public const string DefaultKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU";

    private const string OrderValueName = "MRUList";

    public RunMruData Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(keyPath);
        if (key is null)
        {
            return RunMruData.Empty;
        }

        var values = new Dictionary<char, string>();
        for (var slot = 'a'; slot <= 'z'; slot++)
        {
            if (ReadString(key, slot.ToString()) is { } value)
            {
                values[slot] = value;
            }
        }

        return new RunMruData(ReadString(key, OrderValueName) ?? string.Empty, values);
    }

    public void Write(RunMruData current, RunMruData next)
    {
        using var key = Registry.CurrentUser.CreateSubKey(keyPath);

        // Values go first and deletions last, so MRUList never names a missing value if a write fails.
        foreach (var (slot, value) in next.Values)
        {
            if (!current.Values.TryGetValue(slot, out var existing) || existing != value)
            {
                key.SetValue(slot.ToString(), value, RegistryValueKind.String);
            }
        }

        if (current.Order != next.Order)
        {
            key.SetValue(OrderValueName, next.Order, RegistryValueKind.String);
        }

        foreach (var slot in current.Values.Keys.Where(slot => !next.Values.ContainsKey(slot)))
        {
            key.DeleteValue(slot.ToString(), throwOnMissingValue: false);
        }
    }

    private static string? ReadString(RegistryKey key, string name)
    {
        return key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
    }
}
