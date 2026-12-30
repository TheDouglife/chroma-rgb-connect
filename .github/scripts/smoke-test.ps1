# Installs the packaged app, starts it and checks that it draws a real window.
# Screenshots and logs are left in ./smoke-test.
$ErrorActionPreference = 'Stop'

$output = Join-Path (Get-Location) 'smoke-test'
New-Item -ItemType Directory -Force $output | Out-Null

$installer = Get-ChildItem 'src/Installer/bin' -Filter 'ChromaRGBConnectSetup-*.exe' -Recurse |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
$install = Start-Process $installer.FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=$output\install.log" -PassThru
# Start-Process -Wait would also wait for the lighting service, which the installer leaves running.
$null = $install.Handle
if (-not $install.WaitForExit(300000)) { throw 'The installer did not finish within five minutes.' }
if ($install.ExitCode -ne 0) { throw "The installer exited with code $($install.ExitCode)." }

$appFolder = Join-Path $env:ProgramFiles 'Chroma RGB Connect'
if (-not (Test-Path "$appFolder\runtimes\win-x64\native\ChromaConnect.OpenRGB.exe")) {
    throw 'The installed app has no lighting engine.'
}
if (Get-ChildItem $appFolder -Recurse -Filter 'WinRing0*') { throw 'The flagged WinRing0 driver is still installed.' }

Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class NativeWindow {
    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern int GetMenuItemCount(IntPtr menu);
    [DllImport("user32.dll")] private static extern IntPtr GetSubMenu(IntPtr menu, int position);
    [DllImport("user32.dll")] private static extern uint GetMenuState(IntPtr menu, uint position, uint byPosition);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetMenuString(IntPtr menu, uint position, StringBuilder text, int size, uint byPosition);
    public static string[] DescribeMenu(IntPtr menu) {
        var result = new List<string>();
        for (var i = 0; i < GetMenuItemCount(menu); i++) {
            var text = new StringBuilder(256);
            GetMenuString(menu, (uint)i, text, text.Capacity, 0x400);
            var children = GetSubMenu(menu, i);
            var isChecked = children == IntPtr.Zero && (GetMenuState(menu, (uint)i, 0x400) & 8) != 0;
            result.Add(text + (children != IntPtr.Zero ? $" > {GetMenuItemCount(children)} items" : "") + (isChecked ? " (checked)" : ""));
        }
        return result.ToArray();
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    public static List<string> Describe(uint owner) {
        var result = new List<string>();
        EnumWindows((window, _) => {
            GetWindowThreadProcessId(window, out var id);
            if (id == owner) {
                var name = new StringBuilder(256);
                GetClassName(window, name, name.Capacity);
                GetWindowRect(window, out var r);
                result.Add($"visible={IsWindowVisible(window)} size={r.Right - r.Left}x{r.Bottom - r.Top} class={name}");
            }
            return true;
        }, IntPtr.Zero);
        return result;
    }
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
}
'@

# The build machine can run without a taskbar, and then there is no system tray to test.
Write-Host "Taskbar: $([NativeWindow]::FindWindow('Shell_TrayWnd', [NullString]::Value)), explorer: $(@(Get-Process explorer -ErrorAction SilentlyContinue).Count)"
if ([NativeWindow]::FindWindow('Shell_TrayWnd', [NullString]::Value) -eq 0) {
    Start-Process explorer.exe
    foreach ($attempt in 1..60) {
        if ([NativeWindow]::FindWindow('Shell_TrayWnd', [NullString]::Value) -ne 0) { break }
        Start-Sleep -Milliseconds 500
    }
    Start-Sleep -Seconds 5
    Write-Host "Taskbar after starting it: $([NativeWindow]::FindWindow('Shell_TrayWnd', [NullString]::Value))"
}

$started = [Diagnostics.Stopwatch]::StartNew()
$app = Start-Process "$appFolder\ChromaConnect.App.exe" -PassThru
$colors = 0
$firstDrawn = $null

try {
    foreach ($second in 1..40) {
        Start-Sleep -Seconds 1
        $app.Refresh()
        if ($app.HasExited) { throw "The app exited with code $($app.ExitCode)." }
        if ($app.MainWindowHandle -eq 0) { continue }

        $rect = New-Object NativeWindow+Rect
        [NativeWindow]::SetForegroundWindow($app.MainWindowHandle) | Out-Null
        [NativeWindow]::GetWindowRect($app.MainWindowHandle, [ref]$rect) | Out-Null
        $width = $rect.Right - $rect.Left
        $height = $rect.Bottom - $rect.Top
        if ($width -lt 200 -or $height -lt 200) { continue }

        $bitmap = New-Object Drawing.Bitmap $width, $height
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        $graphics.CopyFromScreen($rect.Left, $rect.Top, 0, 0, $bitmap.Size)

        # A blank window has a handful of colors. Drawn text has many because of anti-aliasing.
        $seen = New-Object 'Collections.Generic.HashSet[int]'
        for ($x = 0; $x -lt $width; $x += 3) {
            for ($y = 0; $y -lt $height; $y += 3) { [void]$seen.Add($bitmap.GetPixel($x, $y).ToArgb()) }
        }
        $colors = $seen.Count
        if ($null -eq $firstDrawn -and $colors -ge 20) { $firstDrawn = $started.Elapsed.TotalSeconds }
        if ($second % 5 -eq 0 -or $second -eq 2) { $bitmap.Save("$output\window-$($second.ToString('00'))s.png") }
        $graphics.Dispose()
        $bitmap.Dispose()
        if ($null -ne $firstDrawn -and $second -ge 25) { break }
    }

    if (-not (Get-Process 'ChromaRGBConnect.Service' -ErrorAction SilentlyContinue)) { throw 'The lighting service is not running.' }
    if (-not (Get-Process 'ChromaConnect.OpenRGB' -ErrorAction SilentlyContinue)) { throw 'The lighting engine is not running.' }
    if (-not (Get-NetTCPConnection -LocalPort 22742 -State Listen -ErrorAction SilentlyContinue)) { throw 'The lighting engine does not accept connections.' }
    if ($null -eq $firstDrawn) { throw "The window stayed blank. Only $colors colors were found in it." }
    if (@(Get-Process 'ChromaRGBConnect.Service').Count -ne 1) { throw 'More than one lighting service is running.' }
    Write-Host ("The window was first seen drawn after {0:n1} seconds, with {1} colors at the end." -f $firstDrawn, $colors)
}
finally {
    Write-Host '--- Windows of the app'
    [NativeWindow]::Describe([uint32]$app.Id) | Write-Host
    Write-Host '--- Text in the window'
    try {
        if (-not $app.HasExited -and $app.MainWindowHandle -ne 0) {
            $root = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
            $root.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) |
                ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -Unique -First 80 | Write-Host
        }
    }
    catch { Write-Host "The window text could not be read: $_" }
    Write-Host '--- WebView2'
    Get-Process msedgewebview2 -ErrorAction SilentlyContinue | Measure-Object | ForEach-Object { Write-Host "$($_.Count) processes" }
    foreach ($log in Get-ChildItem "$env:LOCALAPPDATA\ChromaConnect\logs" -File -Recurse -ErrorAction SilentlyContinue) {
        Write-Host "--- $($log.Name)"
        Get-Content $log.FullName -Tail 60 | Write-Host
    }
    Write-Host '--- Windows error events'
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2; StartTime = (Get-Date).AddMinutes(-10) } -ErrorAction SilentlyContinue |
        Select-Object -First 5 | ForEach-Object { Write-Host $_.Message }
    Copy-Item "$env:LOCALAPPDATA\ChromaConnect\logs\*" $output -ErrorAction SilentlyContinue
    Get-Process | Where-Object Name -match 'Chroma' | Select-Object Name, Id, WorkingSet64, CPU | Format-Table | Out-String | Tee-Object "$output\processes.txt"
}

