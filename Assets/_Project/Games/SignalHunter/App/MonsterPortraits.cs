using System.Collections.Generic;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The monsters' moving portraits for the codex, the detail popup and the list of boss stages: one per monster,
    /// made when first asked for and kept until the page is left.
    /// </summary>
    internal sealed class MonsterPortraits
    {
        readonly Transform parent;
        internal readonly Dictionary<string, MonsterPortrait> previews = new Dictionary<string, MonsterPortrait>();

        public MonsterPortraits(Transform parent) => this.parent = parent;

        /// <summary>The picture of that monster as it is this frame.</summary>
        public Texture Of(MonsterDefinition monster)
        {
            if (!previews.TryGetValue(monster.id, out var portrait))
            {
                var go = new GameObject("Codex portrait");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(0, -1000 - 100 * previews.Count, 0);
                portrait = go.AddComponent<MonsterPortrait>();
                portrait.Initialize(monster.Portrait, monster.portrait, false);
                portrait.Calm = true;
                previews.Add(monster.id, portrait);
            }
            return portrait.Use();
        }

        /// <summary>Takes every portrait away (the page that showed them was left).</summary>
        public void Clear()
        {
            foreach (var p in previews.Values)
                if (p)
                {
                    p.gameObject.SetActive(false);
                    Object.Destroy(p.gameObject);
                }
            previews.Clear();
        }
    }
}
