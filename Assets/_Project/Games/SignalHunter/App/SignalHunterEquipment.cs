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
            notice=result switch
            {
                EquipStatus.Completed=>itemId==null?"장착 해제":"장착 완료",
                EquipStatus.NoChange=>"이미 적용된 상태예요",
                EquipStatus.NotOwned=>"소지하지 않은 장비예요",
                EquipStatus.StorageUnavailable=>"저장 복구 대기 중",
                EquipStatus.SaveFailed=>"저장 실패 · 장착 상태는 바뀌지 않았어요",
                _=>"장착할 수 없어요"
            };
            return result;
        }
        void DrawEquipment(float x,float y,float width,float height)
        {
            var data=Progress.Player.Data;
            var rules=EquippedPlayerRules(session.settings.playerBattle);
            CozyGui.Text(new Rect(x,y,width,35),$"체력 {rules.health} · 받는 피해 감소 {rules.damageReductionPercent:0.#}%",CozyGui.HintSize,CozyGui.Ink);
            var slots=catalog.equipmentSlots.Select(s=>s.id).Union(data.inventory.equipped.Select(e=>e.slotId)).ToArray();
            var owned=catalog.items.Where(i=>i.kind==ItemKind.Equipment&&(data.inventory.items.Find(s=>s.id==i.id)?.quantity??0)>0).ToArray();
            float contentHeight=slots.Length*75+owned.Length*115+45;
            listScroll=GUI.BeginScrollView(new Rect(x,y+45,width,Mathf.Max(100,height-120)),listScroll,new Rect(0,0,width-25,contentHeight));
            float row=0;
            bool canChange=Progress.CanWrite&&!Progress.HasUnsaved;
            foreach(var slot in slots)
            {
                string label=catalog.equipmentSlots.FirstOrDefault(s=>s.id==slot)?.displayName??slot;
                var equipped=data.inventory.equipped.Find(e=>e.slotId==slot);
                var item=equipped==null?null:catalog.items.FirstOrDefault(i=>i.id==equipped.itemId);
                CozyGui.Text(new Rect(0,row,width-140,65),label+" · "+(item?item.displayName:equipped?.itemId??"비어 있음"),CozyGui.HintSize,CozyGui.Ink,TextAnchor.MiddleLeft);
                if(equipped!=null&&CozyGui.Secondary(new Rect(width-130,row+8,100,50),"해제",canChange))Equip(slot,null);
                row+=75;
            }
            foreach(var item in owned)
            {
                bool equipped=data.inventory.equipped.Any(e=>e.itemId==item.id);
                string element=item.element?" · "+item.element.displayName:"";
                CozyGui.Text(new Rect(0,row,width-140,105),$"{item.displayName} · {data.inventory.items.Find(i=>i.id==item.id).quantity}\n체력 +{item.bonusHealth} · 피해 감소 {item.damageReductionPercent:0.#}%"+element,CozyGui.HintSize,CozyGui.Ink,TextAnchor.MiddleLeft);
                if(item.equipmentSlot&&catalog.equipmentSlots.Contains(item.equipmentSlot)
                    &&CozyGui.Secondary(new Rect(width-130,row+25,100,50),equipped?"장착 중":"장착",canChange&&!equipped))Equip(item.equipmentSlot.id,item.id);
                row+=115;
            }
            if(owned.Length==0)CozyGui.Text(new Rect(0,row,width-30,45),"소지한 장비가 없어요",CozyGui.HintSize,CozyGui.InkSoft);
            GUI.EndScrollView();
            CozyGui.Text(new Rect(x,y+height-65,width,60),notice,CozyGui.HintSize,CozyGui.InkSoft);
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
