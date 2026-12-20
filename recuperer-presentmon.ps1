# Télécharge PresentMon, l'outil libre d'Intel (licence MIT), depuis sa page GitHub officielle et le range dans lib\.
# Le fichier doit avoir l'empreinte attendue et une signature Intel valide, sinon il n'est pas gardé.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = '2.6.1'
$sha = '809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$tmp = Join-Path $env:TEMP ('ixihub-presentmon-' + [guid]::NewGuid() + '.exe')
try {
    Invoke-WebRequest "https://github.com/GameTechDev/PresentMon/releases/download/v$version/PresentMon-$version-x64.exe" -OutFile $tmp -UseBasicParsing
    if ((Get-FileHash $tmp -Algorithm SHA256).Hash -ne $sha) { throw "L'empreinte de PresentMon ne correspond pas." }
    $s = Get-AuthenticodeSignature $tmp
    if ($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notmatch 'O=Intel Corporation') { throw "PresentMon n'est pas signé par Intel." }
    New-Item -ItemType Directory -Force lib | Out-Null
    Copy-Item $tmp lib\PresentMon.exe -Force
    "PresentMon $version prêt dans lib\."
}
finally { if (Test-Path $tmp) { Remove-Item $tmp -Force } }
