using System;
using System.Linq;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;

namespace SignalHunter
{
    public sealed partial class SignalHunterApp
    {
        public PlayerBattleSettings EquippedPlayerRules(PlayerBattleSettings original)
        {
            if(VerificationMode)return original;
            long health=Progress.Player.Health;double reduction=original.damageReductionPercent;
            foreach(var equipped in Progress.Player.Data.inventory.equipped)
            {
                var item=catalog.EquippedItem(Progress.Player.Data.inventory,equipped.slotId);
                if(!item)continue;
                health=Math.Min(int.MaxValue,health+item.bonusHealth);reduction+=item.damageReductionPercent;
            }
            return new PlayerBattleSettings{health=(int)health,damageReductionPercent=(float)Math.Min(100,reduction),maximumCombo=original.maximumCombo,attackSeconds=original.attackSeconds};
        }
        public EquipStatus Equip(string slotId,string itemId)
        {
            if(VerificationMode||!session.Opening||session.Boss.Active||CurrentPage!=Page.Inventory||session.FlowHud.SettingsOpen||session.FlowHud.RecordsOpen)return EquipStatus.Unavailable;
            if(string.IsNullOrWhiteSpace(slotId))return EquipStatus.InvalidSlot;
            if(itemId!=null)
            {
                var slot=catalog.equipmentSlots.FirstOrDefault(s=>s&&s.id==slotId);
                if(!slot)return EquipStatus.InvalidSlot;
                var item=catalog.items.FirstOrDefault(i=>i&&i.id==itemId);
                if(!item||item.kind!=ItemKind.Equipment||item.equipmentSlot!=slot)return EquipStatus.InvalidItem;
            }
            var result=Progress.TryEquip(slotId,itemId);
            SignalAudio.Play(result==EquipStatus.Completed?"equip":"error");
            notice=result switch
            {
                EquipStatus.Completed=>itemId==null?"장착 해제":"장착 완료",
                EquipStatus.NoChange=>"이미 적용된 상태예요",
                EquipStatus.NotOwned=>"소지하지 않은 장비예요",
                EquipStatus.StorageUnavailable=>"저장 복구 대기 중",
                EquipStatus.SaveFailed=>"저장하지 못해 장착 상태는 바뀌지 않았어요",
                _=>"장착할 수 없어요"
            };
            return result;
        }
        void DrawEquipment(float x,float y,float width,float height)
        {
            var data=Progress.Player.Data;
            var rules=EquippedPlayerRules(session.settings.playerBattle);
            bool canChange=Progress.CanWrite&&!Progress.HasUnsaved;
            // Worn slots on top, the owned gear below; a tap opens the item with its stats and the equip action.
            SignalSkin.Text(new Rect(x,y,width,30),$"체력 {rules.health}",18,false,TextAnchor.MiddleLeft,true);
            SignalSkin.Text(new Rect(x,y,width,30),$"받는 피해 -{rules.damageReductionPercent:0.#}%",18,false,TextAnchor.MiddleRight,true);
            var slots=catalog.equipmentSlots.Select(s=>s.id).Union(data.inventory.equipped.Select(e=>e.slotId)).ToArray();
            var owned=catalog.items.Where(i=>i.kind==ItemKind.Equipment&&(data.inventory.items.Find(s=>s.id==i.id)?.quantity??0)>0).ToArray();
            // The worn row lines up with the owned grid under it, with or without that grid's scrollbar gutter.
            const float gap=CellGap, listTop=62+ItemCell+38;
            // The line under the grid is only there while it has something to say.
            string message=canChange?notice:"저장 복구 대기 중에는 장비를 바꿀 수 없어요";float messageRoom=string.IsNullOrEmpty(message)?0:34;
            int cells=FillCells(owned.Length,height-listTop-messageRoom,ItemCell);
            float cell=CellWidth(width,height-listTop-messageRoom,cells,ItemCell);
            SignalSkin.Text(new Rect(x,y+36,width,24),"착용 중",15,true,TextAnchor.MiddleLeft);
            for(int i=0;i<slots.Length&&i<Columns;i++)
            {
                string slot=slots[i];string label=catalog.equipmentSlots.FirstOrDefault(s=>s.id==slot)?.displayName??slot;
                var equipped=data.inventory.equipped.Find(e=>e.slotId==slot);
                var item=equipped==null?null:catalog.items.FirstOrDefault(c=>c.id==equipped.itemId);
                var r=new Rect(x+i*(cell+gap),y+62,cell,ItemCell);
                if(Tile(r,item?item.displayName:label,sprite:item?item.icon:catalog.equipmentSlots.FirstOrDefault(s=>s.id==slot)?.icon,iconId:item?item.id:"slot_"+slot,glyph:item?Glyph(item.displayName):"+",glyphColor:new Color(.82f,.86f,.95f),badge:item?label:null,selected:item,dim:!item,clickable:equipped!=null))
                    detail=a=>GearDetail(a,item,equipped.itemId,slot,true);
            }
            SignalSkin.Text(new Rect(x,y+listTop-26,width,24),"가진 장비",15,true,TextAnchor.MiddleLeft);
            float below=Grid(x,y+listTop,width,height-listTop-messageRoom,cells,ItemCell,(i,r)=>
            {
                if(i>=owned.Length){SignalSkin.Slot(r);return;}
                var item=owned[i];bool worn=data.inventory.equipped.Any(e=>e.itemId==item.id);
                if(Tile(r,item.displayName,sprite:item.icon,iconId:item.id,glyph:Glyph(item.displayName),glyphColor:new Color(.82f,.86f,.95f),badge:worn?"착용":"×"+data.inventory.items.Find(s=>s.id==item.id).quantity,selected:worn))
                    detail=a=>GearDetail(a,item,item.id,item.equipmentSlot?item.equipmentSlot.id:null,worn);
            });
            if(messageRoom>0)SignalSkin.Text(new Rect(x,below+6,width,28),message,15,true,TextAnchor.MiddleCenter);
        }
        void GearDetail(Rect a,ItemDefinition item,string itemId,string slotId,bool worn)
        {
            bool canChange=Progress.CanWrite&&!Progress.HasUnsaved;
            string slotName=catalog.equipmentSlots.FirstOrDefault(s=>s.id==slotId)?.displayName??"슬롯 없음";
            DetailHeader(a,item?item.displayName:itemId,slotName,worn?"착용 중":null);
            if(item)
            {
                ElementBadge(new Rect(a.x,a.y+86,96,32),item.element);
                SignalSkin.Text(new Rect(a.x,a.y+132,a.width,90),$"체력 +{item.bonusHealth}\n받는 피해 -{item.damageReductionPercent:0.#}%",20,false,TextAnchor.UpperLeft,true);
                if(!string.IsNullOrEmpty(item.description))SignalSkin.Text(new Rect(a.x,a.y+210,a.width,120),item.description,17,true);
            }
            bool wearable=item&&item.equipmentSlot&&catalog.equipmentSlots.Contains(item.equipmentSlot);
            if(worn){if(SignalSkin.Button(new Rect(a.x,a.y+340,a.width,60),"해제",SignalSkin.Tone.Wood,canChange)){Equip(slotId,null);detail=null;}}
            else if(SignalSkin.Button(new Rect(a.x,a.y+340,a.width,60),wearable?"장착":"장착할 수 없어요",SignalSkin.Tone.Gold,canChange&&wearable)){Equip(slotId,itemId);detail=null;}
            SignalSkin.Text(new Rect(a.x,a.y+410,a.width,50),"전투가 시작될 때의 장비가 그 전투에 적용돼요.",15,true,TextAnchor.MiddleCenter);
        }
        string LootText(LootReward loot)
        {
            if(loot==null||loot.IsEmpty)return "";
            var lines=loot.Materials.Select(m=>$"{catalog.materials.FirstOrDefault(a=>a.id==m.Id)?.displayName??m.Id} ×{m.Quantity}")
                .Concat(loot.Recipes.Select(id=>(catalog.recipes.FirstOrDefault(r=>r.id==id)?.displayName??id)+" 획득"));
            return "\n"+string.Join("\n",lines);
        }
    }
}
