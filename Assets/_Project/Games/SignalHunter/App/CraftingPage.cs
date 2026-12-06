using System;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;
using static SignalHunter.GridWidgets;

namespace SignalHunter
{
    /// <summary>
    /// The menu's workbench: the recipe that is chosen with what it needs against what is owned, the button that
    /// makes it, and under it the known recipes as a grid. Something made is shown by the celebration popup; only
    /// what went wrong is said here.
    /// </summary>
    internal sealed class CraftingPage : ISheetPage
    {
        // The letter on a recipe's tile when its result has no picture.
        static readonly Color RecipeGlyph = new Color(1f, .84f, .5f);

        readonly SignalHunterApp game;
        readonly HuntSession session;
        readonly MenuState menu;
        readonly CelebrationPopups celebrations;
        readonly GuideOverlay guides;

        public CraftingPage(SignalHunterApp game, MenuState menu, CelebrationPopups celebrations, GuideOverlay guides)
        {
            this.game = game;
            session = game.session;
            this.menu = menu;
            this.celebrations = celebrations;
            this.guides = guides;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        RecipeDefinition FindRecipe(string id) => Catalog.Recipe(id);

        bool AtWorkbench =>
            game.Saves
            && session.Opening
            && !session.Boss.Active
            && !game.PopupOpen
            && game.CurrentPage == SignalHunterApp.Page.Crafting;

        public CraftStatus Availability(string recipeId)
        {
            if (!AtWorkbench)
                return CraftStatus.WorkbenchUnavailable;
            var recipe = FindRecipe(recipeId);
            return recipe ? Progress.CraftAvailability(recipe.CraftRules()) : CraftStatus.UnknownRecipe;
        }

        public CraftStatus Craft(string recipeId, string operationId)
        {
            if (!AtWorkbench)
                return CraftStatus.WorkbenchUnavailable;
            var recipe = FindRecipe(recipeId);
            var result = recipe ? Progress.TryCraft(recipe.CraftRules(), operationId) : CraftStatus.UnknownRecipe;
            // Something made is a popup of its own (with its jingle); only what went wrong is said under the bench.
            if (result == CraftStatus.Completed)
            {
                menu.Notice = "";
                celebrations.ShowCrafted(recipe);
                guides.QueueCraft(recipe);
            }
            else
            {
                menu.Notice = CraftStatusText(result);
                SignalAudio.Play(SignalSound.Error);
            }
            return result;
        }

        string CraftStatusText(CraftStatus status)
        {
            switch (status)
            {
                case CraftStatus.Ready:
                    return Words.crafting.craft;
                case CraftStatus.Completed:
                    return Words.crafting.crafted;
                case CraftStatus.Duplicate:
                    return Words.crafting.duplicate;
                case CraftStatus.RecipeNotOwned:
                    return Words.crafting.unknownRecipe;
                case CraftStatus.AlreadyLearned:
                    return Words.crafting.alreadyLearned;
                case CraftStatus.InsufficientMaterials:
                    return Words.crafting.noMaterials;
                case CraftStatus.InsufficientGold:
                    return Words.crafting.noGold;
                case CraftStatus.InventoryFull:
                    return Words.crafting.ownedLimit;
                case CraftStatus.StorageUnavailable:
                    return Words.common.storageWaiting;
                case CraftStatus.SaveFailed:
                    return Words.crafting.saveFailed;
                case CraftStatus.WorkbenchUnavailable:
                    return Words.crafting.canCraft;
                default:
                    return Words.crafting.chooseRecipe;
            }
        }

        public CraftingWorkbench Workbench { get; } = new CraftingWorkbench();

        public string Title => Words.home.crafting;
        public string[] Tabs => Words.crafting.tabs;

        public void Draw(float x, float y, float width, float height)
        {
            var data = Progress.Player.Data;
            var available = Workbench.AvailableRecipes(Catalog.recipes, data, (CraftTab)menu.Tab);
            // Top: the workbench. The selected recipe, what it needs against what is owned, and the craft button.
            // The bench keeps one size whatever is chosen, so the list under it never moves: what a recipe needs
            // stands in a recessed box of four lines (three materials and the gold), which scrolls when a recipe needs more.
            const float needLine = 28,
                needRoom = 4 * needLine + 8;
            var bench = new Rect(x, y, width, 16 + 34 + 4 + needRoom + 12 + SignalSkin.ControlHeight + 22);
            SignalSkin.Panel(bench);
            if (Workbench.Selected)
            {
                Workbench.DrawRecipeNeeds(Words, bench, data, needLine, needRoom);
            }
            else
                SignalSkin.Text(
                    new Rect(bench.x + 24, bench.y + 16, bench.width - 48, bench.height - 104),
                    available.Length > 0
                        ? Words.crafting.choose
                        : Words.crafting.noRecipes,
                    18,
                    true,
                    TextAnchor.MiddleCenter
                );
            var status = Workbench.Selected ? Availability(Workbench.Selected.id) : CraftStatus.UnknownRecipe;
            if (
                SignalSkin.IconButton(
                    new Rect(
                        bench.x + 24,
                        bench.yMax - SignalSkin.ControlHeight - 22,
                        bench.width - 48,
                        SignalSkin.ControlHeight
                    ),
                    CraftStatusText(status),
                    SignalIconId.ActionCraft,
                    SignalSkin.Tone.Gold,
                    status == CraftStatus.Ready,
                    22
                )
            )
                Craft(Workbench.Selected.id, Guid.NewGuid().ToString("N"));
            float listTop = bench.yMax + 12;
            DrawRecipeGrid(x, y, width, height, listTop, available);
            DrawCraftNotice(x, width, listTop);
        }

        void DrawRecipeGrid(float x, float y, float width, float height, float listTop, RecipeDefinition[] available)
        {
            // Known recipes as a grid; what can be crafted right now is lit, the rest is dimmed.
            Grid(
                ref menu.Scroll,
                x,
                listTop,
                width,
                y + height - listTop,
                FillCells(available.Length, y + height - listTop, ItemCell),
                ItemCell,
                (i, r) =>
                {
                    if (i >= available.Length)
                    {
                        SignalSkin.Slot(r);
                        return;
                    }
                    var recipe = available[i];
                    string name = recipe.resultSpell ? recipe.resultSpell.displayName : recipe.resultItem.displayName;
                    bool ready = Progress.CraftAvailability(recipe.CraftRules()) == CraftStatus.Ready;
                    if (
                        Tile(
                            r,
                            new TileContent
                            {
                                caption = name,
                                sprite = recipe.icon ? recipe.icon
                                    : recipe.resultSpell ? recipe.resultSpell.icon
                                    : recipe.resultItem.icon,
                                iconId = recipe.resultSpell
                                    ? SignalIconId.Element(recipe.resultSpell.elementId)
                                    : recipe.resultItem.id,
                                glyph = Glyph(name),
                                glyphColor = RecipeGlyph,
                                badge = recipe.resultAmount > 1 ? "×" + recipe.resultAmount : null,
                                selected = Workbench.Selected == recipe,
                                dim = !ready,
                            }
                        )
                    )
                    {
                        Workbench.Select(recipe);
                        menu.Notice = "";
                    }
                }
            );
        }

        void DrawCraftNotice(float x, float width, float listTop)
        {
            // What a failed craft has to say lies over the top of the list for as long as it is said: it takes no room of its own.
            if (!string.IsNullOrEmpty(menu.Notice) && Event.current.type == EventType.Repaint)
            {
                float wide = Mathf.Min(
                    width,
                    CozyGui.Style(16, TextAnchor.MiddleCenter, true).CalcSize(new GUIContent(menu.Notice)).x + 36
                );
                var chip = new Rect(x + (width - wide) * .5f, listTop + 6, wide, 34);
                CozyGui.Box(chip, SignalSkin.Track, 8);
                CozyGui.Text(chip, menu.Notice, 16, SignalSkin.Light, TextAnchor.MiddleCenter, true);
            }
        }

        /// <summary>The gold a recipe costs against the gold owned, as the bench writes it.</summary>
        public string GoldText(RecipeDefinition recipe) =>
            CraftingWorkbench.GoldNeed(Words, recipe, Progress.Player.Data.gold);
    }
}
