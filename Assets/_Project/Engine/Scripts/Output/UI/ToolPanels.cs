using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// What the player opens during the chase: the tool bar, the inventory, the installation menu, and the cards for
    /// placing and removing. Which of them is open is ToolController's mode; this draws it.
    /// </summary>
    public sealed class ToolPanels
    {
        // The line between the two cells of the tool bar.
        static readonly Color PlankDivider = new Color(.3f, .2f, .12f, .6f);

        // The wash under a bottom sheet: a skinned product's is warmer and darker than the plain one.
        static readonly Color SkinnedSheetScrim = new Color(.13f, .08f, .05f, .6f),
            PlainSheetScrim = new Color(0, 0, 0, .18f);

        const float SheetPad = 20,
            SheetHead = 54;

        readonly QuestPanel quests;
        Vector2 inventoryScroll;
        string chosenItem,
            itemNote;
        int inventoryFrame = -10;
        int releaseTarget = -1;
        bool releaseSensor;
        string releaseName;

        /// <summary>Opening a tool closes the quest list.</summary>
        public ToolPanels(QuestPanel quests) => this.quests = quests;

        /// <summary>
        /// Draws the open tool's panel, or the tool bar when none is open. True when a touch outside the placement
        /// card cancelled the placement: nothing more is drawn this frame.
        /// </summary>
        public bool Draw(HuntSession app, float w, float h, HuntSimulation sim, HuntRound round, float bottom)
        {
            var depth = app.Tools;
            if (depth.Mode == ToolMode.Placement)
                return DrawPlacementCard(app, w, bottom, depth);
            if (round.Phase != RoundPhase.Playing)
                return false;
            switch (depth.Mode)
            {
                case ToolMode.Inventory when CozyGui.Skin != null:
                    DrawInventoryPopup(app, w, h, sim, round);
                    break;
                case ToolMode.Inventory:
                    DrawPlainInventory(app, w, h, sim, round, bottom);
                    break;
                case ToolMode.Menu:
                    DrawInstallationMenu(app, w, h, sim, round, bottom, depth);
                    break;
                case ToolMode.Release:
                    DrawReleaseCard(app, w, h, bottom);
                    break;
                default:
                    DrawToolBar(app, w, h, round, bottom, depth);
                    break;
            }
            return false;
        }

        // The card for placing an obstacle or a sensor. True when a touch outside it cancelled the placement:
        // nothing more is drawn this frame.
        bool DrawPlacementCard(HuntSession app, float w, float bottom, ToolController depth)
        {
            var panel = new Rect(CozyGui.Margin, bottom - 256, w - CozyGui.Margin * 2, 256);
            if (!depth.RegistrationPending && HuntHud.DismissOutside(panel, Event.current))
            {
                depth.SetMode(ToolMode.Placement, false);
                return true;
            }
            CozyGui.Card(panel, radius: CozyGui.ModalRadius);
            CozyGui.Title(
                new Rect(panel.x + CozyGui.Padding, panel.y + 14, panel.width - CozyGui.Padding * 2, 32),
                app.Tools.Installation == InstallationKind.Sensor
                    ? app.Text.tools.placeSensorTitle
                    : app.Text.tools.placeObstacleTitle,
                CozyGui.TitleSize,
                CozyGui.Ink,
                TextAnchor.MiddleLeft,
                true
            );
            CozyGui.Text(
                new Rect(panel.x + CozyGui.Padding, panel.y + 50, panel.width - CozyGui.Padding * 2, 28),
                app.Text.common.paused,
                CozyGui.HintSize,
                CozyGui.InkSoft
            );
            string instruction =
                depth.RegistrationPending ? app.Text.tools.checkingResult
                : !depth.CanDeliver ? app.Text.tools.onlyWhilePlaying
                : depth.PlacementHint ?? app.Text.tools.aimAtBase;
            CozyGui.Text(
                new Rect(panel.x + CozyGui.Padding, panel.y + 92, panel.width - CozyGui.Padding * 2, 64),
                instruction,
                CozyGui.BodySize,
                CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            if (
                CozyGui.Secondary(
                    new Rect(panel.x + CozyGui.Padding, panel.yMax - 84, 150, 64),
                    app.Text.common.cancel,
                    !depth.RegistrationPending,
                    CozyIcon.Back
                )
            )
                depth.SetMode(ToolMode.Placement, false);
            if (
                CozyGui.Primary(
                    new Rect(panel.x + 182, panel.yMax - 84, panel.width - 202, 64),
                    depth.RegistrationPending ? app.Text.tools.registering : app.Text.tools.registerHere,
                    depth.CanDeliver && depth.PlacementValid && !depth.RegistrationPending,
                    CozyIcon.Check
                )
            )
                depth.CorrectAtCentre();
            return false;
        }

        // The inventory of a game without a skin: a list of buttons, one per item.
        void DrawPlainInventory(HuntSession app, float w, float h, HuntSimulation sim, HuntRound round, float bottom)
        {
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            CozyGui.Scrim(w, h, SheetScrim);
            var panel = new Rect(CozyGui.Margin, bottom - 320, w - CozyGui.Margin * 2, 320);
            CozyGui.Card(panel, radius: CozyGui.ModalRadius);
            CozyGui.IconTitle(
                new Rect(panel.x + 16, panel.y + 16, panel.width - 80, 40),
                app.Text.inventory.title,
                CozyIcon.Bag
            );
            if (CozyGui.IconButton(CozyGui.CloseRect(panel), CozyIcon.Close, CozyGui.Cream))
                app.Tools.SetMode(ToolMode.Inventory, false);
            // An empty inventory says so (a product that grants nothing up front starts every hunt like this).
            string empty = app.Text.inventory.empty;
            CozyGui.Text(
                new Rect(panel.x + 16, panel.y + 58, panel.width - 32, round.Inventory.Items.Count == 0 ? 60 : 28),
                round.Inventory.Items.Count == 0
                    ? empty
                    : app.Text.inventory.pausedHint,
                CozyGui.HintSize
            );
            var viewport = new Rect(panel.x + 16, panel.y + 96, panel.width - 32, 208);
            float rowWidth = viewport.width - 20;
            inventoryScroll = GUI.BeginScrollView(
                viewport,
                inventoryScroll,
                new Rect(0, 0, rowWidth, round.Inventory.Items.Count * 100)
            );
            int index = 0;
            foreach (var item in round.Inventory.Items)
            {
                float remaining = round.Inventory.Remaining(item, sim);
                string label = $"{item.Name} ×{round.Inventory.Count(item.Id)}\n{item.Description}";
                if (remaining > 0)
                    label += " " + string.Format(app.Text.inventory.remaining, remaining);
                if (
                    CozyGui.Secondary(
                        new Rect(0, index++ * 100, rowWidth, 92),
                        label,
                        app.Ready && !app.Sensors.FreezeGame && remaining <= 0 && round.Inventory.Count(item.Id) > 0
                    )
                )
                {
                    app.Tools.UseItem(item.Id);
                }
            }
            GUI.EndScrollView();
        }

        void DrawInstallationMenu(
            HuntSession app,
            float w,
            float h,
            HuntSimulation sim,
            HuntRound round,
            float bottom,
            ToolController depth
        )
        {
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            CozyGui.Scrim(w, h, SheetScrim);
            var panel = InstallationPanel(w, bottom);
            CozyGui.Card(panel, radius: CozyGui.ModalRadius);
            float tiles = panel.y + 96;
            if (CozyGui.Skin != null)
            {
                if (SheetHeader(app.Text, panel, app.Text.tools.install, CozyIcon.Hammer))
                    depth.SetMode(ToolMode.Menu, false);
                tiles = panel.y + SheetPad + SheetHead;
            }
            else
            {
                CozyGui.IconTitle(
                    new Rect(
                        panel.x + CozyGui.Padding,
                        panel.y + CozyGui.Padding,
                        panel.width - CozyGui.Padding * 2 - 48,
                        40
                    ),
                    app.Text.tools.installOrRemove,
                    CozyIcon.Hammer,
                    iconSize: 32
                );
                if (CozyGui.IconButton(CozyGui.CloseRect(panel), CozyIcon.Close, CozyGui.Cream))
                    depth.SetMode(ToolMode.Menu, false);
                CozyGui.Text(
                    new Rect(panel.x + CozyGui.Padding, panel.y + 58, panel.width - CozyGui.Padding * 2, 28),
                    app.Text.common.paused,
                    CozyGui.HintSize,
                    CozyGui.InkSoft
                );
            }
            int obstacleLimit = app.settings.ObstacleLimitForHoles(sim.Navigation.Holes.Count);
            var detection = round.Detection;
            int sensorCount = detection?.Count ?? 0,
                sensorLimit = detection?.Rules.Limit ?? 0;
            float tileWidth = (panel.width - CozyGui.Padding * 2 - CozyGui.Gap) * .5f;
            if (
                ToolChoice(
                    app.Text,
                    new Rect(panel.x + CozyGui.Padding, tiles, tileWidth, 144),
                    app.Text.tools.obstacle,
                    app.Text.tools.obstacleHint,
                    CozyIcon.Obstacle,
                    sim.Navigation.Obstacles.Count,
                    obstacleLimit,
                    depth.CanDeliver && sim.Navigation.Obstacles.Count < obstacleLimit,
                    CozyGui.Sky
                )
            )
            {
                depth.SetMode(ToolMode.Menu, false);
                app.Tools.BeginPlacement(InstallationKind.Obstacle);
            }
            if (
                ToolChoice(
                    app.Text,
                    new Rect(panel.x + CozyGui.Padding + CozyGui.Gap + tileWidth, tiles, tileWidth, 144),
                    app.Text.tools.sensor,
                    app.Text.tools.sensorHint,
                    CozyIcon.Sensor,
                    sensorCount,
                    sensorLimit,
                    depth.CanDeliver && sensorCount < sensorLimit,
                    CozyGui.Leaf
                )
            )
            {
                depth.SetMode(ToolMode.Menu, false);
                app.Tools.BeginPlacement(InstallationKind.Sensor);
            }
            if (
                CozyGui.Secondary(
                    new Rect(panel.x + CozyGui.Padding, tiles + 156, panel.width - CozyGui.Padding * 2, 56),
                    app.Text.tools.remove,
                    sim.Navigation.Obstacles.Count > 0 || sensorCount > 0,
                    CozyIcon.Close
                )
            )
            {
                depth.SetMode(ToolMode.Menu, false);
                depth.SetMode(ToolMode.Release, true);
            }
        }

        void DrawReleaseCard(HuntSession app, float w, float h, float bottom)
        {
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            bool tracked = app.Viewer.Tracking;
            if (GUIUtility.hotControl == 0)
                releaseTarget = app.Tools.FindReleaseTarget(out releaseSensor, out releaseName);
            var panel = ReleasePanel(w, bottom);
            CozyGui.Card(panel, radius: CozyGui.ModalRadius);
            CozyGui.Title(
                new Rect(panel.x + CozyGui.Padding, panel.y + 14, panel.width - CozyGui.Padding * 2, 32),
                app.Text.tools.aimToRemove,
                CozyGui.TitleSize,
                CozyGui.Ink,
                TextAnchor.MiddleLeft,
                true
            );
            CozyGui.Text(
                new Rect(panel.x + CozyGui.Padding, panel.y + 50, panel.width - CozyGui.Padding * 2, 28),
                app.Text.common.paused,
                CozyGui.HintSize
            );
            string hint =
                !tracked ? app.Text.tools.recoverTracking
                : releaseTarget < 0 ? app.Text.tools.aimAtInstalled
                : releaseName + "\n" + (releaseSensor ? app.Text.tools.canRemove : app.Text.tools.clearThenRemove);
            CozyGui.Text(
                new Rect(panel.x + CozyGui.Padding, panel.y + 92, panel.width - CozyGui.Padding * 2, 64),
                hint,
                CozyGui.BodySize,
                releaseTarget >= 0 && tracked ? CozyGui.LeafDark : CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            if (
                CozyGui.Secondary(
                    new Rect(panel.x + CozyGui.Padding, panel.yMax - 84, 150, 64),
                    app.Text.common.cancel,
                    true,
                    CozyIcon.Back
                )
            )
                app.Tools.SetMode(ToolMode.Release, false);
            if (
                CozyGui.Primary(
                    new Rect(panel.x + 182, panel.yMax - 84, panel.width - 202, 64),
                    app.Text.tools.removeThis,
                    tracked && releaseTarget >= 0,
                    CozyIcon.Check
                )
            )
            {
                bool removed = releaseSensor
                    ? app.Tools.ReleaseSensor(releaseTarget)
                    : app.Tools.ReleaseObstacle(releaseTarget);
                if (removed)
                {
                    app.Tools.SetMode(ToolMode.Release, false);
                    releaseTarget = -1;
                }
            }
        }

        // The two tools the player opens during the chase: the inventory and the installations.
        void DrawToolBar(HuntSession app, float w, float h, HuntRound round, float bottom, ToolController depth)
        {
            var detection = round.Detection;
            const float toolWidth = 96,
                toolHeight = 76;
            // Reserve the entire bottom action strip, including the gaps around the buttons.
            CozyGui.BlockWorldInput(new Rect(0, bottom - toolHeight - 16, w, h - bottom + toolHeight + 16));
            if (CozyGui.Skin != null)
            {
                // A skinned product shows the two tools as one labelled bar (its tab-bar look), not two bare buttons.
                // The bar stays at the bottom edge whatever is drawn above it (the debug text).
                float barBottom = h - CozyGui.SafeBottom;
                CozyGui.BlockWorldInput(new Rect(0, barBottom - toolHeight - 16, w, h - barBottom + toolHeight + 16));
                var plank = new Rect(CozyGui.Margin, barBottom - toolHeight, w - CozyGui.Margin * 2, toolHeight);
                CozyGui.Skin.Plank(plank);
                float half = (plank.width - 24) * .5f;
                app.Marks.Set(UiMarks.HuntBag, new Rect(plank.x + 12, plank.y + 8, half, plank.height - 22));
                app.Marks.Set(UiMarks.HuntInstall, new Rect(plank.x + 12 + half, plank.y + 8, half, plank.height - 22));
                if (
                    PlankTool(
                        new Rect(plank.x + 12, plank.y + 8, half, plank.height - 22),
                        app.Text.inventory.title,
                        CozyIcon.Bag,
                        depth.CanDeliver
                    )
                )
                {
                    depth.SetMode(ToolMode.Inventory, true);
                    quests.Expanded = false;
                }
                if (
                    PlankTool(
                        new Rect(plank.x + 12 + half, plank.y + 8, half, plank.height - 22),
                        app.Text.tools.install,
                        CozyIcon.Hammer,
                        depth.CanDeliver
                    )
                )
                {
                    depth.SetMode(ToolMode.Menu, true);
                    quests.Expanded = false;
                }
                // A divider between the two, as between the cells of a tab bar.
                CozyGui.Box(new Rect(plank.center.x - 1, plank.y + 14, 2, plank.height - 34), PlankDivider);
            }
            else
            {
                if (
                    CozyGui.Button(
                        new Rect(w - CozyGui.Margin - toolWidth, bottom - toolHeight, toolWidth, toolHeight),
                        "",
                        CozyGui.Sky,
                        depth.CanDeliver,
                        icon: CozyIcon.Hammer
                    )
                )
                {
                    depth.SetMode(ToolMode.Menu, true);
                    quests.Expanded = false;
                }
                if (
                    CozyGui.Button(
                        new Rect(CozyGui.Margin, bottom - toolHeight, toolWidth, toolHeight),
                        "",
                        CozyGui.Sky,
                        depth.CanDeliver,
                        icon: CozyIcon.Bag
                    )
                )
                {
                    depth.SetMode(ToolMode.Inventory, true);
                    quests.Expanded = false;
                }
            }
        }

        /// <summary>Where the installation menu stands above the given bottom line.</summary>
        public static Rect InstallationPanel(float width, float bottom)
        {
            // Under a skin the sheet's header is one line (the pause note stands beside the title), so it is shorter.
            float height = CozyGui.Skin != null ? SheetPad + SheetHead + 212 + 16 : 324;
            return new Rect(CozyGui.Margin, bottom - height, width - CozyGui.Margin * 2, height);
        }

        /// <summary>Where the release card stands above the given bottom line.</summary>
        public static Rect ReleasePanel(float width, float bottom) =>
            new Rect(CozyGui.Margin, bottom - 256, width - CozyGui.Margin * 2, 256);

        /// <summary>The wash under a bottom sheet (the bag, installation): one and the same for both. A skinned product's is warmer and darker.</summary>
        static Color SheetScrim => CozyGui.Skin != null ? SkinnedSheetScrim : PlainSheetScrim;

        /// <summary>
        /// The one header of a skinned product's bottom sheets (the bag, installation): the picture, the title, the
        /// quiet note that the hunt is paused right after the title, and the X against the right edge. The same
        /// place on every sheet. Returns true when the X is tapped.
        /// </summary>
        static bool SheetHeader(UiText text, Rect panel, string title, CozyIcon icon)
        {
            float x = panel.x + SheetPad,
                y = panel.y + SheetPad;
            CozyGui.IconTitle(new Rect(x, y, panel.width - SheetPad * 2 - 44, 40), title, icon, iconSize: 28);
            float words = CozyGui
                .Style(CozyGui.TitleSize, TextAnchor.MiddleLeft, true, true)
                .CalcSize(new GUIContent(title))
                .x;
            CozyGui.Text(
                new Rect(x + 28 + CozyGui.Gap + words + 14, y + 3, 160, 40),
                text.common.paused,
                CozyGui.HintSize,
                CozyGui.InkSoft,
                TextAnchor.MiddleLeft
            );
            return CozyGui.IconButton(
                new Rect(panel.xMax - SheetPad - 30, y + 5, 30, 30),
                CozyIcon.Close,
                CozyGui.Cream
            );
        }

        /// <summary>
        /// A skinned product's hunt inventory (the product may word it otherwise: a bag): a sheet at the bottom of
        /// the screen. The items are cards in rows of four, as in the product's menu (picture, name, how many); a
        /// tap on one shows under them what it does. The sheet keeps one size whatever is chosen: the place of the
        /// description and the button that uses the item are always there, the button unlit until an item is
        /// chosen. A touch outside the sheet or its X closes it. The hunt is paused meanwhile.
        /// </summary>
        void DrawInventoryPopup(HuntSession app, float w, float h, HuntSimulation sim, HuntRound round)
        {
            CozyGui.BlockWorldInput(new Rect(0, 0, w, h));
            CozyGui.Scrim(w, h, SheetScrim);
            // Opened anew: what was said about the last try is forgotten.
            if (Time.frameCount - inventoryFrame > 2)
                itemNote = null;
            inventoryFrame = Time.frameCount;
            var items = round.Inventory.Items;
            int count = items.Count;
            HuntItemDefinition chosen = null;
            foreach (var item in items)
                if (item.Id == chosenItem && round.Inventory.Count(item.Id) > 0)
                    chosen = item;
            const float cell = 108,
                gap = 8,
                head = SheetHead,
                pad = SheetPad;
            const int columns = 4;
            int rows = Mathf.Clamp((count + columns - 1) / columns, 1, 2);
            const float note = 56,
                foot = 4 + note + 6 + CozyGui.Action;
            float listHeight = rows * (cell + gap) - gap;
            float height = pad + head + listHeight + foot + pad + 6;
            float sheetBottom = app.boardView.DebugVisible
                ? h - CozyGui.SafeBottom - 76 - 12 - Mathf.Min(380, h * .26f) - 12
                : h - CozyGui.SafeBottom;
            var panel = new Rect(CozyGui.Margin, sheetBottom - height, w - CozyGui.Margin * 2, height);
            if (HuntHud.DismissOutside(panel, Event.current))
            {
                app.Tools.SetMode(ToolMode.Inventory, false);
                return;
            }
            CozyGui.Card(panel, radius: CozyGui.ModalRadius);
            float x = panel.x + pad,
                cw = panel.width - pad * 2,
                y = panel.y + pad;
            if (SheetHeader(app.Text, panel, app.Text.inventory.title, CozyIcon.Bag))
            {
                app.Tools.SetMode(ToolMode.Inventory, false);
                return;
            }
            y += head;
            int allRows = Mathf.Max(1, (count + columns - 1) / columns);
            bool scrolls = allRows > rows;
            float rowWidth = cw - (scrolls ? 20 : 0);
            float cellWidth = (rowWidth - gap * (columns - 1)) / columns;
            inventoryScroll = GUI.BeginScrollView(
                new Rect(x, y, cw, listHeight),
                inventoryScroll,
                new Rect(0, 0, rowWidth, allRows * (cell + gap) - gap)
            );
            int index = 0;
            foreach (var item in items)
            {
                var r = new Rect(index % columns * (cellWidth + gap), index / columns * (cell + gap), cellWidth, cell);
                index++;
                bool selected = item == chosen;
                int owned = round.Inventory.Count(item.Id);
                bool tapped = CozyGui.Clickable(r, owned > 0, out _);
                CozyGui.Card(
                    r,
                    false,
                    face: selected ? Color.Lerp(CozyGui.QuestFace, CozyGui.Leaf, .55f) : CozyGui.QuestFace
                );
                // A card as in the bag: the picture on top, the name under it, how many in the corner.
                var picture = new Rect(r.center.x - 24, r.y + 10, 48, 48);
                if (!CozyGui.Skin.DrawItem(picture, item.Id))
                    CozyIcons.Draw(new Rect(picture.x + 8, picture.y + 8, 32, 32), CozyIcon.Box, CozyGui.InkSoft);
                CozyGui.Text(
                    new Rect(r.x + 4, r.yMax - 40, r.width - 8, 26),
                    item.Name,
                    14,
                    owned > 0 ? CozyGui.Ink : CozyGui.InkSoft,
                    TextAnchor.MiddleCenter,
                    true
                );
                var badge = new Rect(r.xMax - 42, r.y + 6, 36, 22);
                CozyGui.Box(badge, CozyGui.Ink, 8);
                CozyGui.Text(badge, "×" + owned, 14, CozyGui.Cream, TextAnchor.MiddleCenter, true);
                if (tapped)
                {
                    chosenItem = selected ? null : item.Id;
                    itemNote = null;
                }
            }
            for (; index < rows * columns; index++)
                CozyGui.Box(
                    new Rect(index % columns * (cellWidth + gap), index / columns * (cell + gap), cellWidth, cell),
                    CozyGui.Faded(CozyGui.Ink, .08f),
                    6
                );
            GUI.EndScrollView();
            y += listHeight + 4;
            string empty = app.Text.inventory.empty;
            float remaining = chosen != null ? round.Inventory.Remaining(chosen, sim) : 0;
            // Why the item could not be used just now takes the description's place until another is chosen.
            if (chosen != null && itemNote != null)
                CozyGui.Text(
                    new Rect(x, y, cw, note),
                    itemNote,
                    CozyGui.SmallSize,
                    CozyGui.AlertRed,
                    TextAnchor.MiddleCenter,
                    true
                );
            else if (chosen != null)
                CozyGui.Text(
                    new Rect(x, y, cw, note),
                    chosen.Description
                        + (remaining > 0 ? "\n" + string.Format(app.Text.inventory.inUse, remaining) : ""),
                    CozyGui.SmallSize,
                    CozyGui.Ink,
                    TextAnchor.MiddleCenter
                );
            else
                CozyGui.Text(
                    new Rect(x, y, cw, note),
                    count == 0 ? empty : app.Text.inventory.tapForDetail,
                    CozyGui.SmallSize,
                    CozyGui.InkSoft,
                    TextAnchor.MiddleCenter
                );
            if (
                CozyGui.Primary(
                    new Rect(x, y + note + 6, cw, CozyGui.Action),
                    app.Text.inventory.use,
                    chosen != null && app.Ready && !app.Sensors.FreezeGame && remaining <= 0
                )
                && chosen != null
            )
            {
                if (!app.Tools.UseItem(chosen.Id))
                    itemNote = app.Text.inventory.Note(round.Inventory.LastNote);
            }
        }

        /// <summary>One labelled tool on the plank: icon and name side by side, lit while pressed.</summary>
        static bool PlankTool(Rect cell, string label, CozyIcon icon, bool enabled)
        {
            bool clicked = CozyGui.Clickable(cell, enabled, out bool hot);
            if (hot)
                CozyGui.Box(cell, CozyGui.Shades.PressedWash);
            Color ink = CozyGui.Faded(CozyGui.Cream, enabled ? 1 : .45f);
            const float s = 32;
            float textWidth = CozyGui.Style(20, TextAnchor.MiddleLeft, true, true).CalcSize(new GUIContent(label)).x;
            float start = cell.center.x - (s + 10 + textWidth) * .5f;
            CozyIcons.Draw(new Rect(start, cell.center.y - s * .5f, s, s), icon, ink);
            CozyGui.Title(
                new Rect(start + s + 10, cell.y, textWidth + 6, cell.height),
                label,
                20,
                ink,
                TextAnchor.MiddleLeft,
                true
            );
            return clicked;
        }

        static bool ToolChoice(
            UiText text,
            Rect rect,
            string name,
            string description,
            CozyIcon icon,
            int count,
            int limit,
            bool enabled,
            Color color
        )
        {
            bool selected = CozyGui.Button(rect, "", color, enabled);
            Color ink =
                !enabled ? CozyGui.InkSoft
                : color.grayscale > .72f ? CozyGui.Ink
                : Color.white;
            Color detail = enabled && color.grayscale <= .72f ? Color.Lerp(Color.white, color, .12f) : CozyGui.InkSoft;
            // Four rows with an eight-unit gap; keep the existing 144-unit card height.
            CozyIcons.Draw(new Rect(rect.center.x - 16, rect.y + 40, 32, 32), icon, ink);
            CozyGui.Title(
                new Rect(rect.x + 8, rect.y + 8, rect.width - 16, 24),
                name,
                CozyGui.BodySize,
                ink,
                TextAnchor.MiddleCenter,
                true
            );
            CozyGui.Text(
                new Rect(rect.x + 8, rect.y + 80, rect.width - 16, 24),
                description,
                CozyGui.SmallSize,
                detail,
                TextAnchor.MiddleCenter
            );
            CozyGui.Text(
                new Rect(rect.x + 8, rect.y + 112, rect.width - 16, 24),
                string.Format(text.tools.installed, count, limit),
                CozyGui.SmallSize,
                detail,
                TextAnchor.MiddleCenter
            );
            return selected;
        }
    }
}
