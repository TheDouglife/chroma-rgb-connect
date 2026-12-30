// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using BlazorDesktop.Wpf;
using ChromaConnect.Common.Extensions;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Windows.UI.ViewManagement;

namespace ChromaConnect.App.Shell.Services;

/// <summary>
/// The sizes the window can have.
/// </summary>
public enum WindowSize
{
    /// <summary>
    /// The normal window with everything in it.
    /// </summary>
    Full,

    /// <summary>
    /// A small widget with the effects.
    /// </summary>
    Small,

    /// <summary>
    /// A bar with only the current effect.
    /// </summary>
    Mini
}

/// <summary>
/// Switches the window between its normal size and the widget sizes, and remembers the choice on this PC.
/// </summary>
public sealed partial class WindowSizeService
{
    private const double Margin = 16;
    private const int LeftButton = 1;
    private const int RightButton = 2;

    private readonly DialogService _dialogService;
    private readonly string _path;
    private readonly UISettings _uiSettings = new();

    private BlazorDesktopWindow? _window;
    private WindowPlacement _placement;
    private Rect _fullBounds;
    private Size _fullMinimum;
    private bool _fullMaximized;
    private double _fullZoom = 1;
    private bool _applying;
    private WindowSize _beforeDialog;

    /// <summary>
    /// Occurs when the size, or the possibility to change it, changes.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// The size of the window.
    /// </summary>
    public WindowSize Current { get; private set; }

    /// <summary>
    /// If the widget sizes stay in front of other windows.
    /// </summary>
    public bool KeepInFront => !_placement.BehindOtherWindows;

    /// <summary>
    /// If the page in the window has a widget to show. The first-run pages do not.
    /// </summary>
    public bool Available
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;

            if (!value)
            {
                Change(WindowSize.Full, false);
            }

            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Creates a <see cref="WindowSizeService"/> instance.
    /// </summary>
    /// <param name="configuration">The <see cref="IConfiguration"/>.</param>
    /// <param name="dialogService">The <see cref="DialogService"/>.</param>
    public WindowSizeService(IConfiguration configuration, DialogService dialogService)
    {
        _dialogService = dialogService;
        _path = Path.Combine(configuration.GetChromaConnectPath("data"), "window.json");
        _placement = WindowPlacement.Load(_path);
    }

