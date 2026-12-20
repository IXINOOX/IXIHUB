# Compile IXIHUB.exe avec le compilateur fourni par Windows (.NET Framework 4).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = "$fw\WPF\PresentationFramework.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\WindowsBase.dll", "$fw\WPF\UIAutomationTypes.dll", "$fw\System.Xaml.dll", "$fw\System.Management.dll", "$fw\Microsoft.CSharp.dll", "$fw\System.Windows.Forms.dll", "$fw\System.Drawing.dll", "$fw\System.Web.Extensions.dll", "lib\Microsoft.Web.WebView2.Core.dll", "lib\Microsoft.Web.WebView2.WinForms.dll" | ForEach-Object { "/r:$_" }
# Overlay : les 3 fichiers du kit WebView2 de Microsoft (paquet NuGet Microsoft.Web.WebView2) sont rangés dans l'exe.
$wv2 = 'Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll', 'WebView2Loader.dll'
foreach ($f in $wv2) { if (-not (Test-Path "lib\$f")) { throw "lib\$f manque : lance d'abord recuperer-webview2.ps1." } }
$res = $wv2 | ForEach-Object { "/resource:lib\$_,$_" }
& "$fw\csc.exe" /nologo /codepage:65001 /optimize /target:winexe /win32manifest:src\IXIHUB.manifest /win32icon:src\IXIHUB.ico /resource:src\Theme.xaml,Theme.xaml /resource:src\IXIHUB.ico,IXIHUB.ico $res /out:IXIHUB.exe $refs src\Coeur.cs src\Memoire.cs src\Outils.cs src\Interface.cs src\Pages.cs src\Latence.cs src\Briques.cs src\PagesJeux.cs src\PagesWindows.cs src\PagesInternet.cs src\PagesNettoyage.cs src\Animations.cs src\Sons.cs src\Discord.cs src\Jeu.cs src\Surveillance.cs src\Ecran.cs src\Fichiers.cs src\Auto.cs src\Bilan.cs src\Reglages.cs src\Maj.cs src\Barre.cs src\OverlayPage.cs src\PageOverlay.cs src\Overlay.cs
if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué.' }
'IXIHUB.exe est prêt.'
