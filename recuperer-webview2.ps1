# Télécharge le kit WebView2 officiel de Microsoft (nuget.org) et range dans lib\ les 3 fichiers dont IXIHUB a besoin.
# Chaque fichier doit porter une signature Microsoft valide, sinon rien n'est gardé.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = '1.0.4402.50'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$tmp = Join-Path $env:TEMP ('ixihub-webview2-' + [guid]::NewGuid())
New-Item -ItemType Directory $tmp | Out-Null
try {
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile "$tmp\kit.zip" -UseBasicParsing
    Expand-Archive "$tmp\kit.zip" "$tmp\kit"
    $files = "$tmp\kit\lib\net462\Microsoft.Web.WebView2.Core.dll", "$tmp\kit\lib\net462\Microsoft.Web.WebView2.WinForms.dll", "$tmp\kit\runtimes\win-x64\native\WebView2Loader.dll"
    foreach ($f in $files) {
        $s = Get-AuthenticodeSignature $f
        if ($s.Status -ne 'Valid' -or $s.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation') { throw "$f n'est pas signé par Microsoft." }
    }
    New-Item -ItemType Directory -Force lib | Out-Null
    Copy-Item $files lib -Force
    'Kit WebView2 ' + $version + ' prêt dans lib\.'
}
finally { Remove-Item $tmp -Recurse -Force }
