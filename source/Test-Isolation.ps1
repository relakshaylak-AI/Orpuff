param([Parameter(Mandatory)][string]$TestLicense,[Parameter(Mandatory)][string]$MerchantFile)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\Test-Candidate.ps1" -MerchantFile $MerchantFile
$x=[IO.File]::ReadAllText($TestLicense).Trim()
foreach($v in @($x,$x.Replace('ORPUFF-TEST-','ORPUFF-PRO-'))){if($p.GetMethod('Valid',$f).Invoke($null,@($v))){throw 'test ticket accepted'}}
'PASS packaged verifier rejects test license and renamed test license'
