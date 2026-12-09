param([string]$Packs, [string]$Resources)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"
$iconsOut = Join-Path $Resources "SignalIcons"

# ---- Icons: 7Soul1's 496 RPG icons (CC0), one 34x34 file each ----
# game id = the pack's file, then a colour or nothing, then how the colour goes on: multiplied into the picture's
# own colours (the default), or "tone" = the picture redone in that one colour by its light and dark.
# Only the thirteen icons that Shikashi's sheet has as one picture in several colours: the elements, the tunics
# and the wands. Every other icon is cut from that sheet in build_images.ps1 or drawn in build_pixel_art.py.
$source = Join-Path $Packs "oga_7soul1-496-rpg-icons"
$icons = [ordered]@{
  # Elements: one sign each.
  element_fire = @("S_Fire03", ""); element_ice = @("S_Ice02", ""); element_lightning = @("S_Thunder01", "")
  element_wind = @("S_Wind03", ""); element_earth = @("S_Earth01", ""); element_none = @("S_Light01", "")
  # Tunics: the leaf tunic is the pack's shirt in green, the frost coat its plate in pale blue, the ember tunic
  # its red plate as it is.
  leaf_tunic = @("A_Clothing01", "7FD060"); ember_tunic = @("A_Armor05", ""); frost_coat = @("A_Armor04", "A8DCFF")
  # Wands. The fire wand is the pack's burning torch.
  leaf_wand = @("W_Staff04", ""); ember_wand = @("I_Torch02", ""); frost_wand = @("W_Staff06", "")
  spark_wand = @("W_Staff03", "")
}
# No two icons may be the same picture in the same colour: every icon stands for one thing only.
$seen = @{}
foreach ($k in $icons.Keys) {
  $what = "$($icons[$k][0])*$($icons[$k][1])"
  if ($seen.ContainsKey($what)) { throw "$k and $($seen[$what]) are both $what" }
  $seen[$what] = $k
}
foreach ($k in $icons.Keys) {
  $name = $icons[$k][0]; $tint = $icons[$k][1]; $tone = $icons[$k].Count -gt 2
  $src = New-Object System.Drawing.Bitmap (Join-Path $source "$name.png")
  $art = $src.Clone((New-Object System.Drawing.Rectangle 0, 0, $src.Width, $src.Height), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $src.Dispose()
  if ($tint) {
    $r = [Convert]::ToInt32($tint.Substring(0, 2), 16); $g = [Convert]::ToInt32($tint.Substring(2, 2), 16); $b = [Convert]::ToInt32($tint.Substring(4, 2), 16)
    $top = 1
    for ($y = 0; $y -lt $art.Height; $y++) { for ($x = 0; $x -lt $art.Width; $x++) {
      $p = $art.GetPixel($x, $y); if ($p.A -gt 0) { $top = [math]::Max($top, .3 * $p.R + .59 * $p.G + .11 * $p.B) }
    } }
    for ($y = 0; $y -lt $art.Height; $y++) { for ($x = 0; $x -lt $art.Width; $x++) {
      $p = $art.GetPixel($x, $y); if ($p.A -eq 0) { continue }
      if ($tone) {
        # Light and dark of the picture, its brightest pixel taken as the full colour.
        $l = [math]::Pow((.3 * $p.R + .59 * $p.G + .11 * $p.B) / $top, .8)
        $art.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($p.A, [int]($r * $l), [int]($g * $l), [int]($b * $l)))
      } else {
        $art.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($p.A, [int]($p.R * $r / 255), [int]($p.G * $g / 255), [int]($p.B * $b / 255)))
      }
    } }
  }
  # The game's icons are 32x32. Of the 32x32 windows inside the picture, keep the one that holds the most of it
  # (the middle one when it makes no difference), so at most the outermost pixels are lost.
  $best = -1; $bx = 0; $by = 0; $all = 0; $held = 0
  for ($y = 0; $y -lt $art.Height; $y++) { for ($x = 0; $x -lt $art.Width; $x++) { if ($art.GetPixel($x, $y).A -gt 0) { $all++ } } }
  for ($oy = 0; $oy -le $art.Height - 32; $oy++) { for ($ox = 0; $ox -le $art.Width - 32; $ox++) {
    $kept = 0
    for ($y = 0; $y -lt 32; $y++) { for ($x = 0; $x -lt 32; $x++) { if ($art.GetPixel($ox + $x, $oy + $y).A -gt 0) { $kept++ } } }
    $score = $kept * 10 - [math]::Abs($ox - 1) - [math]::Abs($oy - 1)
    if ($score -gt $best) { $best = $score; $bx = $ox; $by = $oy; $held = $kept }
  } }
  $cell = $art.Clone((New-Object System.Drawing.Rectangle $bx, $by, 32, 32), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $cell.Save((Join-Path $iconsOut "$k.png"), [System.Drawing.Imaging.ImageFormat]::Png); $cell.Dispose(); $art.Dispose()
  "icon: $k <- $name $tint (window $bx,$by, $($all - $held) of $all pixels cut)"
}
"icons: $($icons.Count)"
