// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Core.Services;
using ChromaConnect.App.Lighting.Services;
using ChromaConnect.App.Settings.Components;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.Common.Protos.Effects;
using Grpc.Core;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;

namespace ChromaConnect.App.Shell.Tray;

/// <summary>
/// Hides the window in the system tray, and lets the user change the lights from there.
/// </summary>
public sealed partial class TrayService : IDisposable
{
    private const string AppName = "Chroma RGB Connect";
    private static readonly TimeSpan s_menuTimeout = TimeSpan.FromSeconds(1);

    private readonly EffectsGrpc.EffectsGrpcClient _effectsClient;
    private readonly StatusMonitor _statusMonitor;
    private readonly DialogService _dialogService;
    private readonly LastEffect _lastEffect;
    private readonly TraySettings _settings;
    private readonly WindowSizeService _windowSizes;
    private readonly ILogger _logger;

    private Window? _window;
    private TrayIcon? _icon;
    private WindowState? _shownState;
    private bool _menuOpen;

    [LoggerMessage(0, LogLevel.Warning, "Windows did not show the system tray icon (error {Error}). The window minimizes to the taskbar.", EventName = "TrayIconMissing")]
    private static partial void LogTrayIconMissing(ILogger logger, int error);

    /// <summary>
    /// Creates a <see cref="TrayService"/> instance.
    /// </summary>
    /// <param name="effectsClient">The <see cref="EffectsGrpc.EffectsGrpcClient"/>.</param>
    /// <param name="statusMonitor">The <see cref="StatusMonitor"/>.</param>
    /// <param name="dialogService">The <see cref="DialogService"/>.</param>
    /// <param name="lastEffect">The <see cref="LastEffect"/>.</param>
    /// <param name="settings">The <see cref="TraySettings"/>.</param>
    /// <param name="windowSizes">The <see cref="WindowSizeService"/>.</param>
    /// <param name="logger">The <see cref="ILogger{TCategoryName}"/>.</param>
    public TrayService(EffectsGrpc.EffectsGrpcClient effectsClient, StatusMonitor statusMonitor, DialogService dialogService, LastEffect lastEffect, TraySettings settings, WindowSizeService windowSizes, ILogger<TrayService> logger)
    {
        _effectsClient = effectsClient;
        _statusMonitor = statusMonitor;
        _dialogService = dialogService;
        _lastEffect = lastEffect;
        _settings = settings;
        _windowSizes = windowSizes;
        _logger = logger;
    }

    /// <summary>
    /// Shows the icon of a window. Does nothing if it is already there.
    /// </summary>
    /// <param name="window">The window.</param>
    public void Attach(Window window)
    {
        if (_window != null)
        {
            return;
        }

        _window = window;
        _icon = new TrayIcon(AppName);
        _icon.Selected += ShowWindow;
        _icon.MenuRequested += async (x, y) => await ShowMenu(x, y);

        if (!_icon.IsShown)
        {
            LogTrayIconMissing(_logger, _icon.Error);
        }

        // The window starts minimized until its page is ready, and must not hide then.
        RememberState();
        _window.StateChanged += OnStateChanged;
        _window.Closing += OnClosing;

        SingleInstance.ShowRequested += OnShowRequested;
        SingleInstance.Listen();

        Application.Current.Exit += (_, _) =>
        {
            SingleInstance.Release();
            Dispose();
        };

        _ = _settings.Load();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _icon?.Dispose();
    }

    private void ShowWindow()
    {
        _window!.Show();

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = _shownState ?? WindowState.Normal;
        }

        _window.Activate();
    }

    private void HideWindow()
    {
        _window!.Hide();

        if (_settings.Loaded && !_settings.HintShown)
        {
            _icon!.ShowMessage("Still running in the system tray", "Click the icon to open the app again, or right-click it to change your lights.");
            _ = _settings.RememberHint();
        }
    }

    private void OnShowRequested()
    {
        _window!.Dispatcher.BeginInvoke(ShowWindow);
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_window!.WindowState != WindowState.Minimized)
        {
            RememberState();
        }
        else if (_shownState != null && _settings.MinimizeToTray && _icon!.IsShown)
        {
            HideWindow();
        }
    }

    private void RememberState()
    {
        if (_window!.WindowState != WindowState.Minimized)
        {
            _shownState = _window.WindowState;
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (!_settings.CloseToTray || !_icon!.IsShown)
        {
            return;
        }

        e.Cancel = true;

        // A window can't be hidden while it is closing. When the whole app exits, it closes anyway and has no handle later.
        _window!.Dispatcher.BeginInvoke(() =>
        {
            if (new WindowInteropHelper(_window).Handle != 0)
            {
                HideWindow();
            }
        });
    }

    private async Task ShowMenu(int x, int y)
    {
        if (_menuOpen)
        {
            return;
        }

        _menuOpen = true;

        try
        {
            var effect = await GetEffect();
            var chosen = TrayMenu.Show(_icon!.Handle, x, y, TrayMenu.Create(effect, _lastEffect.Kind, _windowSizes.Available ? _windowSizes.Current : null));

            switch (chosen?.Command)
            {
                case TrayCommand.Open:
                    ShowWindow();
                    break;
                case TrayCommand.SetEffect:
                    await SetEffect(chosen.Effect!);
                    break;
                case TrayCommand.Resize:
                    ShowWindow();
                    _windowSizes.Change(chosen.Size);
                    break;
                case TrayCommand.Settings:
                    ShowWindow();

                    if (!_dialogService.Dialogs.Any())
                    {
                        _dialogService.Open<SettingsDialog>();
                    }

                    break;
                case TrayCommand.Exit:
                    Application.Current.Shutdown();
                    break;
                case TrayCommand.None:
                case null:
                default:
                    break;
            }
        }
        finally
        {
            _menuOpen = false;
        }
    }

    private async Task<Effect?> GetEffect()
    {
        // The menu must open at once, so do not wait for a service that is known to be away.
        if (_statusMonitor.Current == null)
        {
            return null;
        }

        try
        {
            var effect = await _effectsClient.GetEffectAsync(new(), deadline: DateTime.UtcNow + s_menuTimeout);

            _lastEffect.Remember(effect);

            return effect;
        }
        catch (Exception ex) when (ex is RpcException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task SetEffect(Effect effect)
    {
        try
        {
            await _effectsClient.SetEffectAsync(effect);

            _lastEffect.Remember(effect);
        }
        catch (Exception ex) when (ex is RpcException or InvalidOperationException)
        {
            _icon!.ShowMessage("The lights could not be changed", "The lighting service did not answer. Try again in a few seconds.");
        }
    }
}
