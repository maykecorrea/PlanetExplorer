param(
    [string]$SourceDir = "D:\Planet Discover\BlenderSource\Bestiary",
    [string]$UnityBestiaryDir = "D:\Planet Discover\Game\Assets\Resources\Textures\UI\Bestiary"
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing

New-Item -ItemType Directory -Force -Path $UnityBestiaryDir | Out-Null
if (-not (Test-Path $SourceDir)) {
    Write-Host "Pasta fonte '$SourceDir' ainda não existe. Coloque os 44 retratos 2D dos monstros lá e execute este script novamente!" -ForegroundColor Yellow
    exit 0
}

$jpgEncoder = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq "image/jpeg" }
$encParams = New-Object System.Drawing.Imaging.EncoderParameters(1)
$encParams.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter([System.Drawing.Imaging.Encoder]::Quality, [long]88)

$files = Get-ChildItem $SourceDir -File | Where-Object { $_.Extension.ToLowerInvariant() -in @(".jpg", ".jpeg", ".png") }
$processed = 0

foreach ($f in $files) {
    $stem = $f.BaseName
    if ($stem -match "_silhouette$") { continue }

    $srcImg = [System.Drawing.Image]::FromFile($f.FullName)
    $bmp = New-Object System.Drawing.Bitmap(256, 256, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.DrawImage($srcImg, 0, 0, 256, 256)
    $g.Dispose()
    $srcImg.Dispose()

    # Ícones de UI preservam PNG; retratos de monstros viram JPG 256x256 + Silhueta 1-para-1 PNG!
    if ($stem -eq "icon_bestiary_book" -or $stem -eq "bestiary_unknown_silhouette") {
        $bmp.Save((Join-Path $UnityBestiaryDir "$stem.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $bmp.Dispose()
        $processed++
        continue
    }

    # 1. Salva a imagem colorida real (256x256 HQ JPEG ~15KB)
    $bmp.Save((Join-Path $UnityBestiaryDir "$stem.jpg"), $jpgEncoder, $encParams)

    # 2. Gera a SILHUETA 1-PARA-1 EXATA tirando 100% das cores do próprio monstro!
    #    Pixels do fundo preto puro ficam fundo escuro translúcido; pixels do monstro viram silhueta obsidiana pura!
    $sil = New-Object System.Drawing.Bitmap(256, 256, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    for ($y = 0; $y -lt 256; $y++) {
        for ($x = 0; $x -lt 256; $x++) {
            $c = $bmp.GetPixel($x, $y)
            $lum = (0.299 * $c.R + 0.587 * $c.G + 0.114 * $c.B)
            if ($c.A -lt 32 -or $lum -lt 16) {
                $sil.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, 6, 10, 18))
            } else {
                # Corpo do monstro em silhueta escura sólida com leve contorno de profundidade (0 cor!)
                $sil.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(255, 16, 22, 34))
            }
        }
    }
    $sil.Save((Join-Path $UnityBestiaryDir "${stem}_silhouette.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $sil.Dispose()
    $bmp.Dispose()
    $processed++
}

Write-Host "BESTIARY_SILHOUETTES_OK processed=$processed -> $UnityBestiaryDir" -ForegroundColor Green
