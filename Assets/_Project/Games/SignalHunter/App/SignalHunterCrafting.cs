using System;
using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    public sealed partial class SignalHunterApp
    {
        RecipeDefinition FindRecipe(string id) => catalog.recipes.FirstOrDefault(r => r && r.id == id);

        bool AtWorkbench =>
            !VerificationMode
            && session.Opening
            && !session.Boss.Active
            && !session.FlowHud.SettingsOpen
            && !session.FlowHud.RecordsOpen
            && CurrentPage == Page.Crafting;

        public CraftStatus CraftAvailability(string recipeId)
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
                notice = "";
                ShowCrafted(recipe);
            }
            else
            {
                notice = CraftStatusText(result);
                SignalAudio.Play("error");
            }
            return result;
        }

        static string CraftStatusText(CraftStatus status)
        {
            switch (status)
            {
                case CraftStatus.Ready:
                    return "제작";
                case CraftStatus.Completed:
                    return "제작 완료";
                case CraftStatus.Duplicate:
                    return "이미 처리한 제작 요청";
                case CraftStatus.RecipeNotOwned:
                    return "제작법을 아직 몰라요";
                case CraftStatus.AlreadyLearned:
                    return "이미 습득한 마법";
                case CraftStatus.InsufficientMaterials:
                    return "재료 부족";
                case CraftStatus.InsufficientGold:
                    return "골드 부족";
                case CraftStatus.InventoryFull:
                    return "보유 수량 한도";
                case CraftStatus.StorageUnavailable:
                    return "저장 복구 대기 중";
                case CraftStatus.SaveFailed:
                    return "저장하지 못해 차감되지 않았어요. 다시 시도하세요";
                case CraftStatus.WorkbenchUnavailable:
                    return "제작대에서 제작할 수 있어요";
                default:
                    return "제작법을 선택하세요";
            }
        }

        public CraftingWorkbench Workbench { get; } = new CraftingWorkbench();

        void DrawCrafting(float x, float y, float width, float height)
        {
            var data = Progress.Player.Data;
            var available = Workbench.AvailableRecipes(catalog.recipes, data, tab);
            // Top: the workbench. The selected recipe, what it needs against what is owned, and the craft button.
            // The bench keeps one size whatever is chosen, so the list under it never moves: what a recipe needs
            // stands in a recessed box of four lines (three materials and the gold), which scrolls when a recipe needs more.
            const float needLine = 28,
                needRoom = 4 * needLine + 8;
            var bench = new Rect(x, y, width, 16 + 34 + 4 + needRoom + 12 + SignalSkin.ControlHeight + 22);
            SignalSkin.Panel(bench);
            if (Workbench.Selected)
            {
                Workbench.DrawRecipeNeeds(bench, data, needLine, needRoom);
            }
            else
                SignalSkin.Text(
                    new Rect(bench.x + 24, bench.y + 16, bench.width - 48, bench.height - 104),
                    available.Length > 0
                        ? "아래에서 만들 것을 고르세요.\n필요한 재료와 골드가 여기에 표시돼요."
                        : "이 종류의 제작법이 아직 없어요.",
                    18,
                    true,
                    TextAnchor.MiddleCenter
                );
            var status = Workbench.Selected ? CraftAvailability(Workbench.Selected.id) : CraftStatus.UnknownRecipe;
            if (
                SignalSkin.IconButton(
                    new Rect(
                        bench.x + 24,
                        bench.yMax - SignalSkin.ControlHeight - 22,
                        bench.width - 48,
                        SignalSkin.ControlHeight
                    ),
                    CraftStatusText(status),
                    "action_craft",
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
                            name,
                            sprite: recipe.icon ? recipe.icon
                                : recipe.resultSpell ? recipe.resultSpell.icon
                                : recipe.resultItem.icon,
                            iconId: recipe.resultSpell
                                ? "element_"
                                    + (
                                        string.IsNullOrEmpty(recipe.resultSpell.elementId)
                                            ? "none"
                                            : recipe.resultSpell.elementId
                                    )
                                : recipe.resultItem.id,
                            glyph: Glyph(name),
                            glyphColor: new Color(1f, .84f, .5f),
                            badge: recipe.resultAmount > 1 ? "×" + recipe.resultAmount : null,
                            selected: Workbench.Selected == recipe,
                            dim: !ready
                        )
                    )
                    {
                        Workbench.Select(recipe);
                        notice = "";
                    }
                }
            );
        }

        void DrawCraftNotice(float x, float width, float listTop)
        {
            // What a failed craft has to say lies over the top of the list for as long as it is said: it takes no room of its own.
            if (!string.IsNullOrEmpty(notice) && Event.current.type == EventType.Repaint)
            {
                float wide = Mathf.Min(
                    width,
                    CozyGui.Style(16, TextAnchor.MiddleCenter, true).CalcSize(new GUIContent(notice)).x + 36
                );
                var chip = new Rect(x + (width - wide) * .5f, listTop + 6, wide, 34);
                CozyGui.Box(chip, SignalSkin.Track, 8);
                CozyGui.Text(chip, notice, 16, SignalSkin.Light, TextAnchor.MiddleCenter, true);
            }
        }
    }
}
