# Signs the list of the files of a version, so that the game can update itself. Pal4.Unity, GPL-3.0-or-later.
# powershell -File Tools\sign-update.ps1 -Tag v1.2-alpha -Key <update-key.xml> -Files <zip>,<apk> [-Out <folder>]
# Publish the file that it writes together with the others. The key stays at home: whoever has it can forge updates.
param([Parameter(Mandatory)][string]$Tag, [Parameter(Mandatory)][string]$Key, [Parameter(Mandatory)][string[]]$Files, [string]$Out)
$ErrorActionPreference = 'Stop'; $Files = @($Files | ForEach-Object { $_ -split ',' })
$text = "pal4-update 1`n$Tag`n"
foreach ($f in $Files) { $i = Get-Item -LiteralPath $f; $text += (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLower() + " $($i.Length) $($i.Name)`n" }
$rsa = New-Object Security.Cryptography.RSACng; $rsa.FromXmlString([IO.File]::ReadAllText((Resolve-Path -LiteralPath $Key).ProviderPath))
$sig = $rsa.SignData([Text.Encoding]::UTF8.GetBytes($text), [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.RSASignaturePadding]::Pkcs1)
if (-not $Out) { $Out = Split-Path (Get-Item -LiteralPath $Files[0]).FullName }
$to = Join-Path $Out "Pal4.Unity-$Tag-update.txt"; [IO.File]::WriteAllText($to, $text + 'sig ' + [Convert]::ToBase64String($sig) + "`n"); $to
