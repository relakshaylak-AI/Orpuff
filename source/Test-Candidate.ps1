param([Parameter(Mandatory)][string]$MerchantFile)
$ErrorActionPreference='Stop'
$dist=Join-Path $PSScriptRoot 'dist'
$key=(Get-Content -LiteralPath $MerchantFile)[1]
$setup=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$dist\Setup.exe"))
$stream=$setup.GetManifestResourceStream('Orpuff.exe')
$mem=[IO.MemoryStream]::new()
$stream.CopyTo($mem)
$bytes=$mem.ToArray()
$app=[Reflection.Assembly]::Load($bytes)
if($app.GetManifestResourceNames() -notcontains 'Orpuff.Merchant'){throw 'Checkout missing'}
$pub=[IO.StreamReader]::new($app.GetManifestResourceStream('Orpuff.Merchant')).ReadToEnd()
if($pub.Trim() -cne (Get-Content $MerchantFile -Raw).Trim()){throw 'Wrong public key'}
$zip=[IO.Compression.ZipFile]::OpenRead((Get-ChildItem "$dist\*.zip").FullName)
try{
 $other=[IO.MemoryStream]::new()
 ($zip.Entries | Where-Object Name -eq 'Orpuff.exe').Open().CopyTo($other)
 if(![Linq.Enumerable]::SequenceEqual[byte]($bytes,$other.ToArray())){throw 'Payload mismatch'}
}finally{$zip.Dispose()}
foreach($binary in @($bytes,([IO.File]::ReadAllBytes("$dist\Setup.exe")))){
 foreach($encoding in @([Text.Encoding]::ASCII,[Text.Encoding]::Unicode)){
  if($encoding.GetString($binary) -match 'rzp_(test|live)_|PRIVATE KEY|TEST_WEBHOOK_SECRET|RAZORPAY_KEY_SECRET|ORPUFF-TEST-|[a-z]:\\Users\\'){throw 'Forbidden marker'}
 }
}
$p=$app.GetType('RadialWheel.Pro')
$f=[Reflection.BindingFlags]'Static,NonPublic'
$p.GetMethod('Load',$f).Invoke($null,$null)
if($p.GetProperty('Checkout',$f).GetValue($null,$null) -cne "https://orpuff-payments.orpuff-support.workers.dev/" -or !$p.GetProperty('CanImport',$f).GetValue($null,$null)){throw 'Incorrect activation mode'}
if($p.GetMethod('Valid',$f).Invoke($null,@('invalid'))){throw 'Invalid license accepted'}
'PASS installer matches portable app, public verification key, checkout URL, sensitive marker scan'
