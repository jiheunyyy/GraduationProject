using System;
using System.Collections.Generic;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    [Serializable]
    public sealed class ItemSupply
    {
        public HuntItemAsset item;

        [Min(0)]
        public int count;
    }

    [CreateAssetMenu(menuName = "AR Hunt/Items/Loadout")]
    public sealed class ItemLoadout : ScriptableObject
    {
        public ItemSupply[] supplies = Array.Empty<ItemSupply>();

        public HuntInventory CreateInventory()
        {
            var definitions = new List<HuntItemDefinition>();
            var ids = new HashSet<string>();
            foreach (var supply in supplies)
            {
                if (supply == null || !supply.item || supply.count < 0)
                    throw new InvalidOperationException(name + ": 지급 목록을 확인하세요.");
                var item = supply.item.Snapshot();
                if (!ids.Add(item.Id))
                    throw new InvalidOperationException("중복 아이템 ID: " + item.Id);
                definitions.Add(item);
            }
            var inventory = new HuntInventory(definitions);
            foreach (var supply in supplies)
                if (supply.count > 0)
                    inventory.Add(supply.item.id, supply.count);
            return inventory;
        }
    }
}