# The program must carry the current icon, which the taskbar and shortcuts show. The largest image is the last one.
$icon = [IO.File]::ReadAllBytes("$PSScriptRoot\..\..\src\App\wwwroot\favicon.ico")
$entry = 6 + 16 * ([BitConverter]::ToUInt16($icon, 4) - 1)
$image = [BitConverter]::ToString($icon, [BitConverter]::ToInt32($icon, $entry + 12), [BitConverter]::ToInt32($icon, $entry + 8))
if (-not [BitConverter]::ToString([IO.File]::ReadAllBytes("$appFolder\ChromaConnect.App.exe")).Contains($image)) {
    throw 'The installed app has an old icon.'
}
Write-Host 'The installed app has the current icon.'

# How heavy the app is while nothing happens.
$size = (Get-ChildItem $appFolder -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("The installed app takes {0:n0} MB. The installer is {1:n0} MB." -f $size, ($installer.Length / 1MB))
$before = @{}
$watched = Get-Process 'ChromaConnect.App', 'ChromaRGBConnect.Service', 'ChromaConnect.OpenRGB'
$watched | ForEach-Object { $before[$_.Id] = $_.TotalProcessorTime.TotalMilliseconds }
Start-Sleep -Seconds 15
foreach ($process in $watched) {
    $process.Refresh()
    Write-Host ("{0}: {1:n2}% of one processor core, {2:n0} MB private memory, {3:n0} MB working set" -f $process.Name,
        (($process.TotalProcessorTime.TotalMilliseconds - $before[$process.Id]) / 150), ($process.PrivateMemorySize64 / 1MB), ($process.WorkingSet64 / 1MB))
}

foreach ($notice in 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt', 'licenses\GPL-2.0.txt') {
    if (-not (Test-Path "$appFolder\$notice")) { throw "$notice is not installed." }
}

# The menus are not on the first-run pages, so go through those first. Then real mouse clicks must open the About window,
# and File and Exit must close the app. The title bar around the menus also drags the window, which once swallowed the clicks.
$window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
function Find-Item([string]$name) {
    foreach ($attempt in 1..60) {
        $all = $window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition)
        foreach ($element in $all) {
            try { if ($element.Current.Name -eq $name -or $element.Current.Name -like "$name Alt+*" -or $element.Current.Name -like "$name Ctrl+*" -or $element.Current.Name -eq "$name F11") { return $element } } catch { }
        }
        Start-Sleep -Milliseconds 250
    }
    $all | ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -Unique -First 40 | Write-Host
    throw "$name was not found in the window."
}
foreach ($name in 'Choose brands', 'Find my devices') {
    (Find-Item $name).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Click-Item([string]$name) {
    $item = Find-Item $name
    # The page can still be moving right after it opens.
    if ($name -eq 'Help') { Start-Sleep -Seconds 2 }
    $bounds = $item.Current.BoundingRectangle
    Write-Host "Clicking $name at $bounds"
    $screen = [Windows.Forms.Screen]::PrimaryScreen.Bounds
    if ($bounds.X + $bounds.Width / 2 -ge $screen.Width -or $bounds.Y + $bounds.Height / 2 -ge $screen.Height) { throw "$name is outside of the screen of $($screen.Width)x$($screen.Height)." }
    [NativeWindow]::SetForegroundWindow($app.MainWindowHandle) | Out-Null
    [NativeWindow]::SetCursorPos([int]($bounds.X + $bounds.Width / 2), [int]($bounds.Y + $bounds.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 300
    [NativeWindow]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 100
    [NativeWindow]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
}
foreach ($name in 'Help', 'About Chroma RGB Connect') { Click-Item $name }
Find-Item 'Source code on GitHub' | Out-Null
Start-Sleep -Seconds 1
Write-Host '--- Text with the About window open'
$window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) |
    ForEach-Object { try { $_.Current.Name } catch { } } | Where-Object { $_ } | Select-Object -Unique -Last 25 | Write-Host
[Windows.Forms.SendKeys]::SendWait('{ESC}')
Start-Sleep -Seconds 1

# Full screen must show a way back to the normal window.
foreach ($name in 'View', 'Full screen') { Click-Item $name }
Find-Item 'Exit full screen' | Out-Null
Start-Sleep -Seconds 1
Click-Item 'Exit full screen'
Find-Item 'Minimize' | Out-Null
Start-Sleep -Seconds 1
Write-Host 'Exit full screen returned to the normal window.'

# The View menu must turn the window into a widget and back. The pictures are in the log, because this is the only place that draws them.
function Get-WindowBounds {
    $rect = New-Object NativeWindow+Rect
    [NativeWindow]::GetWindowRect($app.MainWindowHandle, [ref]$rect) | Out-Null
    return New-Object Drawing.Rectangle $rect.Left, $rect.Top, ($rect.Right - $rect.Left), ($rect.Bottom - $rect.Top)
}
function Save-Picture([string]$name) {
    $bounds = Get-WindowBounds
    $bitmap = New-Object Drawing.Bitmap $bounds.Width, $bounds.Height
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $graphics.CopyFromScreen($bounds.Location, [Drawing.Point]::Empty, $bounds.Size)
    $graphics.Dispose()
    $bitmap.Save("$output\$name.png")
    $stream = New-Object IO.MemoryStream
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Jpeg)
    $bitmap.Dispose()
    Write-Host "PICTURE $name $([Convert]::ToBase64String($stream.ToArray()))"
}
function Test-WidgetSize([string]$name, [int]$width, [int]$height) {
    foreach ($attempt in 1..20) {
        $bounds = Get-WindowBounds
        # Windows adds invisible edges for the shadow.
        if ($bounds.Width -ge $width -and $bounds.Width -le $width + 40 -and $bounds.Height -ge $height -and $bounds.Height -le $height + 40) {
            Write-Host "$name is at $bounds"
            return
        }
        Start-Sleep -Milliseconds 250
    }
    throw "$name has the wrong size: $bounds"
}
$fullBounds = Get-WindowBounds
foreach ($name in 'View', 'Small widget') { Click-Item $name }
Test-WidgetSize 'The small widget' 340 420
Start-Sleep -Seconds 1
Click-Item 'Fire'
Start-Sleep -Seconds 1
Save-Picture 'small-clicked'
Find-Item 'Brightness' | Out-Null
Start-Sleep -Seconds 1
Save-Picture 'small'
Click-Item 'Mini widget'
Test-WidgetSize 'The mini widget' 330 64
Click-Item 'Next effect'
Find-Item 'Lava' | Out-Null
Start-Sleep -Seconds 1
Save-Picture 'mini'
Click-Item 'Small widget'
Test-WidgetSize 'The small widget' 340 420
Click-Item 'Full window'
Find-Item 'Help' | Out-Null
Start-Sleep -Seconds 1
if ((Get-WindowBounds) -ne $fullBounds) { throw "The full window came back at $(Get-WindowBounds) instead of $fullBounds." }
Write-Host 'The window turns into both widgets and back.'

# The menu no longer has zoom, but people who need larger text can still use the keys.
$normal = (Find-Item 'Help').Current.BoundingRectangle.Width
[NativeWindow]::SetForegroundWindow($app.MainWindowHandle) | Out-Null
[Windows.Forms.SendKeys]::SendWait('^{ADD}^{ADD}')
Start-Sleep -Seconds 1
$zoomed = (Find-Item 'Help').Current.BoundingRectangle.Width
[Windows.Forms.SendKeys]::SendWait('^0')
Start-Sleep -Seconds 1
Write-Host "Help is $normal wide, and $zoomed after zooming in."
if ($zoomed -le $normal) { throw 'The keys for zooming do nothing.' }

# Minimizing must hide the window in the system tray, and starting the app again must bring it back.
function Wait-Window([bool]$visible, [string]$message) {
    foreach ($attempt in 1..40) {
        if ([NativeWindow]::IsWindowVisible($mainWindow) -eq $visible) { return }
        Start-Sleep -Milliseconds 250
    }
    Write-Host "Visible: $([NativeWindow]::IsWindowVisible($mainWindow)), minimized: $([NativeWindow]::IsIconic($mainWindow)), taskbar: $([NativeWindow]::FindWindow('Shell_TrayWnd', [NullString]::Value))"
    Get-Content "$env:LOCALAPPDATA\ChromaConnect\logs\ChromaConnect.App.log" -ErrorAction SilentlyContinue | Select-String 'WARN|FAIL|CRIT|Tray' | Write-Host
    throw $message
}
function Start-Again {
    $second = Start-Process "$appFolder\ChromaConnect.App.exe" -PassThru
    $null = $second.Handle
    if (-not $second.WaitForExit(15000)) { throw 'A second app kept running next to the first one.' }
    if ($second.ExitCode -ne 0) { throw "Starting the app again failed with code $($second.ExitCode)." }
    Wait-Window $true 'Starting the app again did not show its window.'
}
$mainWindow = $app.MainWindowHandle
# The screen of the build machine is only 1024 pixels wide, so the buttons on the right start outside of it.
[NativeWindow]::SetWindowPos($mainWindow, [IntPtr]::Zero, 0, 0, 980, 700, 0) | Out-Null
Start-Sleep -Seconds 1
Click-Item 'Minimize'
Wait-Window $false 'Minimizing did not hide the window in the system tray.'
Start-Again
Write-Host 'Minimizing hides the window in the system tray, and starting the app again shows it.'

# The menu of the icon. The message is the one that Windows sends for a right click.
$tray = [NativeWindow]::FindWindow([NullString]::Value, 'Chroma RGB Connect tray')
if ($tray -eq 0) { throw 'The system tray icon has no window.' }
function Open-TrayMenu {
    [NativeWindow]::PostMessage($tray, 0x8001, [IntPtr](300 -bor (300 -shl 16)), [IntPtr]0x1007B) | Out-Null
    foreach ($attempt in 1..40) {
        $popup = [NativeWindow]::FindWindow('#32768', [NullString]::Value)
        if ($popup -ne 0 -and [NativeWindow]::IsWindowVisible($popup)) { return [NativeWindow]::SendMessage($popup, 0x01E1, [IntPtr]::Zero, [IntPtr]::Zero) }
        Start-Sleep -Milliseconds 250
    }
    throw 'The menu of the system tray icon did not open.'
}
function Close-TrayMenu {
    foreach ($attempt in 1..40) {
        $popup = [NativeWindow]::FindWindow('#32768', [NullString]::Value)
        if ($popup -eq 0 -or -not [NativeWindow]::IsWindowVisible($popup)) { return }
        # Closes the menu, also when it has no keyboard focus here.
        [NativeWindow]::PostMessage($tray, 0x001F, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
        Start-Sleep -Milliseconds 250
    }
    throw 'The menu of the system tray icon did not close.'
}
function Choose-TrayItem([string]$key) {
    # Sent to the menu itself, so it works without keyboard focus. Each item is chosen by its first letter.
    [NativeWindow]::PostMessage($tray, 0x0102, [IntPtr][int][char]$key, [IntPtr]::Zero) | Out-Null
    foreach ($attempt in 1..40) {
        $popup = [NativeWindow]::FindWindow('#32768', [NullString]::Value)
        if ($popup -eq 0 -or -not [NativeWindow]::IsWindowVisible($popup)) { return }
        Start-Sleep -Milliseconds 250
    }
    throw "Choosing the item with $key did nothing."
}
$menu = Open-TrayMenu
$items = [NativeWindow]::DescribeMenu($menu)
$items | ForEach-Object { Write-Host "Tray menu: $_" }
if ($items[2] -ne 'Lights on (checked)') { throw 'The menu does not show that the lights are on.' }
if ($items.Count -ne 9 -or -not ($items | Where-Object { $_ -eq 'Effect > 20 items' }) -or -not ($items | Where-Object { $_ -eq 'Window > 3 items' })) { throw 'The menu of the system tray icon is not complete.' }
Choose-TrayItem 'l'
Start-Sleep -Seconds 1
$items = [NativeWindow]::DescribeMenu((Open-TrayMenu))
if ($items[2] -ne 'Lights on') { throw 'The menu did not turn the lights off.' }
Choose-TrayItem 'l'
Start-Sleep -Seconds 1
$items = [NativeWindow]::DescribeMenu((Open-TrayMenu))
if ($items[2] -ne 'Lights on (checked)') { throw 'The menu did not turn the lights on again.' }
Close-TrayMenu
Write-Host 'The menu of the system tray icon turns the lights off and on.'

# With the second switch the Close button hides the window too, and File and Exit must still close the app.
[NativeWindow]::SetForegroundWindow($mainWindow) | Out-Null
Click-Item 'Settings'
Click-Item 'Appearance'
Start-Sleep -Seconds 1
$switches = $window.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) |
    Where-Object { try { $_.Current.Name -like 'Keep running when I close the window*' -and $_.GetSupportedPatterns().ProgrammaticName -contains 'TogglePatternIdentifiers.Pattern' } catch { $false } }
if (@($switches).Count -ne 1) { throw 'The switch to keep the app running was not found.' }
$switch = @($switches)[0].GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
$switch.Toggle()
Start-Sleep -Seconds 1
if ($switch.Current.ToggleState -ne 'On') { throw 'The switch to keep the app running did not stay on.' }
[NativeWindow]::SetForegroundWindow($mainWindow) | Out-Null
[Windows.Forms.SendKeys]::SendWait('{ESC}')
Start-Sleep -Seconds 1
[NativeWindow]::PostMessage($mainWindow, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
Wait-Window $false 'Closing did not hide the window in the system tray.'
if ($app.HasExited) { throw 'Closing the window closed the app although it should keep running.' }
Start-Again
Start-Sleep -Seconds 1
Write-Host 'Closing hides the window in the system tray when the user chose that.'

foreach ($name in 'File', 'Exit') { Click-Item $name }
if (-not $app.WaitForExit(15000)) { throw 'File > Exit did not close the app.' }
Write-Host 'File > Exit closed the app.'

# The app must open as the widget it was closed as, and grow with the text size that is set in Windows.
$accessibility = 'HKCU:\Software\Microsoft\Accessibility'
New-Item -Force $accessibility | Out-Null
Set-ItemProperty $accessibility TextScaleFactor 150 -Type DWord
$placement = "$env:LOCALAPPDATA\ChromaConnect\window.json"
if (-not (Test-Path $placement)) { throw 'The app did not remember its window.' }
Write-Host "Remembered window: $(Get-Content $placement -Raw)"
Set-Content $placement '{"Size":2}'
$app = Start-Process "$appFolder\ChromaConnect.App.exe" -PassThru
foreach ($attempt in 1..60) {
    Start-Sleep -Milliseconds 500
    $app.Refresh()
    if ($app.MainWindowHandle -ne 0) { break }
}
$window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
$button = (Find-Item 'Next effect').Current.BoundingRectangle
Start-Sleep -Seconds 2
Write-Host "With larger text, the window is at $(Get-WindowBounds) and its button at $button"
Save-Picture 'mini-large-text'
Test-WidgetSize 'The mini widget with larger text' 495 96
if ($button.Width -lt 44) { throw 'The page does not follow the text size of Windows.' }
$app | Stop-Process -Force
Remove-ItemProperty $accessibility TextScaleFactor

# The assistant program must start, offer its four tools and refuse to act, because AI control is off by default.
$start = New-Object Diagnostics.ProcessStartInfo "$appFolder\ChromaRGBConnect.Mcp.exe"
$start.UseShellExecute = $false
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$mcp = [Diagnostics.Process]::Start($start)
try {
    foreach ($message in @(
        '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"smoke-test","version":"1"}}}'
        '{"jsonrpc":"2.0","method":"notifications/initialized"}'
        '{"jsonrpc":"2.0","id":2,"method":"tools/list"}'
        '{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"set_effect","arguments":{"effect":"Fire"}}}'
    )) { $mcp.StandardInput.WriteLine($message) }
    $mcp.StandardInput.Flush()

    $answers = @{}
    foreach ($id in 1..3) {
        $line = $mcp.StandardOutput.ReadLineAsync()
        if (-not $line.Wait(20000)) { throw "The assistant program did not answer request $id." }
        Write-Host $line.Result
        $answer = $line.Result | ConvertFrom-Json
        $answers[[int]$answer.id] = $answer
    }
    if (@($answers[2].result.tools).Count -ne 4) { throw 'The assistant program does not offer four tools.' }
    if (-not $answers[3].result.isError -or $answers[3].result.content[0].text -notmatch 'turned off') { throw 'An assistant could change the lights without permission.' }
}
finally { $mcp | Stop-Process -Force -ErrorAction SilentlyContinue }

# Install again with memory lighting, which adds a driver and a scheduled task.
# These stand for files of an older version, which an update must delete.
$oldFiles = "$appFolder\Microsoft.AspNetCore.Mvc.Core.dll", "$appFolder\mscordaccore_amd64_amd64_10.0.0.0.dll", "$appFolder\runtimes\win-x64\native\dxcompiler.dll"
Set-Content $oldFiles 'old'
$install = Start-Process $installer.FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/TASKS=memorylighting', "/LOG=$output\install-memory.log" -PassThru
$null = $install.Handle
if (-not $install.WaitForExit(300000)) { throw 'The second installation did not finish within five minutes.' }
if ($install.ExitCode -ne 0) { throw "The second installation exited with code $($install.ExitCode)." }

$leftBehind = @($oldFiles | Where-Object { Test-Path $_ })
if ($leftBehind) { throw "The update did not delete $($leftBehind -join ', ')." }

$taskName = 'Chroma RGB Connect Service'
$task = Get-ScheduledTask -TaskName $taskName
if ($task.Principal.RunLevel -ne 'Highest') { throw 'The scheduled task has no administrator rights.' }
if (-not (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO')) { throw 'PawnIO was not installed.' }
if (Test-Path "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp\Chroma RGB Connect.lnk") { throw 'The service would start twice after signing in.' }

# Starting the app without a running service must go through the task.
Get-Process 'ChromaRGBConnect.Service', 'ChromaConnect.App' -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2
$app = Start-Process "$appFolder\ChromaConnect.App.exe" -PassThru
Start-Sleep -Seconds 15
if (@(Get-Process 'ChromaRGBConnect.Service' -ErrorAction SilentlyContinue).Count -ne 1) { throw 'The app did not start exactly one service.' }
if ((Get-ScheduledTask -TaskName $taskName).State -ne 'Running') { throw 'The app did not use the scheduled task.' }
if (-not (Test-Path "$appFolder\engine-config\OpenRGB.json")) { throw 'The engine does not use its protected folder.' }
Write-Host 'Memory lighting: the driver, the scheduled task and the protected folder are in place.'
$app | Stop-Process -Force
