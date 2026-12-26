// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: Parallelize]

namespace RunHistoryEditor.Core.Tests;

[TestClass]
public sealed class RunHistoryTests
{
    [TestMethod]
    public void Load_FollowsMruOrderAndSkipsBrokenSlots()
    {
        var (history, _) = Load("bxab?", ('a', "cmd\\1"), ('b', "wt\\0"), ('c', "orphan\\1"));

        CollectionAssert.AreEqual(new[] { "wt", "cmd" }, Commands(history));
        Assert.IsFalse(history.IsDirty);
    }

    [TestMethod]
    public void Save_KeepsSlotsAndSuffixesAndRemovesDeletedAndOrphanedValues()
    {
        var (history, store) = Load("bad", ('a', "cmd\\1"), ('b', "wt\\0"), ('c', "orphan\\1"), ('d', "calc"));

        history.Remove(1);
        history.Edit(0, "wt -p PowerShell");
        history.Move(0, 1);

        Assert.AreEqual(SaveResult.Saved, history.Save());
        AssertStored(store, "db", ('b', "wt -p PowerShell\\0"), ('d', "calc"));
        Assert.IsFalse(history.IsDirty);
        Assert.IsFalse(history.CanUndo);
    }

    [TestMethod]
    public void Add_GoesToTopAndUsesFreeSlot()
    {
        var (history, store) = Load("ac", ('a', "cmd\\1"), ('c', "calc\\1"));

        history.Add("  C:\\tools\\1 ");
        history.Save();

        AssertStored(store, "bac", ('a', "cmd\\1"), ('b', "C:\\tools\\1\\1"), ('c', "calc\\1"));
        Assert.AreEqual("C:\\tools\\1", history.Entries[0].Command);
    }

    [TestMethod]
    public void Validate_RejectsWhatRunCannotStore()
    {
        var (history, _) = Load("ab", ('a', "cmd\\1"), ('b', "wt\\1"));

        Assert.IsNotNull(history.Validate("  "));
        Assert.IsNotNull(history.Validate("CMD"));
        Assert.IsNotNull(history.Validate("a\nb"));
        Assert.IsNotNull(history.Validate(new string('x', RunHistory.MaxCommandLength + 1)));
        Assert.IsNull(history.Validate("CMD", editIndex: 0));

        for (var i = 2; i < RunHistory.MaxEntries; i++)
        {
            history.Add($"command {i}");
        }

        Assert.IsNotNull(history.Validate("one too many"));
        Assert.IsNull(history.Validate("still editable", editIndex: 0));
        Assert.AreEqual(SaveResult.Saved, history.Save());
    }

    [TestMethod]
    public void Save_RefusesToOverwriteOutsideChangesUnlessTold()
    {
        var (history, store) = Load("a", ('a', "cmd\\1"));
        history.Clear();
        store.Data = Data("ba", ('a', "cmd\\1"), ('b', "ran meanwhile\\1"));

        Assert.AreEqual(SaveResult.Conflict, history.Save());
        Assert.AreEqual("ba", store.Data.Order);

        Assert.AreEqual(SaveResult.Saved, history.Save(overwrite: true));
        AssertStored(store, string.Empty);
    }

    [TestMethod]
    public void Undo_StepsBackToTheLoadedState()
    {
        var (history, _) = Load("ab", ('a', "cmd\\1"), ('b', "wt\\1"));

        history.Move(0, 1);
        history.Clear();
        history.Undo();
        CollectionAssert.AreEqual(new[] { "wt", "cmd" }, Commands(history));

        history.Undo();
        Assert.IsFalse(history.IsDirty);
        Assert.IsFalse(history.CanUndo);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void RegistryStore_RoundTripsThroughAScratchKey()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var path = $@"Software\RunHistoryEditorTests\{Guid.NewGuid():N}";
        try
        {
            var history = new RunHistory(new RegistryRunMruStore(path));
            history.Load();
            history.Add("cmd");
            history.Add("%TEMP%");
            history.Save();
            history.Remove(1);
            history.Save();

            var reloaded = new RunHistory(new RegistryRunMruStore(path));
            reloaded.Load();
            CollectionAssert.AreEqual(new[] { "%TEMP%" }, Commands(reloaded));
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(path)!;
            Assert.AreEqual(2, key.ValueCount);
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\RunHistoryEditorTests", throwOnMissingSubKey: false);
        }
    }

    private static (RunHistory History, InMemoryRunMruStore Store) Load(string order, params (char Slot, string Value)[] values)
    {
        var store = new InMemoryRunMruStore(Data(order, values));
        var history = new RunHistory(store);
        history.Load();
        return (history, store);
    }

    private static RunMruData Data(string order, params (char Slot, string Value)[] values) =>
        new(order, values.ToDictionary(v => v.Slot, v => v.Value));

    private static string[] Commands(RunHistory history) => history.Entries.Select(e => e.Command).ToArray();

    private static void AssertStored(InMemoryRunMruStore store, string order, params (char Slot, string Value)[] values) =>
        Assert.IsTrue(store.Data.ContentEquals(Data(order, values)), $"Stored: {store.Data.Order} {string.Join(", ", store.Data.Values)}");
}
