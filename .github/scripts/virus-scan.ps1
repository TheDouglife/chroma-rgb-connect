# Scans the installer and every file it installs with Microsoft Defender, and fails when anything is found.
# The result is written to ./release-checks/virus-scan.txt.
$ErrorActionPreference = 'Stop'

$defender = Get-ChildItem "$env:ProgramData\Microsoft\Windows Defender\Platform\*\MpCmdRun.exe" -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
if (-not $defender) { $defender = "$env:ProgramFiles\Windows Defender\MpCmdRun.exe" }

# GitHub's build machines turn most of Defender off. These settings turn on what a scan needs, on this machine only.
Set-MpPreference -DisableArchiveScanning $false -PUAProtection Enabled -ScanAvgCPULoadFactor 100
& $defender -SignatureUpdate | Write-Host

function Test-Clean([string]$path) {
    # Without remediation the scan also ignores the folders that the build machine excludes.
    $text = & $defender -Scan -ScanType 3 -File $path -DisableRemediation | Out-String
    $code = $LASTEXITCODE
    Write-Host "Scan of $path ended with code $code.`n$text"
    if ($code -notin 0, 2 -or ($code -eq 2 -and $text -notmatch 'threat')) { throw "Defender could not scan $path." }
    return $code -eq 0
}

# The standard harmless test file must be found, or a clean result would mean nothing. It is put together here,
# so that this script is not taken for a virus itself.
$control = Join-Path $env:RUNNER_TEMP 'scan-control'
New-Item -ItemType Directory -Force $control | Out-Null
$test = 'X5O!P%@AP[4\PZX54(P^)7CC)7}$' + 'EICAR-STANDARD-' + 'ANTIVIRUS-TEST-FILE!$H+H*'
[IO.File]::WriteAllText("$control\test.com", $test)
if (Test-Clean $control) { throw 'Defender did not find its own test file, so the scan does not work.' }
Remove-Item $control -Recurse -Force

$installer = Get-Item installer/ChromaRGBConnectSetup-*.exe
$folder = Get-Item src/Installer/obj/installer-input
foreach ($path in $installer.FullName, $folder.FullName) {
    if (-not (Test-Clean $path)) { throw "Defender found a threat in $path. Do not release this build." }
}

$status = Get-MpComputerStatus
if ($status.AntivirusSignatureLastUpdated -lt (Get-Date).AddDays(-3)) { throw 'The virus definitions are out of date.' }
$result = @"
Microsoft Defender found no threats.

File:         $($installer.Name)
SHA-256:      $((Get-FileHash $installer -Algorithm SHA256).Hash.ToLower())
Also scanned: the $(@(Get-ChildItem $folder -Recurse -File).Count) files inside the installer
Scanned:      $((Get-Date).ToUniversalTime().ToString('yyyy-MM-dd HH:mm')) UTC
Engine:       $($status.AMEngineVersion)
Definitions:  $($status.AntivirusSignatureVersion) ($($status.AntivirusSignatureLastUpdated.ToUniversalTime().ToString('yyyy-MM-dd')))
Build:        $env:GITHUB_SERVER_URL/$env:GITHUB_REPOSITORY/actions/runs/$env:GITHUB_RUN_ID
"@
New-Item -ItemType Directory -Force release-checks | Out-Null
Set-Content release-checks/virus-scan.txt $result
Write-Host $result
