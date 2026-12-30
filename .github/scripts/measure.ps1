$ErrorActionPreference = 'Stop'
if ($env:KIND -eq 'old') { Invoke-WebRequest https://github.com/TheDouglife/chroma-rgb-connect/releases/download/v1.1.1/ChromaRGBConnectSetup-1.1.1.exe -OutFile setup.exe; $f = (Resolve-Path setup.exe).Path } else { $f = (Get-ChildItem dl -Recurse -Filter *.exe | Select-Object -First 1).FullName }
if ($env:KIND -eq 'new-bootstrap') { Invoke-WebRequest 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile wv.exe; $w=[Diagnostics.Stopwatch]::StartNew(); Start-Process ./wv.exe -ArgumentList '/silent','/install' -Wait; "bootstrap $($w.Elapsed.TotalSeconds)" }
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class W { [StructLayout(LayoutKind.Sequential)] public struct R { public int L,T,Ri,B; }
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, out R r);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w); }
'@
$i=[Diagnostics.Stopwatch]::StartNew(); $p = Start-Process $f -ArgumentList '/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART' -PassThru; $null=$p.Handle; [void]$p.WaitForExit(300000); $inst=$i.Elapsed.TotalSeconds
foreach ($n in 1..2) {
  $w=[Diagnostics.Stopwatch]::StartNew(); $app = Start-Process "$env:ProgramFiles\Chroma RGB Connect\ChromaConnect.App.exe" -PassThru; $win=0;$wv=0;$drawn=0
  while ($w.Elapsed.TotalSeconds -lt 60 -and -not $drawn) {
    if (-not $wv -and (Get-Process msedgewebview2 -ErrorAction SilentlyContinue)) { $wv=$w.Elapsed.TotalSeconds }
    $app.Refresh(); if ($app.MainWindowHandle -ne 0) { if(-not $win){$win=$w.Elapsed.TotalSeconds}
      $r = New-Object W+R; [void][W]::SetForegroundWindow($app.MainWindowHandle); [void][W]::GetWindowRect($app.MainWindowHandle, [ref]$r)
      if ($r.Ri - $r.L -gt 200 -and $r.B - $r.T -gt 200) {
        $b = New-Object Drawing.Bitmap ($r.Ri-$r.L), ($r.B-$r.T); $g=[Drawing.Graphics]::FromImage($b); $g.CopyFromScreen($r.L,$r.T,0,0,$b.Size); $seen = New-Object 'Collections.Generic.HashSet[int]'
        for ($x=0;$x -lt $b.Width;$x+=9){ for($y=0;$y -lt $b.Height;$y+=5){ [void]$seen.Add($b.GetPixel($x,$y).ToArgb()) } }
        if ($seen.Count -ge 20) { $drawn = $w.Elapsed.TotalSeconds } } }
    Start-Sleep -Milliseconds 30 }
  Write-Host ("COLD {0} start{1} install={2:n1} window={3:n2} webview={4:n2} drawn={5:n2}" -f $env:KIND,$n,$inst,$win,$wv,$drawn)
  $app | Stop-Process -Force; Start-Sleep 3 }
