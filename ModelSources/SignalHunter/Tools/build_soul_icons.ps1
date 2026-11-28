param([string]$Packs, [string]$Resources)
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"
$iconsOut = Join-Path $Resources "SignalIcons"

# ---- Icons: 7Soul1's 496 RPG icons (CC0), one 34x34 file each ----
# game id = the pack's file, then a colour or nothing, then how the colour goes on: multiplied into the picture's
# own colours (the default), or "tone" = the picture redone in that one colour by its light and dark.
# Not here: the lock, the lure bell and the three hand signs, which the pack has no picture for. Those are drawn
# in build_pixel_art.py.
$source = Join-Path $Packs "oga_7soul1-496-rpg-icons"
$icons = [ordered]@{
  # Menu and buttons. Home is a camp fire, the inventory a chest.
  menu_home = @("S_Fire02", ""); menu_inventory = @("I_Chest01", ""); menu_codex = @("I_Book", "")
  menu_crafting = @("W_Gold_Mace", ""); menu_hunting = @("S_Magic08", ""); menu_quest = @("I_Scroll", "")
  action_explore = @("I_Map", ""); action_boss = @("W_Gold_Sword", ""); action_craft = @("W_Mace003", "")
  # Rewards, the level-up crest, gold.
  reward_exp = @("S_Light02", ""); reward_level = @("S_Magic04", ""); reward_health = @("S_Holy01", "")
  level_trophy = @("S_Holy08", ""); gold = @("I_GoldCoin", "")
  # Action charges: the pack's one round orb, redone in gold, in red and (spent) in grey.
  charge_ap = @("S_Water07", "FFC83C", "tone"); charge_bp = @("S_Water07", "F05050", "tone")
  charge_empty = @("S_Water07", "B4B4B4", "tone")
  # Elements: one sign each.
  element_fire = @("S_Fire03", ""); element_ice = @("S_Ice02", ""); element_lightning = @("S_Thunder01", "")
  element_wind = @("S_Wind03", ""); element_earth = @("S_Earth01", ""); element_none = @("S_Light01", "")
  # Materials: from the hunt monsters and the bosses. The lightning feather is the pale feather in yellow, the
  # fossil the snail shell in stone colour; the ember bud is the pack's red berry on its stem; the goblin's horn is
  # the fang (the claw) in gold.
  fur = @("I_WolfFur", ""); claw = @("I_Fang", ""); mushroom_cap = @("I_C_Mushroom", "")
  frost_crystal = @("S_Ice01", ""); spark_feather = @("I_Feather01", "FFE070"); ember_bud = @("I_C_Cherry", "")
  fossil = @("I_SnailShell", "D8C8A8"); old_skull = @("I_Bone", ""); ancient_branch = @("W_Mace001", "")
  oni_horn = @("I_Fang", "FFC850"); golem_ore = @("I_Rock03", "")
  # Items used in the hunt.
  freeze = @("I_Clock", ""); reveal = @("I_Telescope", "")
  # Body armour. The pack has no cape and no mushroom tunic: the lightning cape is its gold plate, the mushroom
  # tunic its shirt in green. The frost coat and the golem armour are one plate in two colours.
  leather_vest = @("A_Armour01", ""); leaf_tunic = @("A_Clothing01", "7FD060"); ember_tunic = @("A_Armor05", "")
  frost_coat = @("A_Armor04", "A8DCFF"); spark_cape = @("A_Armour03", ""); skull_armor = @("E_Bones02", "")
  golem_armor = @("A_Armor04", "9AA6D8")
  # Weapons. The fire staff is the pack's burning torch.
  wood_staff = @("W_Staff02", ""); leaf_wand = @("W_Staff04", ""); ember_wand = @("I_Torch02", "")
  frost_wand = @("W_Staff06", ""); spark_wand = @("W_Staff03", ""); oni_club = @("W_Mace16", "")
  # Empty equipment slots: a plate and a sword, dimmed.
  slot_body = @("A_Armour02", "A8A8B8"); slot_weapon = @("W_Sword012", "A8A8B8")
  # Attack spells (spell_<id>): wind, lightning, earth, fire, ice, then the blows without an element.
  "spell_ATK-001" = @("S_Wind05", ""); "spell_ATK-002" = @("S_Wind01", ""); "spell_ATK-003" = @("S_Sword03", "")
  "spell_ATK-011" = @("S_Magic02", "")
  "spell_ATK-004" = @("S_Thunder05", ""); "spell_ATK-012" = @("S_Thunder06", "")
  "spell_ATK-005" = @("S_Earth04", ""); "spell_ATK-006" = @("S_Earth03", ""); "spell_ATK-008" = @("S_Earth07", "")
  "spell_ATK-007" = @("S_Fire05", ""); "spell_ATK-009" = @("S_Ice09", ""); "spell_ATK-010" = @("S_Ice05", "")
  "spell_ATK-013" = @("S_Physic02", ""); "spell_ATK-014" = @("S_Dagger02", ""); "spell_ATK-015" = @("S_Physic01", "")
  "spell_ATK-016" = @("S_Magic10", ""); "spell_ATK-017" = @("S_Wind02", ""); "spell_ATK-018" = @("W_Fist003", "")
  "spell_ATK-019" = @("S_Dagger03", ""); "spell_ATK-020" = @("E_Wood02", ""); "spell_ATK-021" = @("S_Shadow03", "")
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
