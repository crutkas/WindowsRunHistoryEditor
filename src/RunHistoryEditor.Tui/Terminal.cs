// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Runtime.InteropServices;
using System.Text;

namespace RunHistoryEditor.Tui;

/// <summary>Switches to the alternate screen, and puts the console back on dispose.</summary>
internal sealed partial class Terminal : IDisposable
{
    private const int StdOutputHandle = -11;
    private const uint EnableVirtualTerminalProcessing = 0x4;

    private readonly Encoding _originalEncoding = Console.OutputEncoding;
    private readonly uint? _originalMode;

    public Terminal()
    {
        if (OperatingSystem.IsWindows())
        {
            var handle = GetStdHandle(StdOutputHandle);
            if (GetConsoleMode(handle, out var mode))
            {
                _originalMode = mode;
                SetConsoleMode(handle, mode | EnableVirtualTerminalProcessing);
            }
        }

        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        Console.TreatControlCAsInput = true;
        Console.Write("\e[?1049h\e[?25l");
    }

    public (int Width, int Height) Size => (Math.Max(Console.WindowWidth, 1), Math.Max(Console.WindowHeight, 1));

    public void Write(string frame) => Console.Write(frame);

    /// <returns>The next key, or null if the window was resized first.</returns>
    public ConsoleKeyInfo? ReadKey((int Width, int Height) drawnSize)
    {
        while (!Console.KeyAvailable)
        {
            if (Size != drawnSize)
            {
                return null;
            }

            Thread.Sleep(15);
        }

        return Console.ReadKey(intercept: true);
    }

    public void Dispose()
    {
        Console.Write("\e[0m\e[?25h\e[?1049l");
        Console.TreatControlCAsInput = false;
        Console.OutputEncoding = _originalEncoding;
        if (OperatingSystem.IsWindows() && _originalMode is { } mode)
        {
            SetConsoleMode(GetStdHandle(StdOutputHandle), mode);
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetConsoleMode(nint handle, out uint mode);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetConsoleMode(nint handle, uint mode);
}
