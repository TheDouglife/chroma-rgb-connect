$ErrorActionPreference = 'Stop'
$pf = "$env:ProgramFiles\Chroma RGB Connect"
function Stop-All { Get-Process 'ChromaConnect.App','ChromaRGBConnect.Service','ChromaConnect.OpenRGB' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 1500 }
function Install($file) { $p = Start-Process $file -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru; $null=$p.Handle; if (-not $p.WaitForExit(300000)) { throw 'slow' }; if ($p.ExitCode) { throw "exit $($p.ExitCode)" }; Stop-All }
Invoke-WebRequest https://github.com/TheDouglife/chroma-rgb-connect/releases/download/v1.1.1/ChromaRGBConnectSetup-1.1.1.exe -OutFile old.exe
Install (Resolve-Path old.exe).Path
Copy-Item $pf C:\old -Recurse
$new = (Get-ChildItem src/Installer/bin -Filter 'ChromaRGBConnectSetup-*.exe' -Recurse | Select-Object -First 1).FullName
Install $new
if (Test-Path "$pf\Microsoft.AspNetCore.Mvc.Core.dll") { throw 'old files stayed' }
Copy-Item $pf C:\new -Recurse
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class W { [StructLayout(LayoutKind.Sequential)] public struct R { public int L,T,Ri,B; }
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, out R r);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w); }
'@
$variants = [ordered]@{
  'old'          = @('C:\old', @{})
  'new'          = @('C:\new', @{})
  'new+nobudget' = @('C:\new', @{ DOTNET_GCgen0MaxBudget = '0x10000000' })
  'new+pgo'      = @('C:\new', @{ DOTNET_TieredPGO = '1' })
}
$rows = @()
foreach ($round in 0..5) { foreach ($name in $variants.Keys) {
  $dir, $vars = $variants[$name]
  foreach ($k in $vars.Keys) { [Environment]::SetEnvironmentVariable($k, $vars[$k]) }
  $w = [Diagnostics.Stopwatch]::StartNew()
  $app = Start-Process "$dir\ChromaConnect.App.exe" -PassThru
  $pipe = 0; $drawn = 0
  while ($w.Elapsed.TotalSeconds -lt 40 -and (-not $pipe -or -not $drawn)) {
    if (-not $pipe -and [IO.Directory]::GetFiles('\\.\pipe\', 'ChromaConnect').Count) { $pipe = $w.Elapsed.TotalSeconds }
    if (-not $drawn) { $app.Refresh(); if ($app.MainWindowHandle -ne 0) {
      $r = New-Object W+R; [void][W]::SetForegroundWindow($app.MainWindowHandle); [void][W]::GetWindowRect($app.MainWindowHandle, [ref]$r)
      if ($r.Ri - $r.L -gt 200 -and $r.B - $r.T -gt 200) {
        $b = New-Object Drawing.Bitmap ($r.Ri-$r.L), ($r.B-$r.T); $g=[Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($r.L,$r.T,0,0,$b.Size)
        $seen = New-Object 'Collections.Generic.HashSet[int]'
        for ($x=0;$x -lt $b.Width;$x+=9){ for($y=0;$y -lt $b.Height;$y+=5){ [void]$seen.Add($b.GetPixel($x,$y).ToArgb()) } }
        if ($seen.Count -ge 20) { $drawn = $w.Elapsed.TotalSeconds }
        $g.Dispose(); $b.Dispose() } } }
    Start-Sleep -Milliseconds 30
  }
  if ($round -gt 0) {
    Start-Sleep -Seconds 8
    $s = Get-Process ChromaRGBConnect.Service; $app.Refresh()
    $rows += [pscustomobject]@{ Name=$name; Drawn=$drawn; Pipe=$pipe; AppMB=$app.PrivateMemorySize64/1MB; AppWS=$app.WorkingSet64/1MB; SvcMB=$s.PrivateMemorySize64/1MB; SvcWS=$s.WorkingSet64/1MB; AppCpu=$app.CPU; SvcCpu=$s.CPU }
  }
  Stop-All
  foreach ($k in $vars.Keys) { [Environment]::SetEnvironmentVariable($k, $null) }
} }
foreach ($g in $rows | Group-Object Name) { $o = "MEDIAN {0,-13}" -f $g.Name; foreach ($c in 'Drawn','Pipe','AppMB','AppWS','SvcMB','SvcWS','AppCpu','SvcCpu') { $v = @($g.Group.$c | Sort-Object); $o += " {0}={1:n2}" -f $c, $v[[int][math]::Floor($v.Count/2)] }; Write-Host $o }
$rows | ForEach-Object { Write-Host ("RUN {0} drawn={1:n2} pipe={2:n2}" -f $_.Name,$_.Drawn,$_.Pipe) }
Write-Host "cores $env:NUMBER_OF_PROCESSORS"; Get-CimInstance Win32_Processor | Select-Object Name, L3CacheSize | Format-List | Out-String | Write-Host
