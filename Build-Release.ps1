# Run from the project root with PowerShell on x64 Windows. Never touches the live EXE.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The x64 .NET Framework C# compiler is required for development builds.' }
$source = Join-Path $PSScriptRoot 'RadialWheel.cs'
$match = [regex]::Match([IO.File]::ReadAllText($source), 'AssemblyInformationalVersion\("(\d+\.\d+\.\d+)"\)')
if (!$match.Success) { throw 'Missing release version' }
$version = $match.Groups[1].Value
$name = "RadialWheel-$version-win-x64"
$dist = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'dist')).FullName
$work = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot ('build\' + [guid]::NewGuid().ToString('N')))).FullName
$zip = Join-Path $dist "$name.zip"
if ((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath "$zip.sha256")) { throw 'Keep existing releases intact. Archive the previous ZIP and checksum before rebuilding this version.' }
$exe = Join-Path $work 'RadialWheel.exe'
$icon = Join-Path $work 'RadialWheel.ico'
$tool = Join-Path $work 'ExportIcon.exe'
$flags = @('/nologo','/platform:x64','/optimize+','/debug-','/warnaserror+')
& $compiler @flags /target:exe /define:DISCOVERY_TESTS /main:ExportIcon "/out:$tool" $source (Join-Path $PSScriptRoot 'tools\ExportIcon.cs')
if ($LASTEXITCODE) { throw 'Icon exporter compilation failed' }
& $tool $icon
if ($LASTEXITCODE) { throw 'Icon export failed' }
& $compiler @flags /target:winexe "/win32icon:$icon" "/out:$exe" $source
if ($LASTEXITCODE) { throw 'Release build failed' }
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if ($info.ProductVersion -ne $version -or $info.FileVersion -ne "$version.0" -or
    $info.OriginalFilename -ne 'RadialWheel.exe' -or $info.ProductName -ne 'Radial Wheel') { throw 'Incorrect PE version information' }
$readme = Join-Path $PSScriptRoot 'README.txt'
if ((Get-Content -LiteralPath $readme -TotalCount 1) -ne "RADIAL WHEEL $version") { throw 'README version mismatch' }
$batch = Join-Path $PSScriptRoot 'START-HERE.bat'
if ((Get-Content -Raw -LiteralPath $batch) -match 'taskkill|Stop-Process|csc\.exe') { throw 'Unexpected startup behavior' }

# Explicit file list. Never enumerate the workspace, old release directory or profile.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open((Join-Path $work "$name.zip"),[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($path in @($exe,$readme,$batch)) {
        $entry = "$name/" + [IO.Path]::GetFileName($path)
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$path,$entry)
    }
} finally { $archive.Dispose() }
[IO.File]::Copy((Join-Path $work "$name.zip"),$zip)
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
[IO.File]::WriteAllText("$zip.sha256", "$hash  $name.zip" + [Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output "Unsigned build $zip"
Write-Output "SHA256 $hash"
