# Local checks only. Does not run the release entry point or launch any configured app.
[CmdletBinding()]
param([string]$Version = '2.1.1')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
$name = "Orpuff-$Version-win-x64"
$zip = Join-Path $PSScriptRoot "dist\$name.zip"
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot 'RadialWheel.cs'
$work = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot ('build\QA ' + [guid]::NewGuid().ToString('N')))).FullName
try {
$expected = (Get-Content -LiteralPath "$zip.sha256" -Raw).Trim()
if ($expected -ne ((Get-FileHash -LiteralPath $zip).Hash + "  $name.zip")) { throw 'Checksum mismatch' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $allowed = @("$name/Orpuff.exe","$name/README.txt","$name/START-HERE.bat")
    $found = @($archive.Entries | ForEach-Object { $_.FullName })
    if ($found.Count -ne 3 -or (Compare-Object $allowed $found -CaseSensitive)) { throw 'Unexpected archive contents' }
} finally { $archive.Dispose() }
[IO.Compression.ZipFile]::ExtractToDirectory($zip,$work)
$package = Join-Path $work $name
$exe = Join-Path $package 'Orpuff.exe'
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
if ($info.FileVersion -ne "$Version.0" -or $info.ProductVersion -ne $Version -or
    $info.CompanyName -ne 'Orpuff' -or $info.OriginalFilename -ne 'Orpuff.exe') { throw 'Unexpected metadata' }
foreach ($item in Get-ChildItem -LiteralPath $package -File) {
    $bytes = [IO.File]::ReadAllBytes($item.FullName)
    $pattern = '([a-z]:\\Users\\|[a-z]:\\Documents and Settings\\|RadialWheel_[^\s]+_SingleInstance|config-before-|DISCOVERY_TESTS|taskkill|IconsBuild)'
    if ([Text.Encoding]::ASCII.GetString($bytes) -match $pattern -or
        [Text.Encoding]::Unicode.GetString($bytes) -match $pattern -or
        [Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1) -match $pattern) { throw "Private or development marker in $item" }
    if ($item.Extension -ne '.exe' -and (Get-FileHash $item.FullName).Hash -ne
        (Get-FileHash (Join-Path $PSScriptRoot $item.Name)).Hash) { throw 'Stale supporting file' }
}
Write-Output 'PASS checksum, ZIP allowlist, extraction, version and private-marker scan'
$flags = @('/nologo','/platform:x64','/optimize+','/warnaserror+')
Push-Location -LiteralPath $work
try {
    & $compiler @flags /target:exe "/out:$work\HotkeyChecks.exe" (Join-Path $PSScriptRoot 'tools\HotkeyChecks.cs')
    if ($LASTEXITCODE) { throw 'Build packaged hotkey checks' }
    & "$work\HotkeyChecks.exe" $exe
    if ($LASTEXITCODE) { throw 'Packaged hotkey regression failed' }
    # Give the batch file a separate test directory with spaces and no real launcher.
    $probe = [IO.Directory]::CreateDirectory((Join-Path $work 'Batch check')).FullName
    $bat = Join-Path $probe 'START-HERE.bat'
    Copy-Item -LiteralPath (Join-Path $package 'START-HERE.bat') -Destination $bat
    & $bat
    if ($LASTEXITCODE -ne 1) { throw 'Expected clean failure for missing executable' }
    & $compiler @flags /target:winexe "/out:$probe\Orpuff.exe" (Join-Path $PSScriptRoot 'tools\BatchProbe.cs')
    if ($LASTEXITCODE) { throw 'Build probe' }
    & $compiler @flags /target:exe "/out:$work\PortableChecks.exe" (Join-Path $PSScriptRoot 'tools\PortableChecks.cs')
    if ($LASTEXITCODE) { throw 'Build portable checks' }
    # Keep the detached probe from holding the test runner's output pipe open.
    Start-Process -FilePath $env:ComSpec -ArgumentList ('/d /c ""'+$bat+'""') -WindowStyle Hidden -RedirectStandardOutput "$probe\stdout.txt" -RedirectStandardError "$probe\stderr.txt"
    try {
        for ($i=0; $i -lt 80 -and !(Test-Path -LiteralPath "$probe\probe.ready"); $i++) { Start-Sleep -Milliseconds 50 }
        if (!(Test-Path -LiteralPath "$probe\probe.ready")) { throw 'Batch did not start adjacent probe' }
        Write-Output 'PASS startup helper with missing EXE and with a stand-in under a spaced path'
        & "$work\PortableChecks.exe" $exe $Version
        if ($LASTEXITCODE) { throw 'Packaged assembly check failed' }
    } finally { [IO.File]::WriteAllText("$probe\probe.done","done") }
    # Read real version resources from this inert fixture, never start it.
    '[assembly:System.Reflection.AssemblyTitle("Unfamiliar editor")] [assembly:System.Reflection.AssemblyProduct("PyCharm")] [assembly:System.Reflection.AssemblyCompany("JetBrains")] class Fixture { static void Main() {} }' | Set-Content -Encoding ASCII "$work\MetadataFixture.cs"
    & $compiler @flags /target:winexe "/out:$work\MetadataFixture.exe" "$work\MetadataFixture.cs"
    if ($LASTEXITCODE) { throw 'Compile metadata fixture' }
    & node (Join-Path $PSScriptRoot 'payments\test.mjs') "$work\fixture.txt"
    if ($LASTEXITCODE) { throw 'Payment tests failed' }
    foreach ($suite in @('ProfileChecks','DiscoveryTests','QuickAccessTests','BurstTests','IconTests')) {
        $file = if ($suite -eq 'ProfileChecks') { "tools\$suite.cs" } else { "$suite.cs" }
        & $compiler @flags /target:exe /define:DISCOVERY_TESTS "/main:$suite" "/out:$work\$suite.exe" "/resource:$PSScriptRoot\AppCatalog.tsv,Orpuff.AppCatalog.tsv" $source (Join-Path $PSScriptRoot 'QuickAccess.cs') (Join-Path $PSScriptRoot 'Pro.cs') (Join-Path $PSScriptRoot 'StartupLink.cs') (Join-Path $PSScriptRoot 'Appearance.cs') (Join-Path $PSScriptRoot $file)
        if ($LASTEXITCODE) { throw "Compile $suite" }
        & "$work\$suite.exe"
        if ($LASTEXITCODE) { throw "Failed $suite" }
    }
} finally { Pop-Location }

$setupName = "Setup.exe"
$setup = Join-Path $PSScriptRoot "dist\$setupName"
if ((Get-Content "$setup.sha256" -Raw).Trim() -ne ((Get-FileHash $setup).Hash + "  $setupName")) { throw 'Setup checksum mismatch' }
Copy-Item -LiteralPath $setup -Destination $work
Push-Location -LiteralPath $work
try {
    & $compiler @flags /target:exe "/reference:$work\$setupName" "/out:$work\LifecycleTests.exe" (Join-Path $PSScriptRoot 'installer\LifecycleTests.cs')
    if ($LASTEXITCODE) { throw 'Compile lifecycle tests' }
    & "$work\LifecycleTests.exe" $exe $Version
    if ($LASTEXITCODE) { throw 'Lifecycle tests failed' }
} finally { Pop-Location }
Write-Output 'PASS local checks and installer checksum'
} finally {
    $resolved = (Resolve-Path -LiteralPath $work).Path
    if ((Split-Path $resolved -Parent) -ne (Join-Path $PSScriptRoot 'build') -or
        (Split-Path $resolved -Leaf) -notmatch '^QA [0-9a-f]{32}$' -or
        ((Get-Item (Join-Path $PSScriptRoot 'build'),$resolved) | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }) -or
        (Get-ChildItem -LiteralPath $resolved -Force -Recurse -Attributes ReparsePoint)) { throw 'Unexpected QA path' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