    /// <summary>
    /// Starts to manage a window, and gives it the size it had last time. Does nothing if that already happened.
    /// </summary>
    /// <param name="window">The window.</param>
    public void Attach(BlazorDesktopWindow window)
    {
        if (_window != null)
        {
            return;
        }

        _window = window;
        _fullMinimum = new(window.MinWidth, window.MinHeight);
        _fullBounds = new(double.NaN, double.NaN, window.Width, window.Height);

        window.PreviewKeyDown += OnPreviewKeyDown;
        window.StateChanged += OnStateChanged;
        window.LocationChanged += (_, _) => RememberPosition();
        window.DpiChanged += (_, _) => window.Dispatcher.BeginInvoke(FitWidget);
        _uiSettings.TextScaleFactorChanged += (_, _) => window.Dispatcher.BeginInvoke(FitWidget);
        _dialogService.DialogsChanged += OnDialogsChanged;
        Application.Current.Exit += (_, _) => _placement.Save(_path);

        if (_placement.Size != WindowSize.Full)
        {
            // The window is still minimized until its page is ready, so nobody sees the change.
            Current = _placement.Size;
            Apply();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Changes the size of the window.
    /// </summary>
    /// <param name="size">The new size.</param>
    public void Change(WindowSize size)
    {
        if (size == WindowSize.Full || Available)
        {
            Change(size, true);
        }
    }

    /// <summary>
    /// Changes the size of the window once the mouse button is up. Menus act when it goes down, and a window that moves
    /// away from the mouse in between can miss that it was released, and then ignore the next click.
    /// </summary>
    /// <param name="size">The new size.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public async Task ChangeAfterClick(WindowSize size)
    {
        for (var i = 0; i < 100 && (GetAsyncKeyState(LeftButton) < 0 || GetAsyncKeyState(RightButton) < 0); i++)
        {
            await Task.Delay(20);
        }

        // The page needs a moment to receive it too.
        await Task.Delay(50);

        Change(size);
    }

    /// <summary>
    /// Changes if the widget sizes stay in front of other windows.
    /// </summary>
    /// <param name="value">The new value.</param>
    public void SetKeepInFront(bool value)
    {
        _placement = _placement with { BehindOtherWindows = !value };
        _placement.Save(_path);

        _window?.Topmost = value && Current != WindowSize.Full;
    }

    private void Change(WindowSize size, bool remember)
    {
        if (_window == null || size == Current)
        {
            return;
        }

        if (Current == WindowSize.Full)
        {
            LeaveFull();
        }

        Current = size;
        Apply();

        if (remember)
        {
            _placement = _placement with { Size = size };
            _placement.Save(_path);
        }

        Changed?.Invoke();
    }

    private void LeaveFull()
    {
        if (_window!.IsFullscreen)
        {
            _window.ToggleFullScreen();
        }

        _fullMaximized = _window.WindowState == WindowState.Maximized;
        _fullZoom = _window.WebView.WebView.ZoomFactor;

        if (_fullMaximized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _fullBounds = new(_window.Left, _window.Top, _window.ActualWidth, _window.ActualHeight);
    }

    private void Apply()
    {
        var isWidget = Current != WindowSize.Full;

        _applying = true;

        try
        {
            _window!.MinWidth = 0;
            _window.MinHeight = 0;
            _window.MaxWidth = double.PositiveInfinity;
            _window.MaxHeight = double.PositiveInfinity;
            // Also keeps Windows from maximizing a widget that is dragged to the edge of the screen.
            _window.ResizeMode = isWidget ? ResizeMode.CanMinimize : ResizeMode.CanResize;
            _window.Topmost = isWidget && KeepInFront;

            // Everything in a widget has its place, so it can't be zoomed. Larger text comes from Windows instead.
            _window.WebView.WebView.ZoomFactor = isWidget ? 1 : _fullZoom;
            _window.WebView.WebView.CoreWebView2?.Settings.IsZoomControlEnabled = !isWidget;

            if (isWidget)
            {
                Resize();
                Place();
            }
            else
            {
                RestoreFull();
            }
        }
        finally
        {
            _applying = false;
        }
    }

    private void RestoreFull()
    {
        _window!.Width = _fullBounds.Width;
        _window.Height = _fullBounds.Height;
        _window.MinWidth = _fullMinimum.Width;
        _window.MinHeight = _fullMinimum.Height;

        if (double.IsNaN(_fullBounds.X))
        {
            // The app started as a widget, so the window was never this large.
            var area = SystemParameters.WorkArea;

            _window.Left = area.Left + Math.Max(0, (area.Width - _window.Width) / 2);
            _window.Top = area.Top + Math.Max(0, (area.Height - _window.Height) / 2);
        }
        else
        {
            _window.Left = _fullBounds.X;
            _window.Top = _fullBounds.Y;
        }

        if (_fullMaximized && _window.WindowState == WindowState.Normal)
        {
            _window.WindowState = WindowState.Maximized;
        }
    }

    /// <summary>
    /// Makes the page inside the window exactly as large as the widget.
    /// </summary>
    private void Resize()
    {
        var page = GetPageSize(Current, _uiSettings.TextScaleFactor);

        SetFixedSize(page.Width + 6, page.Height + 3);

        if (_window!.WindowState == WindowState.Normal && _window.IsLoaded)
        {
            // How thick the edges are depends on the version of Windows and the scale of the screen.
            _window.UpdateLayout();

            SetFixedSize(
                page.Width + _window.ActualWidth - _window.WebView.ActualWidth,
                page.Height + _window.ActualHeight - _window.WebView.ActualHeight);
        }
    }

    private void SetFixedSize(double width, double height)
    {
        _window!.MinWidth = 0;
        _window.MinHeight = 0;
        _window.MaxWidth = width;
        _window.MaxHeight = height;
        _window.Width = width;
        _window.Height = height;
        _window.MinWidth = width;
        _window.MinHeight = height;
    }

    private void Place()
    {
        if (_placement.GetPosition(Current) is { } position)
        {
            _window!.Left = position.X;
            _window.Top = position.Y;

            // The screen it was on can be gone. A minimized window has no real place yet, so it is checked when it opens.
            if (_window.WindowState != WindowState.Normal || MonitorFromWindow(new WindowInteropHelper(_window).Handle, 0) != 0)
            {
                return;
            }
        }

        var area = SystemParameters.WorkArea;

        _window!.Left = area.Right - _window.Width - Margin;
        _window.Top = area.Bottom - _window.Height - Margin;
    }

    private void FitWidget()
    {
        if (Current == WindowSize.Full)
        {
            return;
        }

        _applying = true;

        try
        {
            Resize();
        }
        finally
        {
            _applying = false;
        }
    }

    private void RememberPosition()
    {
        if (!_applying && Current != WindowSize.Full && _window!.WindowState == WindowState.Normal && _window.IsVisible)
        {
            _placement = _placement.WithPosition(Current, new(_window.Left, _window.Top));
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (Current == WindowSize.Full)
        {
            return;
        }

        if (_window!.WindowState == WindowState.Maximized)
        {
            // Windows can still be asked to maximize the widget. The large size is the full window.
            _window.Dispatcher.BeginInvoke(() =>
            {
                _window.WindowState = WindowState.Normal;
                Change(WindowSize.Full);
            });
        }
        else if (_window.WindowState == WindowState.Normal)
        {
            _applying = true;

            try
            {
                Resize();
                Place();
            }
            finally
            {
                _applying = false;
            }
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 && Current != WindowSize.Full)
        {
            // The window itself then fills the screen.
            Change(WindowSize.Full);

            return;
        }

        if (!Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.RightCtrl))
        {
            return;
        }

        // A dialog needs the full window.
        if (e.Key is >= Key.D1 and <= Key.D3 && !_dialogService.Dialogs.Any())
        {
            e.Handled = true;
            Change((WindowSize)(e.Key - Key.D1));
        }
    }

    private void OnDialogsChanged()
    {
        if (_window!.Dispatcher.CheckAccess())
        {
            FollowDialogs();
        }
        else
        {
            _window.Dispatcher.BeginInvoke(FollowDialogs);
        }
    }

    /// <summary>
    /// Shows the full window while a dialog is open, because dialogs do not fit in a widget.
    /// </summary>
    private void FollowDialogs()
    {
        if (_dialogService.Dialogs.Any())
        {
            if (Current != WindowSize.Full)
            {
                _beforeDialog = Current;
                Change(WindowSize.Full, false);
            }
        }
        else if (_beforeDialog != WindowSize.Full)
        {
            var size = _beforeDialog;
            _beforeDialog = WindowSize.Full;

            if (Available)
            {
                Change(size, false);
            }
        }
    }

    /// <summary>
    /// Gets how large the page of a widget is.
    /// </summary>
    /// <param name="size">The size of the window.</param>
    /// <param name="textScale">The text size that the user chose in Windows. The page grows with it as a whole.</param>
    /// <returns>The size in units of the window.</returns>
    internal static Size GetPageSize(WindowSize size, double textScale)
    {
        return size == WindowSize.Mini ? new(330 * textScale, 64 * textScale) : new(340 * textScale, 420 * textScale);
    }

    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int key);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);
}

/// <summary>
/// What the app remembers about its window.
/// </summary>
internal sealed record WindowPlacement
{
    public WindowSize Size { get; init; }

    public Point? Small { get; init; }

    public Point? Mini { get; init; }

    public bool BehindOtherWindows { get; init; }

    public Point? GetPosition(WindowSize size)
    {
        return size == WindowSize.Mini ? Mini : Small;
    }

    public WindowPlacement WithPosition(WindowSize size, Point position)
    {
        return size == WindowSize.Mini ? this with { Mini = position } : this with { Small = position };
    }

    public static WindowPlacement Load(string path)
    {
        try
        {
            var placement = File.Exists(path) ? JsonSerializer.Deserialize<WindowPlacement>(File.ReadAllText(path)) : null;

            return placement != null && Enum.IsDefined(placement.Size) ? placement : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The window then opens in its normal size next time.
        }
    }
}
