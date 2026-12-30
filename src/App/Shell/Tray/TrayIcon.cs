// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace ChromaConnect.App.Shell.Tray;

/// <summary>
/// An icon in the notification area of the Windows taskbar. Must be used on the thread that created it.
/// </summary>
internal sealed unsafe partial class TrayIcon : IDisposable
{
    private const int CallbackMessage = 0x8001;
    private const int ContextMenuMessage = 0x007B;
    private const int SelectNotification = 0x0400;
    private const int KeySelectNotification = 0x0401;

    private const uint AddIcon = 0;
    private const uint ModifyIcon = 1;
    private const uint DeleteIcon = 2;
    private const uint SetIconVersion = 4;

    private const uint HasMessage = 0x01;
    private const uint HasIcon = 0x02;
    private const uint HasTip = 0x04;
    private const uint HasInfo = 0x10;
    private const uint ShowTip = 0x80;

    // Windows uses the icon of the app in the message instead of a general symbol.
    private const uint InfoUsesAppIcon = 0x04;
    private const uint InfoUsesLargeIcon = 0x20;

    private const int SmallIconWidth = 49;

    private readonly HwndSource _source;
    private readonly string _tip;
    private readonly uint _taskbarCreatedMessage;
    private nint _icon;

    /// <summary>
    /// Occurs when the user clicks the icon, or chooses it with the keyboard.
    /// </summary>
    public event Action? Selected;

    /// <summary>
    /// Occurs when the user asks for the menu. The values are the position on the screen, in pixels.
    /// </summary>
    public event Action<int, int>? MenuRequested;

    /// <summary>
    /// If Windows shows the icon.
    /// </summary>
    public bool IsShown { get; private set; }

    /// <summary>
    /// The Windows error code if the icon could not be shown.
    /// </summary>
    public int Error { get; private set; }

    /// <summary>
    /// The window that receives the messages of the icon and owns its menu.
    /// </summary>
    public nint Handle => _source.Handle;

    /// <summary>
    /// Creates a <see cref="TrayIcon"/> instance and shows it.
    /// </summary>
    /// <param name="tip">The name of the icon.</param>
    public TrayIcon(string tip)
    {
        _tip = tip;
        _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

        // It has to be a normal window that is never shown. A message-only window is not told when the taskbar restarts.
        _source = new HwndSource(new HwndSourceParameters($"{tip} tray")
        {
            WindowStyle = unchecked((int)0x80000000),
            Width = 0,
            Height = 0
        });
        _source.AddHook(OnMessage);

        var size = GetSystemMetricsForDpi(SmallIconWidth, GetDpiForSystem());

        if (SHDefExtractIcon(Environment.ProcessPath!, 0, 0, out _icon, 0, (uint)size) != 0)
        {
            _icon = 0;
        }

        Show();
    }

    /// <summary>
    /// Shows a message next to the icon.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <param name="text">The text.</param>
    public void ShowMessage(string title, string text)
    {
        var data = CreateData();

        data.Flags = HasInfo;
        data.InfoFlags = InfoUsesAppIcon | InfoUsesLargeIcon;
        Copy(title, data.InfoTitle, 64);
        Copy(text, data.Info, 256);

        Shell_NotifyIcon(ModifyIcon, in data);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_source.IsDisposed)
        {
            return;
        }

        Shell_NotifyIcon(DeleteIcon, CreateData());
        IsShown = false;
        _source.Dispose();

        if (_icon != 0)
        {
            DestroyIcon(_icon);
            _icon = 0;
        }
    }

    private void Show()
    {
        var data = CreateData();

        data.Flags = HasMessage | HasIcon | HasTip | ShowTip;
        data.CallbackMessage = CallbackMessage;
        data.Icon = _icon;
        Copy(_tip, data.Tip, 128);

        IsShown = Shell_NotifyIcon(AddIcon, in data);

        if (!IsShown)
        {
            // Without a taskbar there is no place for the icon. Windows announces the taskbar when it starts.
            Error = Marshal.GetLastPInvokeError();

            return;
        }

        data.Version = 4;
        Shell_NotifyIcon(SetIconVersion, in data);
    }

    private NotifyIconData CreateData()
    {
        return new() { Size = (uint)sizeof(NotifyIconData), Window = _source.Handle, Id = 1 };
    }

    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == CallbackMessage)
        {
            handled = true;

            switch ((int)lParam & 0xFFFF)
            {
                case SelectNotification:
                case KeySelectNotification:
                    Selected?.Invoke();
                    break;
                case ContextMenuMessage:
                    // The position is signed, because a screen can be left of or above the main one.
                    MenuRequested?.Invoke((short)((long)wParam & 0xFFFF), (short)(((long)wParam >> 16) & 0xFFFF));
                    break;
                default:
                    break;
            }
        }
        else if (message == _taskbarCreatedMessage)
        {
            // The taskbar restarted and forgot all icons.
            Show();
        }

        return 0;
    }

    private static void Copy(string text, char* target, int capacity)
    {
        text.AsSpan(0, Math.Min(text.Length, capacity - 1)).CopyTo(new Span<char>(target, capacity));
    }

#pragma warning disable IDE1006 // The fields are public only within the app, because they mirror a structure of Windows.
    [StructLayout(LayoutKind.Sequential)]
    internal struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public nint Icon;
        public fixed char Tip[128];
        public uint State;
        public uint StateMask;
        public fixed char Info[256];
        public uint Version;
        public fixed char InfoTitle[64];
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }
#pragma warning restore IDE1006

    [LibraryImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool Shell_NotifyIcon(uint message, in NotifyIconData data);

    [LibraryImport("shell32.dll", EntryPoint = "SHDefExtractIconW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHDefExtractIcon(string file, int index, uint flags, out nint largeIcon, nint smallIcon, uint size);

    [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint RegisterWindowMessage(string name);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetricsForDpi(int index, uint dpi);

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForSystem();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint icon);
}
