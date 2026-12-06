using System.Linq;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>The workbench's tabs, in the order they are drawn.</summary>
    public enum CraftTab
    {
        Items,
        Equipment,
        Spells,
    }

    public sealed class CraftingWorkbench
    {
        public RecipeDefinition Selected { get; private set; }
        Vector2 needsScroll;

        public void Select(RecipeDefinition recipe)
        {
            if (Selected == recipe)
                return;
            Selected = recipe;
            needsScroll = Vector2.zero;
        }

        public RecipeDefinition[] AvailableRecipes(RecipeDefinition[] recipes, PlayerProgressData data, CraftTab tab)
        {
            var available = recipes.Where(r =>
                    data.knownRecipeIds.Contains(r.id)
                    && (
                        tab == CraftTab.Spells
                            ? r.resultSpell != null
                            : r.resultItem
                                && r.resultItem.kind
                                    == (tab == CraftTab.Items ? ItemKind.Consumable : ItemKind.Equipment)
                    )
                )
                .ToArray();
            if (Selected && !available.Contains(Selected))
                Select(null);
            return available;
        }

        // On the workbench: what the chosen recipe makes, and each material and the gold it needs against what is owned.
        public void DrawRecipeNeeds(
            SignalText words,
            Rect bench,
            PlayerProgressData data,
            float needLine,
            float needRoom
        )
        {
            string result = Selected.resultSpell
                ? string.Format(words.crafting.learnForever, Selected.resultSpell.displayName)
                : $"{Selected.resultItem.displayName} ×{Selected.resultAmount}";
            SignalSkin.Text(
                new Rect(bench.x + 24, bench.y + 16, bench.width - 48, 34),
                result,
                21,
                false,
                TextAnchor.MiddleLeft,
                true
            );
            var needs = new Rect(bench.x + 20, bench.y + 54, bench.width - 40, needRoom);
            SignalSkin.Slot(needs);
            int lines = Selected.ingredients.Length + 1;
            bool scrolls = lines * needLine > needs.height - 8 + .5f;
            float inner = needs.width - 20 - (scrolls ? 18 : 0);
            needsScroll = GUI.BeginScrollView(
                new Rect(needs.x + 10, needs.y + 4, needs.width - 20, needs.height - 8),
                needsScroll,
                new Rect(0, 0, inner, lines * needLine)
            );
            // One line each: its picture and what it is against the left edge, how many against the right.
            void Need(int index, Texture2D picture, string name, string written, bool enough)
            {
                float line = index * needLine;
                SignalSkin.DrawIcon(new Rect(0, line + 2, 24, 24), picture, false, true);
                SignalSkin.Text(new Rect(32, line, inner - 32, needLine), name, 17, !enough, TextAnchor.MiddleLeft);
                SignalSkin.Text(
                    new Rect(0, line, inner, needLine),
                    written,
                    17,
                    !enough,
                    TextAnchor.MiddleRight
                );
            }
            for (int i = 0; i < Selected.ingredients.Length; i++)
            {
                var ingredient = Selected.ingredients[i];
                int have = data.inventory.MaterialCount(ingredient.material.id);
                Need(
                    i,
                    ingredient.material.icon
                        ? ingredient.material.icon.texture
                        : SignalSkin.Icon(ingredient.material.id),
                    ingredient.material.displayName,
                    NeedText(words, $"{have} / {ingredient.amount}", have >= ingredient.amount),
                    have >= ingredient.amount
                );
            }
            Need(
                lines - 1,
                SignalSkin.Icon(SignalIconId.Gold),
                words.common.gold,
                GoldNeed(words, Selected, data.gold),
                Selected.CanAffordGold(data.gold)
            );
            GUI.EndScrollView();
        }

        /// <summary>A need as the bench writes it: what is owned against what is asked, and a word when that is short.</summary>
        static string NeedText(SignalText words, string amount, bool enough) =>
            amount + (enough ? "" : " " + words.crafting.lacking);

        /// <summary>The gold line of a recipe on the bench, for an owner of this much gold.</summary>
        public static string GoldNeed(SignalText words, RecipeDefinition recipe, long gold) =>
            NeedText(words, $"{gold:N0} / {recipe.goldCost:N0}", recipe.CanAffordGold(gold));
    }
}
