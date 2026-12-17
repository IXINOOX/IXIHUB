# Dessine le logo d'IXIHUB (fiole en pixels, 16 x 16) et écrit src\IXIHUB.ico en plusieurs tailles.
param([string]$Apercu)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName PresentationCore, WindowsBase

$dessin = @(
    '................',
    '......OOOO......',
    '......OCCO......',
    '......OccO......',
    '.....OOOOOO.....',
    '......OGgO......',
    '......OGBO......',
    '.....OGRRgO.....',
    '.....ORBRrO.....',
    '....OGRRRRrO....',
    '....ORWRRRrO....',
    '...OGWRRBRRrO...',
    '...ORRRRRRRrO...',
    '..ORRRRRRRRRrO..',
    '..OOOOOOOOOOOO..',
    '................'
)
# Table sensible aux majuscules : 'c' (bouchon sombre) n'est pas 'C'.
$couleurs = New-Object Collections.Hashtable
$couleurs['O'] = '2A1A24'; $couleurs['C'] = 'C08A52'; $couleurs['c'] = '86592F'; $couleurs['G'] = 'D6EEF5'; $couleurs['g'] = '93BCCB'
$couleurs['R'] = 'E3313F'; $couleurs['r'] = 'A2182B'; $couleurs['W'] = 'FFFFFF'; $couleurs['B'] = 'FFB3B8'

$px = New-Object byte[] (16 * 16 * 4)
for ($y = 0; $y -lt 16; $y++) {
    if ($dessin[$y].Length -ne 16) { throw "Ligne $y : $($dessin[$y].Length) pixels au lieu de 16" }
    for ($x = 0; $x -lt 16; $x++) {
        $k = [string]$dessin[$y][$x]
        if ($k -eq '.') { continue }
        $h = $couleurs[$k]; $i = ($y * 16 + $x) * 4
        $px[$i] = [Convert]::ToByte($h.Substring(4, 2), 16); $px[$i + 1] = [Convert]::ToByte($h.Substring(2, 2), 16)
        $px[$i + 2] = [Convert]::ToByte($h.Substring(0, 2), 16); $px[$i + 3] = 255
    }
}

# Agrandissement sans lissage : chaque pixel devient un carré.
function Get-Pixels([int]$taille) {
    $o = New-Object byte[] ($taille * $taille * 4)
    for ($y = 0; $y -lt $taille; $y++) { for ($x = 0; $x -lt $taille; $x++) {
        $s = ([int][Math]::Floor($y * 16 / $taille) * 16 + [int][Math]::Floor($x * 16 / $taille)) * 4; $d = ($y * $taille + $x) * 4
        [Array]::Copy($px, $s, $o, $d, 4)
    } }
    , $o
}

function Get-Png([int]$taille) {
    $b = [Windows.Media.Imaging.BitmapSource]::Create($taille, $taille, 96, 96, [Windows.Media.PixelFormats]::Bgra32, $null, (Get-Pixels $taille), $taille * 4)
    $e = New-Object Windows.Media.Imaging.PngBitmapEncoder; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
    $m = New-Object IO.MemoryStream; $e.Save($m); , $m.ToArray()
}

# Petites tailles en image Windows classique (lue partout), 256 en PNG.
function Get-Dib([int]$taille) {
    $p = Get-Pixels $taille; $m = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $m
    $w.Write([int]40); $w.Write([int]$taille); $w.Write([int]($taille * 2)); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
    for ($y = $taille - 1; $y -ge 0; $y--) { $w.Write($p, $y * $taille * 4, $taille * 4) }
    $ligne = [int]([Math]::Ceiling($taille / 32.0) * 4); $w.Write((New-Object byte[] ($ligne * $taille)))
    $w.Flush(); , $m.ToArray()
}

$tailles = 16, 24, 32, 48, 64, 128, 256
$images = foreach ($t in $tailles) { , $(if ($t -eq 256) { Get-Png $t } else { Get-Dib $t }) }
$m = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $m
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$tailles.Count)
$pos = 6 + 16 * $tailles.Count
for ($i = 0; $i -lt $tailles.Count; $i++) {
    $t = $tailles[$i]; $w.Write([byte]($t % 256)); $w.Write([byte]($t % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$images[$i].Length); $w.Write([int]$pos); $pos += $images[$i].Length
}
foreach ($im in $images) { $w.Write($im) }
$w.Flush(); [IO.File]::WriteAllBytes("$PSScriptRoot\src\IXIHUB.ico", $m.ToArray())
if ($Apercu) { [IO.File]::WriteAllBytes($Apercu, (Get-Png 256)) }
'src\IXIHUB.ico est prêt.'
