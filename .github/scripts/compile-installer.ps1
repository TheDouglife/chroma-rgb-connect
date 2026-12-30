# Compiles the installer from the files that the publish step prepared.
param([switch]$AllowFailure)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$options = @("/p:InnoSetupCompilerPath=${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe")
if ($env:RELEASE_TAG) { $options += "/p:Version=$($env:RELEASE_TAG.TrimStart('v'))" }
if ($env:UNINSTALLER_FOLDER) { $options += "/p:InnoSetupArguments=/DSignedUninstallerDir=$env:UNINSTALLER_FOLDER" }

dotnet msbuild src/Installer/ChromaConnect.Installer.csproj -t:CompileInstaller -p:Configuration=Release -p:RuntimeIdentifier=win-x64 @options
if ($LASTEXITCODE -ne 0 -and -not $AllowFailure) { throw 'The installer was not compiled.' }
exit 0
