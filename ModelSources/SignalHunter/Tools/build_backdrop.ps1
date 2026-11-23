param([string]$Packs, [string]$Resources)
# Portrait backdrop from CraftPix "Simple Nature Pixel Background" (OGA-BY 3.0): the four 576x324 layers,
# left 384 columns, stacked at the bottom of a 384x640 canvas with the sky colour and a second cloud band above.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"
$dir = Get-ChildItem -LiteralPath (Join-Path $Packs "craftpix_nature") -Recurse -Directory -Filter "Background" | Select-Object -First 1
$layers = 1..4 | ForEach-Object { New-Object System.Drawing.Bitmap (Join-Path $dir.FullName "$_.png") }
$width = 384; $height = 640; $sceneTop = $height - 324
$canvas = New-Object System.Drawing.Bitmap $width, $height, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($canvas)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$sky = $layers[0].GetPixel(0, 0)
$g.Clear($sky)
$unit = [System.Drawing.GraphicsUnit]::Pixel
# Second cloud band higher up: the sky layer's top rows share the fill colour, taken from its right half for different clouds.
$band = 0; while ($band -lt 324 -and $layers[0].GetPixel(0, $band).ToArgb() -eq $sky.ToArgb()) { $band++ }
"sky colour: $($sky.R),$($sky.G),$($sky.B); uniform rows at the top: $band"
$bandHeight = [math]::Min($band, 140)
if ($bandHeight -gt 60) { $g.DrawImage($layers[0], (New-Object System.Drawing.Rectangle 0, 120, $width, $bandHeight), (New-Object System.Drawing.Rectangle 192, 0, $width, $bandHeight), $unit) }
foreach ($layer in $layers) { $g.DrawImage($layer, (New-Object System.Drawing.Rectangle 0, $sceneTop, $width, 324), (New-Object System.Drawing.Rectangle 0, 0, $width, 324), $unit) }
$g.Dispose()
$out = Join-Path $Resources "SignalUI\backdrop.png"
$canvas.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
"saved $out ${width}x${height}"
$canvas.Dispose(); $layers | ForEach-Object { $_.Dispose() }
