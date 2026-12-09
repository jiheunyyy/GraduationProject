using System.Collections.Generic;
using ArHunt.Core;
using static SignalHunter.BattleWidgets;

namespace SignalHunter
{
    internal static class RewardPresentation
    {
        /// <summary>
        /// What a grant paid, written out: the rows of the result screen, one to a line. For where a reward is only
        /// text (the developer overlay on a PC), so it reads what the player's screen lists.
        /// </summary>
        internal static string Text(ProgressStore progress, SignalHunterCatalog catalog, string grantId)
        {
            var rows = new List<ResultRow>();
            Collect(rows, progress, catalog, grantId);
            var text = new System.Text.StringBuilder();
            foreach (var row in rows)
            {
                if (text.Length > 0)
                    text.Append('\n');
                text.Append(row.Name);
                if (!string.IsNullOrEmpty(row.Amount))
                    text.Append(' ').Append(row.Amount);
            }
            return text.ToString();
        }

        /// <summary>What a grant paid, as rows: experience (and a level up), gold, each material, each recipe.</summary>
        internal static void Collect(List<ResultRow> rows, ProgressStore progress, SignalHunterCatalog catalog, string grantId)
        {
            rows.Clear();
            if (grantId == null || !progress.Results.TryGetValue(grantId, out var grant))
                return;
            if (!grant.Changed)
            {
                rows.Add(new ResultRow(null, catalog.text.result.alreadyGranted, ""));
                return;
            }
            if (grant.Experience > 0)
                rows.Add(new ResultRow(SignalSkin.Icon(SignalIconId.RewardExperience), catalog.text.common.experience, "+" + grant.Experience));
            if (grant.LeveledUp)
                rows.Add(
                    new ResultRow(
                        SignalSkin.Icon(SignalIconId.RewardLevel),
                        catalog.text.common.levelUp,
                        $"{catalog.text.common.LevelOf(grant.LevelBefore)} → {catalog.text.common.LevelOf(grant.LevelAfter)}",
                        true
                    )
                );
            AppendLoot(rows, catalog, grant);
        }

        internal static void AppendLoot(List<ResultRow> rows, SignalHunterCatalog catalog, ExperienceGrant grant)
        {
            if (grant.Gold > 0)
                rows.Add(new ResultRow(SignalSkin.Icon(SignalIconId.Gold), catalog.text.common.gold, "+" + grant.Gold.ToString("N0")));
            foreach (var stack in grant.Loot.Materials)
            {
                var material = System.Array.Find(catalog.materials, m => m && m.id == stack.Id);
                rows.Add(
                    new ResultRow(
                        material && material.icon ? material.icon.texture : SignalSkin.Icon(stack.Id),
                        material ? material.displayName : stack.Id,
                        "×" + stack.Quantity
                    )
                );
            }
            foreach (string recipeId in grant.Loot.Recipes)
            {
                var recipe = System.Array.Find(catalog.recipes, r => r && r.id == recipeId);
                string made =
                    !recipe ? recipeId
                    : recipe.resultSpell ? recipe.resultSpell.displayName
                    : recipe.resultItem ? recipe.resultItem.displayName
                    : recipe.displayName;
                rows.Add(
                    new ResultRow(
                        recipe && recipe.icon ? recipe.icon.texture : null,
                        string.Format(catalog.text.result.recipe, made),
                        catalog.text.result.newlyLearned,
                        true
                    )
                );
            }
        }
    }
}
