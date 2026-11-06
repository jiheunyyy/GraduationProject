using System;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace MoleHunt.Prototype
{
    [CreateAssetMenu(menuName="Mole Hunt/Items/Item")]
    public sealed class HuntItemAsset : ScriptableObject
    {
        public string id, displayName;
        [TextArea] public string description;
        public HuntItemEffect effect;
        [Min(.01f)] public float duration=1;
        public HuntItemDefinition Snapshot()
        {
            if(string.IsNullOrWhiteSpace(id)||string.IsNullOrWhiteSpace(displayName)||!(duration>0)||float.IsInfinity(duration)||!Enum.IsDefined(typeof(HuntItemEffect),effect))
                throw new InvalidOperationException(name+": 아이템 ID·이름·효과·시간을 확인하세요.");
            return new HuntItemDefinition(id,displayName,(description ?? "").Replace("{duration}",duration.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)),effect,duration);
        }
    }
}
