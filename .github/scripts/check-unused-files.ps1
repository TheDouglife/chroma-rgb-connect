# Checks that no program in the installer uses a .NET file that src/UnusedFiles.props leaves out. Such a program would build
# without an error and then stop at the moment it needs the file.
param([string]$Folder = 'src/Installer/obj/installer-input')

$ErrorActionPreference = 'Stop'
$list = [xml](Get-Content "$PSScriptRoot/../../src/UnusedFiles.props" -Raw)
$unused = @($list.SelectNodes('//UnusedFrameworkFile') | ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_.Include) })

$left = @($unused | Where-Object { Test-Path "$Folder/$_.dll" })
if ($left) { throw "These files should have been left out: $($left -join ', ')" }

$problems = @()
$missing = @()
foreach ($file in Get-ChildItem $Folder -File -Filter *.dll) {
    $reader = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead($file.FullName))
    try {
        if (-not $reader.HasMetadata) { continue }
        $metadata = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($reader)

        # Some libraries list every .NET file without using it, so look at the types and not only at that list.
        foreach ($handle in $metadata.TypeReferences) {
            $type = $metadata.GetTypeReference($handle)
            if ($type.ResolutionScope.Kind -ne 'AssemblyReference') { continue }
            $name = $metadata.GetString($metadata.GetAssemblyReference([Reflection.Metadata.AssemblyReferenceHandle]$type.ResolutionScope).Name)
            if ($unused -contains $name) { $problems += "$($file.Name) uses $name.dll" }
        }
    }
    finally { $reader.Dispose() }
}

# .NET refuses to start when a file on its list is missing.
foreach ($dependencies in Get-ChildItem $Folder -File -Filter *.deps.json) {
    $targets = (Get-Content $dependencies.FullName -Raw | ConvertFrom-Json -AsHashtable).targets
    foreach ($library in $targets.Values.Values) {
        foreach ($kind in 'runtime', 'native') {
            foreach ($path in @($library[$kind].Keys)) {
                if ($path -and -not (Test-Path "$Folder/$([IO.Path]::GetFileName($path))")) { $missing += "$($dependencies.Name) lists $path" }
            }
        }
    }
}

if ($problems -or $missing) { throw (@($problems) + @($missing) | Select-Object -Unique) -join "`n" }

$size = (Get-ChildItem $Folder -Recurse -File | Where-Object Name -NotLike 'VC_redist*' | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("No program needs one of the {0} files that were left out. The app takes {1:n0} MB when it is installed." -f $unused.Count, $size)
if ($size -gt 215) { throw 'The app got much bigger. Look for the cause, or raise this limit if the size is needed.' }
