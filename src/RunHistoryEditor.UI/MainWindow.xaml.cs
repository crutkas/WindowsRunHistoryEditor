// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using RunHistoryEditor.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace RunHistoryEditor.UI;

public sealed partial class MainWindow : Window
{
    private readonly RunHistory _history;
    private bool _dialogOpen;
    private bool _closeConfirmed;

    public MainWindow(RunHistory history, bool isDemo = false)
    {
        _history = history;
        InitializeComponent();

        if (isDemo)
        {
            Title = "Run history (demo)";
            AppTitleBar.Title = Title;
        }

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        // AppWindow sizes are physical pixels.
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new((int)(520 * scale), (int)(600 * scale)));
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(360 * scale);
            presenter.PreferredMinimumHeight = (int)(320 * scale);
        }

        AppWindow.Closing += OnClosing;
        TryStore(_history.Load);
        Refresh(0);
    }

    public ObservableCollection<RunEntry> Entries { get; } = [];

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint hwnd);

    private static bool IsKeyDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private void Refresh(int? select = null)
    {
        var index = select ?? EntryList.SelectedIndex;

        // Only touch rows that differ, so the scroll position survives an edit.
        for (var i = 0; i < _history.Entries.Count; i++)
        {
            var entry = _history.Entries[i];
            if (i < Entries.Count && Entries[i] == entry)
            {
                continue;
            }

            var existing = Entries.IndexOf(entry);
            if (existing > i)
            {
                Entries.Move(existing, i);
            }
            else
            {
                Entries.Insert(i, entry);
            }
        }

        while (Entries.Count > _history.Entries.Count)
        {
            Entries.RemoveAt(Entries.Count - 1);
        }

        EntryList.SelectedIndex = Math.Min(index, Entries.Count - 1);
        EmptyText.Visibility = Entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearItem.IsEnabled = Entries.Count > 0;
        UndoButton.IsEnabled = _history.CanUndo;
        SaveButton.IsEnabled = _history.IsDirty;
        StatusText.Text = $"{Entries.Count} of {RunHistory.MaxEntries} entries" + (_history.IsDirty ? " \u00B7 Unsaved changes" : string.Empty);
    }

    private void OnAddBoxTextChanged(object sender, TextChangedEventArgs e)
    {
        AddButton.IsEnabled = !string.IsNullOrWhiteSpace(AddBox.Text);
        Notice.IsOpen = false;
    }

    private void OnAddBoxKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            Add();
        }
    }

    private void OnAddClick(object sender, RoutedEventArgs e) => Add();

    private void Add()
    {
        if (_history.Validate(AddBox.Text) is { } error)
        {
            ShowNotice(error, InfoBarSeverity.Warning);
            return;
        }

        _history.Add(AddBox.Text);
        AddBox.Text = string.Empty;
        Refresh(0);
    }

    private async void OnEditClick(object sender, RoutedEventArgs e) => await EditAsync(IndexOf(sender));

    private void OnDeleteClick(object sender, RoutedEventArgs e) => Delete(IndexOf(sender));

    private async void OnListDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: RunEntry entry })
        {
            await EditAsync(Entries.IndexOf(entry));
        }
    }

    private async void OnListKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var index = EntryList.SelectedIndex;
        if (e.Key == VirtualKey.Z && IsKeyDown(VirtualKey.Control))
        {
            e.Handled = true;
            Undo();
        }
        else if (index < 0)
        {
            return;
        }
        else if (e.Key == VirtualKey.Delete)
        {
            e.Handled = true;
            Delete(index);
        }
        else if (e.Key == VirtualKey.F2)
        {
            e.Handled = true;
            await EditAsync(index);
        }
        else if (e.Key is VirtualKey.Up or VirtualKey.Down && IsKeyDown(VirtualKey.Menu))
        {
            e.Handled = true;
            var target = index + (e.Key == VirtualKey.Up ? -1 : 1);
            if (target >= 0 && target < Entries.Count)
            {
                _history.Move(index, target);
                Refresh(target);
                EntryList.ScrollIntoView(Entries[target]);
                FocusSelectedRow();
            }
        }
    }

    private void OnDragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        if (args.DropResult == DataPackageOperation.Move && args.Items is [RunEntry entry])
        {
            var from = _history.Entries.ToList().IndexOf(entry);
            var to = Entries.IndexOf(entry);
            if (from >= 0 && to >= 0)
            {
                _history.Move(from, to);
                Refresh(to);
                return;
            }
        }

        Refresh();
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        _history.Clear();
        Refresh();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (_history.IsDirty
            && await AskAsync("Reload the Run history?", "Your unsaved changes will be lost.", "Reload", null) != ContentDialogResult.Primary)
        {
            return;
        }

        Reload();
    }

    private void OnUndoClick(object sender, RoutedEventArgs e) => Undo();

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await SaveAsync();

    private async void OnSaveAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (_history.IsDirty && !_dialogOpen)
        {
            await SaveAsync();
        }
    }

    private async void OnClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_closeConfirmed || !_history.IsDirty)
        {
            return;
        }

        args.Cancel = true;
        if (_dialogOpen)
        {
            return;
        }

        var result = await AskAsync("Save changes to the Run history?", null, "Save", "Don't save");
        if (result == ContentDialogResult.Secondary || (result == ContentDialogResult.Primary && await SaveAsync()))
        {
            _closeConfirmed = true;
            Close();
        }
    }

    private int IndexOf(object sender) =>
        sender is FrameworkElement { DataContext: RunEntry entry } ? Entries.IndexOf(entry) : -1;

    private void Delete(int index)
    {
        if (index < 0)
        {
            return;
        }

        _history.Remove(index);
        Refresh(index);
        FocusSelectedRow();
    }

    private void Undo()
    {
        if (_history.CanUndo)
        {
            _history.Undo();
            Refresh();
        }
    }

    private void Reload()
    {
        if (TryStore(_history.Load))
        {
            Notice.IsOpen = false;
        }

        Refresh(0);
    }

    // Deferred because the row's container doesn't exist until the list has processed the change.
    private void FocusSelectedRow()
    {
        DispatcherQueue.TryEnqueue(() =>
            (EntryList.ContainerFromIndex(EntryList.SelectedIndex) as Control)?.Focus(FocusState.Programmatic));
    }

    private async Task EditAsync(int index)
    {
        if (index < 0 || _dialogOpen)
        {
            return;
        }

        var input = new TextBox { Text = _history.Entries[index].Command, IsSpellCheckEnabled = false, Header = "Command" };
        var error = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.Resources["SystemFillColorCriticalBrush"],
            Visibility = Visibility.Collapsed,
        };
        var dialog = new ContentDialog
        {
            Title = "Edit entry",
            Content = new StackPanel { Spacing = 8, MinWidth = 280, Children = { input, error } },
            PrimaryButtonText = "OK",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        input.TextChanged += (_, _) =>
        {
            error.Text = _history.Validate(input.Text, index) ?? string.Empty;
            error.Visibility = error.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            dialog.IsPrimaryButtonEnabled = error.Text.Length == 0;
        };
        dialog.Opened += (_, _) =>
        {
            input.Focus(FocusState.Programmatic);
            input.SelectAll();
        };

        if (await ShowAsync(dialog) == ContentDialogResult.Primary && _history.Validate(input.Text, index) is null)
        {
            _history.Edit(index, input.Text);
            Refresh(index);
        }
    }

    private async Task<bool> SaveAsync()
    {
        var result = SaveResult.Conflict;
        if (!TryStore(() => result = _history.Save()))
        {
            return false;
        }

        if (result == SaveResult.Conflict)
        {
            var choice = await AskAsync(
                "The Run history changed",
                "Something else changed it after it was loaded here. Overwrite it with your version, or reload and lose your changes?",
                "Overwrite",
                "Reload");
            if (choice == ContentDialogResult.Secondary)
            {
                Reload();
            }

            if (choice != ContentDialogResult.Primary || !TryStore(() => _history.Save(overwrite: true)))
            {
                return false;
            }
        }

        Notice.IsOpen = false;
        Refresh();
        return true;
    }

    private async Task<ContentDialogResult> AskAsync(string title, string? message, string primary, string? secondary)
    {
        return await ShowAsync(new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = primary,
            SecondaryButtonText = secondary ?? string.Empty,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        });
    }

    // Only one ContentDialog can be open at a time.
    private async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
    {
        if (_dialogOpen)
        {
            return ContentDialogResult.None;
        }

        _dialogOpen = true;
        try
        {
            dialog.XamlRoot = Root.XamlRoot;
            dialog.RequestedTheme = Root.ActualTheme;
            dialog.Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"];
            return await dialog.ShowAsync();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private bool TryStore(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            ShowNotice(ex.Message, InfoBarSeverity.Error);
            return false;
        }
    }

    private void ShowNotice(string message, InfoBarSeverity severity)
    {
        Notice.Severity = severity;
        Notice.Message = message;
        Notice.IsOpen = true;
    }
}
