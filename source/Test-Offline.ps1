$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$dir=New-Item -ItemType Directory -Path ("build/offline-"+[Guid]::NewGuid().ToString('N'))
$exe=Join-Path $dir.FullName 'OfflineCheck.exe'
$ticket=Join-Path $dir.FullName 'fixture.orpuff'
$key=Join-Path $dir.FullName 'public.txt'
$fixture=Join-Path $dir.FullName 'fixture.txt'
node payments/test.mjs $fixture
if($LASTEXITCODE -ne 0){throw 'Payment fixture generation failed'}
$pub,$license=[IO.File]::ReadAllLines($fixture)
if(!$license -or !$pub){throw 'Missing fixture'}
[IO.File]::WriteAllText($ticket,$license)
[IO.File]::WriteAllText($key,$pub)
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /optimize+ /define:DISCOVERY_TESTS /main:OfflineCheck "/out:$exe" "/resource:$key,Orpuff.LicensePublic" /resource:AppCatalog.tsv,Orpuff.AppCatalog.tsv RadialWheel.cs Pro.cs Appearance.cs QuickAccess.cs StartupLink.cs tools\OfflineCheck.cs
if($LASTEXITCODE){throw 'build'}
foreach($phase in 'free','import','reload'){
 & $exe $dir.FullName $ticket $phase
 if($LASTEXITCODE){throw $phase}
}
