// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.App.Lighting;
using ChromaConnect.App.Shell.Services;
using ChromaConnect.Common.Protos.Effects;
using System.Runtime.InteropServices;

namespace ChromaConnect.App.Shell.Tray;

/// <summary>
/// What an item of the tray menu does.
/// </summary>
internal enum TrayCommand
{
    None,
    Open,
    SetEffect,
    Resize,
    Settings,
    Exit
}

/// <summary>
/// An item of the tray menu. An item without text is a line.
/// </summary>
internal sealed record TrayMenuItem(string Text = "", TrayCommand Command = TrayCommand.None)
{
    /// <summary>
    /// The effect that the item starts.
    /// </summary>
    public Effect? Effect { get; init; }

    /// <summary>
    /// The size that the item gives the window.
    /// </summary>
    public WindowSize Size { get; init; }

    /// <summary>
    /// If the item has a check mark.
    /// </summary>
    public bool Checked { get; init; }

    /// <summary>
    /// If the user can choose the item.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// The items of the submenu.
    /// </summary>
    public IReadOnlyList<TrayMenuItem> Children { get; init; } = [];
}

/// <summary>
/// The menu of the tray icon, drawn by Windows.
/// </summary>
internal static partial class TrayMenu
{
    private const uint Grayed = 0x0001;
    private const uint Check = 0x0008;
    private const uint Popup = 0x0010;
    private const uint Separator = 0x0800;

    private const uint RightButton = 0x0002;
    private const uint ReturnCommand = 0x0100;

    private static readonly int[] s_brightnessLevels = [100, 75, 50, 25];
    private static readonly (WindowSize Size, string Name)[] s_sizes =
    [
        (WindowSize.Full, "Full window"),
        (WindowSize.Small, "Small widget"),
        (WindowSize.Mini, "Mini widget")
    ];

    /// <summary>
    /// Creates the items of the menu.
    /// </summary>
    /// <param name="effect">The effect that is running, or <see langword="null"/> while the lighting service does not answer.</param>
    /// <param name="lastKind">The effect that comes back when the lights are turned on.</param>
    /// <param name="size">The size of the window, or <see langword="null"/> while it can't change.</param>
    /// <returns>The items.</returns>
    public static IReadOnlyList<TrayMenuItem> Create(Effect? effect, EffectKind lastKind, WindowSize? size)
    {
        var isOn = effect != null && effect.Kind != EffectKind.Off;
        var effects = new List<TrayMenuItem>
        {
            CreateEffectItem(effect, EffectKind.Music, "Music"),
            CreateEffectItem(effect, EffectKind.Synapse, "Synapse")
        };

        foreach (var (_, options) in EffectCatalog.Groups)
        {
            effects.Add(new());
            effects.AddRange(options.Select(option => CreateEffectItem(effect, option.Kind, option.Name)));
        }

        return
        [
            new("Open Chroma RGB Connect", TrayCommand.Open),
            new(),
            CreateEffectItem(effect, isOn ? EffectKind.Off : lastKind, "Lights on") with { Checked = isOn },
            new("Effect") { Enabled = effect != null, Children = effects },
            // Synapse decides the brightness of its own colors.
            new("Brightness")
            {
                Enabled = isOn && effect!.Kind != EffectKind.Synapse,
                Children = [.. s_brightnessLevels.Select(level => new TrayMenuItem($"{level}%", TrayCommand.SetEffect)
                {
                    Effect = Change(effect, changed => changed.Brightness = level),
                    Checked = effect?.Brightness == level
                })]
            },
            new("Window")
            {
                Enabled = size != null,
                Children = [.. s_sizes.Select(option => new TrayMenuItem(option.Name, TrayCommand.Resize) { Size = option.Size, Checked = option.Size == size })]
            },
            new(),
            new("Settings", TrayCommand.Settings),
            new("Exit", TrayCommand.Exit)
        ];
    }

    /// <summary>
    /// Shows the menu and waits until the user chooses an item or closes it.
    /// </summary>
    /// <param name="owner">The window that owns the menu.</param>
    /// <param name="x">The horizontal position on the screen, in pixels.</param>
    /// <param name="y">The vertical position on the screen, in pixels.</param>
    /// <param name="items">The items.</param>
    /// <returns>The chosen item, or <see langword="null"/> if the user closed the menu.</returns>
    public static TrayMenuItem? Show(nint owner, int x, int y, IReadOnlyList<TrayMenuItem> items)
    {
        FollowWindowsTheme();

        var commands = new List<TrayMenuItem>();
        var menu = CreateNative(items, commands);

        try
        {
            // The first item is what a click on the icon does, which Windows shows in bold.
            SetMenuDefaultItem(menu, 0, 1);

            // Without this the menu stays open when the user clicks somewhere else.
            SetForegroundWindow(owner);

            var chosen = TrackPopupMenuEx(menu, RightButton | ReturnCommand, x, y, owner, 0);

            PostMessage(owner, 0, 0, 0);

            return chosen > 0 ? commands[chosen - 1] : null;
        }
        finally
        {
            // This also removes the submenus.
            DestroyMenu(menu);
        }
    }

    private static TrayMenuItem CreateEffectItem(Effect? effect, EffectKind kind, string name)
    {
        return new(name, TrayCommand.SetEffect)
        {
            Effect = Change(effect, changed => changed.Kind = kind),
            Checked = effect?.Kind == kind,
            Enabled = effect != null
        };
    }

    private static Effect? Change(Effect? effect, Action<Effect> change)
    {
        var changed = effect?.Clone();

        if (changed != null)
        {
            change(changed);
        }

        return changed;
    }

    private static nint CreateNative(IReadOnlyList<TrayMenuItem> items, List<TrayMenuItem> commands)
    {
        var menu = CreatePopupMenu();

        foreach (var item in items)
        {
            if (item.Text.Length == 0)
            {
                AppendMenu(menu, Separator, 0, null);

                continue;
            }

            var flags = (item.Enabled ? 0 : Grayed) | (item.Checked ? Check : 0);

            if (item.Children.Count > 0)
            {
                AppendMenu(menu, flags | Popup, CreateNative(item.Children, commands), item.Text);
            }
            else
            {
                commands.Add(item);
                AppendMenu(menu, flags, commands.Count, item.Text);
            }
        }

        return menu;
    }

    /// <summary>
    /// Makes the menu dark when Windows is. Windows has no documented way to ask for this.
    /// </summary>
    private static void FollowWindowsTheme()
    {
        try
        {
            _ = SetPreferredAppMode(1);
            FlushMenuThemes();
        }
        catch (EntryPointNotFoundException)
        {
            // The menu stays light.
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint CreatePopupMenu();

    [LibraryImport("user32.dll", EntryPoint = "AppendMenuW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AppendMenu(nint menu, uint flags, nint item, string? text);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetMenuDefaultItem(nint menu, uint item, uint byPosition);

    [LibraryImport("user32.dll")]
    private static partial int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("uxtheme.dll", EntryPoint = "#135")]
    private static partial int SetPreferredAppMode(int mode);

    [LibraryImport("uxtheme.dll", EntryPoint = "#136")]
    private static partial void FlushMenuThemes();
}
