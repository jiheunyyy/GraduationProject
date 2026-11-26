# Makes Signal Hunter's app icon from its own menu backdrop (CraftPix "Simple Nature Pixel Background", OGA-BY 3.0,
# recomposed for a portrait screen by build_images.ps1): the mountain, the clouds over it and the meadow under it.
# Nearest-neighbour scaling keeps the pixels hard. A launcher shows only the middle two thirds of an adaptive icon and
# resizes it anyway, so the squares are cut wide enough for the peak, a cloud and the meadow to stay in view.
#   app_icon.png             512 x 512, the plain icon
#   app_icon_background.png  432 x 432, the adaptive icon's picture (a launcher shows its middle two thirds)
#   app_icon_foreground.png  432 x 432, empty: the picture is the icon, nothing stands in front of it
# Usage: build_app_icon.ps1 -Backdrop <Presentation/SignalUI/backdrop.png> -Out <Assets/_Project/Games/SignalHunter/Icon>
param([Parameter(Mandatory)][string]$Backdrop, [Parameter(Mandatory)][string]$Out)
Add-Type -AssemblyName System.Drawing
$source = [System.Drawing.Image]::FromFile((Resolve-Path -LiteralPath $Backdrop))
if ($source.Width -ne 384 -or $source.Height -ne 640) { throw "The backdrop is expected to be 384 x 640, not $($source.Width) x $($source.Height)." }
New-Item -ItemType Directory -Force -Path $Out | Out-Null

function Save-Crop([string]$Name, [int]$X, [int]$Y, [int]$Side, [int]$Size) {
  $bitmap = New-Object System.Drawing.Bitmap $Size, $Size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
  $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
  $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
  $from = New-Object System.Drawing.Rectangle $X, $Y, $Side, $Side
  $to = New-Object System.Drawing.Rectangle 0, 0, $Size, $Size
  $graphics.DrawImage($source, $to, $from, [System.Drawing.GraphicsUnit]::Pixel)
  $graphics.Dispose()
  $bitmap.Save((Join-Path $Out $Name), [System.Drawing.Imaging.ImageFormat]::Png); $bitmap.Dispose()
  "$Name $Size x $Size from ($X, $Y) $Side x $Side"
}
# The peak stands at about (190, 410) and the meadow begins at about y = 545.
Save-Crop "app_icon.png" 32 318 320 512
Save-Crop "app_icon_background.png" 40 328 300 432
$empty = New-Object System.Drawing.Bitmap 432, 432, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$empty.Save((Join-Path $Out "app_icon_foreground.png"), [System.Drawing.Imaging.ImageFormat]::Png); $empty.Dispose()
"app_icon_foreground.png 432 x 432 empty"
$source.Dispose()
