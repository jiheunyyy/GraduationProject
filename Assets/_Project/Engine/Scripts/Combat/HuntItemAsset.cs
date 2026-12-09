using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [CreateAssetMenu(menuName = "AR Hunt/Items/Item")]
    public sealed class HuntItemAsset : ScriptableObject
    {
        public string id,
            displayName;

        [TextArea]
        public string description;
        public HuntItemEffect effect;

        [Min(.01f)]
        public float duration = 1;

        [Tooltip("How far the effect reaches, in metres. Used by Lure only; {range} in the description.")]
        [Min(0)]
        public float range;

        public HuntItemDefinition Snapshot()
        {
            if (
                string.IsNullOrWhiteSpace(id)
                || string.IsNullOrWhiteSpace(displayName)
                || !(duration > 0)
                || float.IsInfinity(duration)
                || !Enum.IsDefined(typeof(HuntItemEffect), effect)
                || (effect == HuntItemEffect.Lure && (!(range > 0) || float.IsInfinity(range)))
            )
                throw new InvalidOperationException(name + ": check the item's ID, name, effect, duration and range.");
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            return new HuntItemDefinition(
                id,
                displayName,
                (description ?? "")
                    .Replace("{duration}", duration.ToString("0.##", culture))
                    .Replace("{range}", range.ToString("0.##", culture)),
                effect,
                duration,
                range
            );
        }
    }
}
