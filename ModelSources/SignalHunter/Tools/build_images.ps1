param([string]$Packs, [string]$Resources)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"
$iconsOut = Join-Path $Resources "SignalIcons"
$uiOut = Join-Path $Resources "SignalUI"

# ---- Icons: 32x32 cells cut from Shikashi's transparent sheet (column, row) ----
$sheetPath = Get-ChildItem -LiteralPath (Join-Path $Packs "itch_shikashi-fantasy-icons-v2") -Recurse -Filter "#1 - Transparent Icons.png" | Select-Object -First 1
$sheet = New-Object System.Drawing.Bitmap $sheetPath.FullName
$icons = [ordered]@{
  fur = @(8,17); claw = @(9,17); leather_vest = @(6,7); slot_body = @(4,7)
  freeze = @(15,10); reveal = @(8,10); gold = @(7,12); lock = @(9,11)
  # Materials: one from each hunt monster, one from each boss.
  mushroom_cap = @(12,14); frost_crystal = @(4,17); spark_feather = @(10,17); ember_bud = @(1,12); fossil = @(13,16)
  old_skull = @(0,0); ancient_branch = @(0,17); oni_horn = @(8,11); golem_ore = @(2,17)
  # Crafted items: the stronger consumables and the body armour. ember_tunic is made below (the leaf tunic in red).
  freeze_long = @(13,21); reveal_long = @(9,10)
  leaf_tunic = @(9,7); frost_coat = @(8,7); spark_cape = @(14,7); skull_armor = @(7,7); golem_armor = @(5,7)
  # Elements: the ribboned scrolls, one colour each (the pictures of fire, ice and so on belong to the spells).
  element_wind = @(1,21); element_fire = @(2,21); element_lightning = @(3,21); element_ice = @(4,21)
  element_none = @(5,21); element_earth = @(6,21)
  # Weapons: a staff and wands that sharpen spells, the goblin's club, and the empty weapon slot.
  wood_staff = @(7,6); frost_wand = @(8,6); ember_wand = @(9,6); leaf_wand = @(10,6); spark_wand = @(11,6); oni_club = @(13,5)
  slot_weapon = @(0,5)
  menu_inventory = @(0,10); menu_codex = @(4,13); menu_crafting = @(4,4); menu_hunting = @(9,5); menu_home = @(3,4)
  action_explore = @(12,13); action_boss = @(1,5); action_craft = @(4,10); menu_quest = @(11,13)
  # Action charges: one orb each. charge_empty (a spent one) is made below from the AP orb without its colour.
  charge_ap = @(3,18); charge_bp = @(0,18)
  # Reward list: experience and a level up.
  reward_exp = @(5,0); reward_level = @(0,2); reward_health = @(6,0)
  # One per attack spell (spell_<id>): wind, lightning, earth, fire, ice, then the blows without an element.
  "spell_ATK-001" = @(12,3); "spell_ATK-002" = @(6,2); "spell_ATK-003" = @(0,3); "spell_ATK-011" = @(15,3)
  "spell_ATK-004" = @(8,0); "spell_ATK-012" = @(2,3)
  "spell_ATK-005" = @(6,10); "spell_ATK-006" = @(13,3); "spell_ATK-008" = @(1,17)
  "spell_ATK-007" = @(9,3); "spell_ATK-009" = @(14,12); "spell_ATK-010" = @(11,21)
  "spell_ATK-013" = @(15,5); "spell_ATK-014" = @(4,5); "spell_ATK-015" = @(0,8); "spell_ATK-016" = @(11,5); "spell_ATK-017" = @(0,21)
  "spell_ATK-018" = @(11,3); "spell_ATK-019" = @(5,5); "spell_ATK-020" = @(0,6); "spell_ATK-021" = @(7,5)
}
# No two pictures may be the same cell: every icon stands for one thing only.
$seen = @{}
foreach ($k in $icons.Keys) {
  $cell = "$($icons[$k][0]),$($icons[$k][1])"
  if ($seen.ContainsKey($cell)) { throw "$k and $($seen[$cell]) share icon cell $cell" }
  $seen[$cell] = $k
}
foreach ($k in $icons.Keys) {
  $c = $icons[$k]
  $cell = $sheet.Clone((New-Object System.Drawing.Rectangle ($c[0] * 32), ($c[1] * 32), 32, 32), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $cell.Save((Join-Path $iconsOut "$k.png"), [System.Drawing.Imaging.ImageFormat]::Png); $cell.Dispose()
}
$spent = $sheet.Clone((New-Object System.Drawing.Rectangle (3 * 32), (18 * 32), 32, 32), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
for ($y = 0; $y -lt 32; $y++) { for ($x = 0; $x -lt 32; $x++) {
  $p = $spent.GetPixel($x, $y); if ($p.A -eq 0) { continue }
  $l = [int](.3 * $p.R + .59 * $p.G + .11 * $p.B); $l = [int][math]::Min(255, 96 + $l * .5)
  $spent.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($p.A, $l, [int]($l * .97), [int]($l * .92)))
} }
$spent.Save((Join-Path $iconsOut "charge_empty.png"), [System.Drawing.Imaging.ImageFormat]::Png); $spent.Dispose()
# The fire armour: the sheet has no red garment, so the green tunic's red and green are swapped.
$ember = $sheet.Clone((New-Object System.Drawing.Rectangle (9 * 32), (7 * 32), 32, 32), [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
for ($y = 0; $y -lt 32; $y++) { for ($x = 0; $x -lt 32; $x++) {
  $p = $ember.GetPixel($x, $y); if ($p.A -eq 0) { continue }
  $ember.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($p.A, $p.G, $p.R, $p.B))
} }
$ember.Save((Join-Path $iconsOut "ember_tunic.png"), [System.Drawing.Imaging.ImageFormat]::Png); $ember.Dispose()
$sheet.Dispose()
"icons: $($icons.Count + 2)"

# ---- UI: Crusenho Flat sprites, palette-swapped to wood/parchment and doubled ----
$sprites = Get-ChildItem -LiteralPath (Join-Path $Packs "crusenho") -Recurse -Directory -Filter "Sprites" | Select-Object -First 1
function Convert-Sprite([string]$source, [string]$name, [hashtable]$palette, [int]$cropTop = 0, [int]$scale = 2) {
  $src = New-Object System.Drawing.Bitmap (Join-Path $sprites.FullName $source)
  $h = $src.Height - $cropTop
  $dst = New-Object System.Drawing.Bitmap ($src.Width * $scale), ($h * $scale), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  for ($y = 0; $y -lt $h; $y++) { for ($x = 0; $x -lt $src.Width; $x++) {
    $p = $src.GetPixel($x, $y + $cropTop)
    if ($p.A -eq 0) { $color = [System.Drawing.Color]::FromArgb(0, 0, 0, 0) }
    else {
      $key = "{0:X2}{1:X2}{2:X2}" -f $p.R, $p.G, $p.B
      if (-not $palette.ContainsKey($key)) { throw "$source has unmapped colour $key" }
      $v = $palette[$key]; $color = [System.Drawing.Color]::FromArgb(255, $v[0], $v[1], $v[2])
    }
    for ($dy = 0; $dy -lt $scale; $dy++) { for ($dx = 0; $dx -lt $scale; $dx++) { $dst.SetPixel($x * $scale + $dx, $y * $scale + $dy, $color) } }
  } }
  $dst.Save((Join-Path $uiOut "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
  "ui: $name $($dst.Width)x$($dst.Height)"
  $src.Dispose(); $dst.Dispose()
}
# Frame01a: 000000 outline, DFE5E9 highlight, ADB7C4 face, 808BA1 shadow
Convert-Sprite "UI_Flat_Frame01a.png" "panel" @{ "000000" = @(92,64,40); "DFE5E9" = @(255,252,240); "ADB7C4" = @(255,243,218); "808BA1" = @(232,204,160) }
Convert-Sprite "UI_Flat_Frame01a.png" "panel_dark" @{ "000000" = @(58,38,22); "DFE5E9" = @(206,154,98); "ADB7C4" = @(172,120,70); "808BA1" = @(128,86,48) }
# Button02a_1: 000000 outline, FFFDF5 face, FFC579 lip. Kept near-white so the tone tint colours it.
Convert-Sprite "UI_Flat_Button02a_1.png" "button" @{ "000000" = @(64,44,30); "FFFDF5" = @(255,253,245); "FFC579" = @(226,208,180) } 4
# Button01a_1: square card with a lip
Convert-Sprite "UI_Flat_Button01a_1.png" "card" @{ "000000" = @(150,108,66); "FFFDF5" = @(255,248,232); "FFFFFF" = @(255,248,232); "FFC579" = @(232,204,160) } 4
# FrameSlot01a: recessed empty slot (dark rim on top, light on the bottom)
Convert-Sprite "UI_Flat_FrameSlot01a.png" "slot" @{ "000000" = @(160,120,78); "DFE5E9" = @(206,180,138); "ADB7C4" = @(232,212,172); "808BA1" = @(244,228,196) }
# Banner01a: 000000 outline, FFC579 fold/shadow, FFFDF5 face -> red ribbon
Convert-Sprite "UI_Flat_Banner01a.png" "banner" @{ "000000" = @(96,34,34); "FFC579" = @(178,66,60); "FFFDF5" = @(226,100,86) }
# FrameMarker01a: a tab open at the bottom (000000 outline, DFE5E9 highlight, ADB7C4 face).
# The selected tab takes the panel's colours so it reads as one piece with the sheet under it.
Convert-Sprite "UI_Flat_FrameMarker01a.png" "tab_on" @{ "000000" = @(92,64,40); "DFE5E9" = @(255,252,240); "ADB7C4" = @(255,243,218) }
Convert-Sprite "UI_Flat_FrameMarker01a.png" "tab_off" @{ "000000" = @(92,64,40); "DFE5E9" = @(236,214,176); "ADB7C4" = @(218,192,150) }
