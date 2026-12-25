# Run from the project root with PowerShell on x64 Windows. Never touches the live EXE.
[CmdletBinding()]
param([string]$MerchantFile,[switch]$LicenseOnly)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The x64 .NET Framework C# compiler is required for development builds.' }
$source = Join-Path $PSScriptRoot 'RadialWheel.cs'
$match = [regex]::Match([IO.File]::ReadAllText($source), 'AssemblyInformationalVersion\("(\d+\.\d+\.\d+)"\)')
if (!$match.Success) { throw 'Missing release version' }
$version = $match.Groups[1].Value
$name = "Orpuff-$version-win-x64"
$dist = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'dist')).FullName
$work = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot ('build\' + [guid]::NewGuid().ToString('N')))).FullName
$zip = Join-Path $dist "$name.zip"
if ((Test-Path -LiteralPath $zip) -or (Test-Path -LiteralPath "$zip.sha256")) { throw 'Keep existing releases intact. Archive the previous ZIP and checksum before rebuilding this version.' }
$exe = Join-Path $work 'Orpuff.exe'
$icon = Join-Path $work 'RadialWheel.ico'
$tool = Join-Path $work 'ExportIcon.exe'
$flags = @('/nologo','/platform:x64','/optimize+','/debug-','/warnaserror+')
if($LicenseOnly -and !$MerchantFile){throw "License verification requires a public key file"}
if($MerchantFile) {
    $merchantPath=(Resolve-Path -LiteralPath $MerchantFile).Path
    $lines=[IO.File]::ReadAllLines($merchantPath)
    if($lines.Length -ne 2 -or $lines[0] -cnotmatch '^https://[a-zA-Z0-9.-]+(:[0-9]+)?/$' -or
        [Convert]::FromBase64String($lines[1]).Length -lt 256){throw 'Expected HTTPS origin with trailing slash and public RSA modulus only'}
    if($LicenseOnly) {
        $keyFile=Join-Path $work "license-public.txt"
        [IO.File]::WriteAllText($keyFile,$lines[1],[Text.Encoding]::ASCII)
        $flags += "/resource:$keyFile,Orpuff.LicensePublic"
    } else {
        $flags += "/resource:$merchantPath,Orpuff.Merchant"
    }
}
& $compiler @flags /target:exe "/out:$tool" (Join-Path $PSScriptRoot 'tools\ExportIcon.cs')
if ($LASTEXITCODE) { throw 'Icon exporter compilation failed' }
$header = Join-Path $work 'Header.png'
& $tool $icon (Join-Path $PSScriptRoot 'Orpuff.ico') $header
if ($LASTEXITCODE) { throw 'Icon export failed' }
& $compiler @flags /target:winexe "/win32icon:$icon" "/resource:$header,Orpuff.Header.png" "/out:$exe" "/resource:$PSScriptRoot\AppCatalog.tsv,Orpuff.AppCatalog.tsv" $source (Join-Path $PSScriptRoot 'QuickAccess.cs') (Join-Path $PSScriptRoot 'Pro.cs') (Join-Path $PSScriptRoot 'StartupLink.cs') (Join-Path $PSScriptRoot 'Appearance.cs')
if ($LASTEXITCODE) { throw 'Release build failed' }
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if ($info.ProductVersion -ne $version -or $info.FileVersion -ne "$version.0" -or
    $info.OriginalFilename -ne 'Orpuff.exe' -or $info.ProductName -ne 'Orpuff') { throw 'Incorrect PE version information' }
$readme = Join-Path $PSScriptRoot 'README.txt'
if ((Get-Content -LiteralPath $readme -TotalCount 1) -ne "ORPUFF $version") { throw 'README version mismatch' }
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
$setupName = "Setup.exe"
$setup = Join-Path $dist $setupName
if ((Test-Path -LiteralPath $setup) -or (Test-Path -LiteralPath "$setup.sha256")) { throw 'Installer already exists' }
& $compiler @flags /target:winexe "/win32icon:$icon" "/resource:$header,Orpuff.Header.png" "/resource:$exe,Orpuff.exe" "/out:$work\$setupName" (Join-Path $PSScriptRoot 'StartupLink.cs') (Join-Path $PSScriptRoot 'Appearance.cs') (Join-Path $PSScriptRoot 'installer\Installation.cs') (Join-Path $PSScriptRoot 'installer\Setup.cs')
if ($LASTEXITCODE) { throw 'Installer compilation failed' }
if ([Diagnostics.FileVersionInfo]::GetVersionInfo("$work\$setupName").ProductVersion -ne $version) { throw 'Setup version mismatch' }
[IO.File]::Copy("$work\$setupName",$setup)
$hash = (Get-FileHash -LiteralPath $setup).Hash
[IO.File]::WriteAllText("$setup.sha256", "$hash  $setupName" + [Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Output "Unsigned installer $setup"
Write-Output "SHA256 $hash"


