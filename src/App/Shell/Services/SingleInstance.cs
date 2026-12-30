// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Runtime.InteropServices;

namespace ChromaConnect.App.Shell.Services;

/// <summary>
/// Shows the window of the running app when the user starts the app again, because it can be hidden in the system tray.
/// </summary>
internal static partial class SingleInstance
{
    private const string EventName = "ChromaConnect.App.Show";
    private const string MutexName = "ChromaConnect.App";
    private const uint AnyProcess = uint.MaxValue;
    private static readonly TimeSpan s_exitTimeout = TimeSpan.FromSeconds(10);

    private static EventWaitHandle? s_event;
    private static RegisteredWaitHandle? s_registration;

    /// <summary>
    /// Occurs when the user starts the app again. It is raised on a background thread.
    /// </summary>
    public static event Action? ShowRequested;

    /// <summary>
    /// Asks an app that is already running to show its window.
    /// </summary>
    /// <returns><see langword="true"/> if there is one, so this one must exit.</returns>
    public static bool ShowRunningApp()
    {
        s_event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName, out var isFirst);

        if (!isFirst)
        {
            // Windows only lets the app that the user just started put a window in front, so it has to pass that on.
            AllowSetForegroundWindow(AnyProcess);
            s_event.Set();
            s_event.Dispose();

            return true;
        }

        // An app that is still exiting would make this one fail.
        var deadline = DateTime.UtcNow + s_exitTimeout;

        while (Mutex.TryOpenExisting(MutexName, out var mutex) && DateTime.UtcNow < deadline)
        {
            mutex.Dispose();
            Thread.Sleep(100);
        }

        return false;
    }

    /// <summary>
    /// Starts raising <see cref="ShowRequested"/>, also for a request that came before this call.
    /// </summary>
    public static void Listen()
    {
        if (s_event != null)
        {
            s_registration = ThreadPool.RegisterWaitForSingleObject(s_event, (_, _) => ShowRequested?.Invoke(), null, Timeout.Infinite, false);
        }
    }

    /// <summary>
    /// Lets a new app start, because this one is exiting.
    /// </summary>
    public static void Release()
    {
        s_registration?.Unregister(null);
        s_event?.Dispose();
        s_event = null;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(uint processId);
}
