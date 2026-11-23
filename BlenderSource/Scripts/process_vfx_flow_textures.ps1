# ==============================================================================
# Planet Discover — Processador AAA das 14 Texturas VFX do Google Flow (512x512)
# Converte as 14 artes escolhidas em D:\Planet Discover\BlenderSource\efeitos\download
# para PNG RGBA32 limpos em Game\Assets\Resources\Textures\VFX\
# - Black-level crush (luma < 14 -> 0) eliminando ruido JPEG do fundo #000000
# - RGB branco puro (255,255,255) + Alpha = luminancia real (HDR tinting perfeito!)
# - Radial edge fade nos decals/bursts para zero corte de borda na arena 3D
# ==============================================================================
Add-Type -AssemblyName System.Drawing

$srcDir = "D:\Planet Discover\BlenderSource\efeitos\download"
$dstDir = "D:\Planet Discover\Game\Assets\Resources\Textures\VFX"
New-Item -ItemType Directory -Force -Path $dstDir | Out-Null

# Mapa oficial das 14 vencedoras (8 principais + 6 variantes secundarias bonus!)
$map = @(
    @{ Out="vfx_01_slash_brush.png";      Hash="682f4c11"; RadialFade=$false; Gamma=0.90 },
    @{ Out="vfx_01b_pierce_streak.png";   Hash="6a8aaf7d"; RadialFade=$false; Gamma=0.88 },
    @{ Out="vfx_02_voronoi_energy.png";   Hash="e5f73e0b"; RadialFade=$false; Gamma=0.95 },
    @{ Out="vfx_02b_caustics_fine.png";   Hash="b54541a4"; RadialFade=$false; Gamma=0.95 },
    @{ Out="vfx_03_smoke_dissolve.png";   Hash="070a9a64"; RadialFade=$false; Gamma=1.00 },
    @{ Out="vfx_03b_fluid_wisps.png";     Hash="78fb21d7"; RadialFade=$false; Gamma=0.95 },
    @{ Out="vfx_04_lightning_arc.png";    Hash="54b17e01"; RadialFade=$false; Gamma=0.85 },
    @{ Out="vfx_04b_lightning_heavy.png"; Hash="c62bf0e1"; RadialFade=$false; Gamma=0.85 },
    @{ Out="vfx_05_anu_circle.png";       Hash="ae0282bd"; RadialFade=$true;  Gamma=0.82 },
    @{ Out="vfx_06_quantum_clock.png";    Hash="599f017b"; RadialFade=$true;  Gamma=0.82 },
    @{ Out="vfx_07_impact_star.png";      Hash="5f3b0507"; RadialFade=$true;  Gamma=0.88 },
    @{ Out="vfx_07b_shockwave_ring.png";  Hash="32532e0b"; RadialFade=$true;  Gamma=0.88 },
    @{ Out="vfx_08_ground_crack.png";     Hash="11f9e67d"; RadialFade=$true;  Gamma=0.85 },
    @{ Out="vfx_08b_shatter_ring.png";    Hash="060e8bda"; RadialFade=$true;  Gamma=0.85 }
)

$allJpgs = Get-ChildItem -Path $srcDir -Filter "*.jpg"
$size = 512

foreach ($entry in $map) {
    $match = $allJpgs | Where-Object { $_.Name -match $entry.Hash } | Select-Object -First 1
    if (-not $match) {
        throw "Nao encontrado arquivo com hash '$($entry.Hash)' em $srcDir"
    }

    $srcImg = [System.Drawing.Image]::FromFile($match.FullName)
    $resized = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($resized)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.DrawImage($srcImg, 0, 0, $size, $size)
    $g.Dispose()
    $srcImg.Dispose()

    # Processamento rapido via LockBits (100x mais rapido que GetPixel/SetPixel!)
    $rect = New-Object System.Drawing.Rectangle(0, 0, $size, $size)
    $bmpData = $resized.LockBits($rect, [System.Drawing.Imaging.ImageLockMode]::ReadWrite, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $byteCount = $bmpData.Stride * $size
    $pixels = New-Object byte[] $byteCount
    [System.Runtime.InteropServices.Marshal]::Copy($bmpData.Scan0, $pixels, 0, $byteCount)

    $half = ($size - 1) * 0.5
    $gamma = [double]$entry.Gamma
    $useRadial = [bool]$entry.RadialFade

    for ($y = 0; $y -lt $size; $y++) {
        $ny = ($y - $half) / $half
        $rowOff = $y * $bmpData.Stride
        for ($x = 0; $x -lt $size; $x++) {
            $idx = $rowOff + ($x * 4)
            $b = $pixels[$idx]
            $gr = $pixels[$idx + 1]
            $r = $pixels[$idx + 2]
            $luma = (0.299 * $r) + (0.587 * $gr) + (0.114 * $b)

            # Black-level crush para eliminar cinza residual de compressao JPG
            if ($luma -le 14.0) {
                $norm = 0.0
            } else {
                $norm = ($luma - 14.0) / 241.0
                if ($norm -gt 1.0) { $norm = 1.0 }
                $norm = [Math]::Pow($norm, $gamma)
            }

            if ($useRadial -and $norm -gt 0.0) {
                $nx = ($x - $half) / $half
                $rad = [Math]::Sqrt($nx * $nx + $ny * $ny)
                if ($rad -gt 0.90) {
                    $fade = 1.0 - (($rad - 0.90) / 0.10)
                    if ($fade -lt 0.0) { $fade = 0.0 }
                    $norm *= $fade
                }
            }

            $val = [byte][Math]::Min(255, [Math]::Max(0, [Math]::Round($norm * 255.0)))
            # Armazena luminancia em R,G,B e tambem em A -> funciona tanto em shaders que leem .r quanto .a!
            $pixels[$idx]     = $val
            $pixels[$idx + 1] = $val
            $pixels[$idx + 2] = $val
            $pixels[$idx + 3] = $val
        }
    }

    [System.Runtime.InteropServices.Marshal]::Copy($pixels, 0, $bmpData.Scan0, $byteCount)
    $resized.UnlockBits($bmpData)

    $outPath = Join-Path $dstDir $entry.Out
    $resized.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $resized.Dispose()
    $kb = [Math]::Round((Get-Item $outPath).Length / 1024.0, 1)
    Write-Output "OK: $($entry.Out) <- $($match.Name) (${size}x${size}, ${kb} KB)"
}
Write-Output "TOTAL_PROCESSED=$($map.Count)"
