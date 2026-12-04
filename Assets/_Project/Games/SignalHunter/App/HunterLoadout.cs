using System.Linq;
using ArHunt;
using ArHunt.Core;

namespace SignalHunter
{
    /// <summary>
    /// What the hunter wears and takes along, changed from the menu's inventory: gear into a slot, a consumable
    /// into one of the hunt bag's places. Each change is saved at once and says what came of it in the menu's notice.
    /// </summary>
    internal sealed class HunterLoadout
    {
        readonly SignalHunterApp game;
        readonly HuntSession session;
        readonly MenuState menu;

        public HunterLoadout(SignalHunterApp game, MenuState menu)
        {
            this.game = game;
            session = game.session;
            this.menu = menu;
        }

        SignalHunterCatalog Catalog => game.catalog;
        SignalText Words => game.Words;
        ProgressStore Progress => game.Progress;

        // What the menu says after an equip or a carry: the same words for both, but for what was not owned.
        string EquipNotice(EquipStatus result, bool put, string notOwned) =>
            result switch
            {
                EquipStatus.Completed => put ? Words.equipment.equipped : Words.equipment.unequipped,
                EquipStatus.NoChange => Words.equipment.noChange,
                EquipStatus.NotOwned => notOwned,
                EquipStatus.Full => string.Format(Words.equipment.full, PlayerInventoryData.CarriedLimit),
                EquipStatus.StorageUnavailable => Words.common.storageWaiting,
                EquipStatus.SaveFailed => Words.equipment.saveFailed,
                _ => Words.equipment.cannotEquip,
            };

        public EquipStatus Equip(string slotId, string itemId)
        {
            if (
                !game.Saves
                || !session.Opening
                || session.Boss.Active
                || game.CurrentPage != SignalHunterApp.Page.Inventory
                || game.PopupOpen
            )
                return EquipStatus.Unavailable;
            if (string.IsNullOrWhiteSpace(slotId))
                return EquipStatus.InvalidSlot;
            if (itemId != null)
            {
                var slot = Catalog.equipmentSlots.FirstOrDefault(s => s && s.id == slotId);
                if (!slot)
                    return EquipStatus.InvalidSlot;
                var item = Catalog.Item(itemId);
                if (!item || item.kind != ItemKind.Equipment || item.equipmentSlot != slot)
                    return EquipStatus.InvalidItem;
            }
            var result = Progress.TryEquip(slotId, itemId);
            SignalAudio.Play(result == EquipStatus.Completed ? SignalSound.Equip : SignalSound.Error);
            menu.Notice = EquipNotice(result, itemId != null, Words.equipment.gearNotOwned);
            return result;
        }

        /// <summary>Takes a consumable along on hunts (up to four), or leaves it at home. In the menu's inventory only.</summary>
        public EquipStatus Carry(string itemId, bool carry)
        {
            if (
                !game.Saves
                || !session.Opening
                || session.Boss.Active
                || game.CurrentPage != SignalHunterApp.Page.Inventory
                || game.PopupOpen
            )
                return EquipStatus.Unavailable;
            var item = Catalog.Item(itemId);
            if (carry && (!item || item.kind != ItemKind.Consumable || !item.consumable))
                return EquipStatus.InvalidItem;
            var result = Progress.TryCarry(itemId, carry);
            SignalAudio.Play(result == EquipStatus.Completed ? SignalSound.Equip : SignalSound.Error);
            menu.Notice = EquipNotice(result, carry, Words.equipment.itemNotOwned);
            return result;
        }

        double retiredRetryAt;

        /// <summary>
        /// A save may still take along an item that an update removed from the game. It cannot be seen or used, so
        /// it must not hold one of the four places. Keep its stock and retry a failed save after a short delay.
        /// </summary>
        public void LeaveRetiredItems(double now)
        {
            if (!game.Saves || !Progress.CanSpend || now < retiredRetryAt)
                return;
            foreach (var id in Progress.Player.Data.inventory.carried)
            {
                if (Catalog.items.Any(i => i && i.id == id && i.kind == ItemKind.Consumable && i.consumable))
                    continue;
                if (Progress.TryCarry(id, false) == EquipStatus.SaveFailed)
                {
                    retiredRetryAt = now + 3;
                    return;
                }
            }
        }
    }
}
