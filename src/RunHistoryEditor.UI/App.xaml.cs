// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.UI.Xaml;
using RunHistoryEditor.Core;

namespace RunHistoryEditor.UI;

public partial class App : Application
{
    private Window? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var isDemo = Environment.GetCommandLineArgs().Contains("--demo");
        IRunMruStore store = isDemo ? InMemoryRunMruStore.CreateDemo() : new RegistryRunMruStore();
        _window = new MainWindow(new RunHistory(store), isDemo);
        _window.Activate();
    }
}
