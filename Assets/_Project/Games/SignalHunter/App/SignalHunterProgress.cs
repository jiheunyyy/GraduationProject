using System;
using System.Linq;
using System.Collections.Generic;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using UnityEngine;
namespace SignalHunter
{
    public sealed partial class SignalHunterApp
    {
        public SignalHunterCatalog catalog;
        public ProgressStore Progress {get;private set;}
        public bool VerificationMode {get;set;}
        float retryAt;Vector2 listScroll;
        string notice="";
        RecipeDefinition selectedRecipe;
        // The hunt reward of a captured round waits for its battle: only a won battle makes the hunt a success.
        string pendingRoundId,pendingRoundMonster;int pendingRoundExperience;
        // In this game the word that startles a monster is a spell the hunter shouts.
        static readonly Dictionary<string,string> wording=new Dictionary<string,string>
        {
            {"말해 보세요","주문을 외쳐 보세요"},
            {"음성을 입력받고 있어요","주문을 듣고 있어요"},
            {"알아듣지 못했어요. 등록할 말을 다시 말해 주세요.","주문이 잘 안 들렸어요. 다시 외쳐 주세요."},
            {"놀래킬 말을 한 번 말해 주세요.","몬스터를 놀라게 할 주문을 외쳐 주세요."},
            {"몰이에 사용할 말을 등록해요.","몬스터를 놀라게 할 주문을 만들어요."},
            {"단어 칸을 누르면 다시 시험해요","주문 칸을 누르면 다시 시험해요"},
            {"단어 칸을 누르면 5초 동안 시험해요","주문 칸을 누르면 5초 동안 시험해요"},
            {"쓸 수 있는 아이템이 없어요","쓸 수 있는 아이템이 없어요.\n제작대에서 멈추기·위치 공개를 만들 수 있어요."},
        };
        const string StorageHint="저장 복구 대기 · 잠시 후 다시 시도";
        readonly Dictionary<string,MolePortrait> previews=new Dictionary<string,MolePortrait>();
        void ClearPreviews(){foreach(var p in previews.Values)if(p){p.gameObject.SetActive(false);Destroy(p.gameObject);}previews.Clear();}
        Texture Preview(MonsterDefinition monster)
        {
            if(!previews.TryGetValue(monster.id,out var portrait))
            {var go=new GameObject("Codex portrait");go.transform.SetParent(transform,false);go.transform.position=new Vector3(0,-1000-100*previews.Count,0);portrait=go.AddComponent<MolePortrait>();portrait.Initialize(monster.Portrait,monster.portrait,false);portrait.Calm=true;previews.Add(monster.id,portrait);}
            return portrait.Use();
        }
        static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        void InitializeProgress()
        {
            if(!catalog)throw new InvalidOperationException("Signal Hunter catalog required");
            catalog.Validate(session.settings);
            foreach(var warning in catalog.ValidationWarnings())Debug.LogWarning(warning,catalog);
            Progress=new ProgressStore(identity.StorageDirectory,catalog.levelThresholds,catalog.baseHealth,catalog.healthPerLevel);
            var fallback=session.settings.huntTarget;FallbackMonster=fallback;
            session.SelectMonster=(grid,seed)=>VerificationMode?null:catalog.Select(grid,seed,fallback);
            session.PlayerRules=EquippedPlayerRules;
            session.BattleDrops=(monster,stage)=>VerificationMode?LootTable.Empty:catalog.DropsFor(monster.id,stage);
            session.BattleElementRules=(monster,stage)=>VerificationMode?BattleElements.Neutral:catalog.BattleElementsFor(monster.id,stage,Progress.Player.Data.inventory);
            session.SpellAvailable=spell=>VerificationMode || spell.Available(Progress.Player.Level,Progress.Player.Data.craftedSpellIds);
            session.BattleResultText=id=>RewardText("battle:"+id);
            session.HuntResultText=id=>RewardText("round:"+id);
            // Spending is locked while the save cannot be written (unreadable, future version, pending writes):
            // a fresh in-memory profile would otherwise hand out the full budget again (see ProgressStore.CanSpend).
            session.CanRetryBoss=()=>{Progress.Player.Data.bossCharges.Refresh(Now);return VerificationMode||(Progress.CanSpend&&(!catalog.chargesEnabled||Progress.Player.Data.bossCharges.current>0));};
            session.BossRetryHint=()=>!Progress.CanSpend?StorageHint:ChargeHint(Progress.Player.Data.bossCharges,"BP");
            session.HuntRetryHint=()=>!Progress.CanSpend?StorageHint:ChargeHint(Progress.Player.Data.explorationCharges,"AP");
            session.HuntRetryText=()=>catalog.chargesEnabled?"다시 도전 · AP 1":"다시 도전";
            session.BossRetryText=()=>catalog.chargesEnabled?"다시 도전 · BP 1":"다시 도전";
            session.BossRestarted=id=>{if(catalog.chargesEnabled)Apply("bossSpend:"+id,ProgressEventKind.BossSpend);};
            session.CanStartHunt=round=>
            {Progress.Player.Data.explorationCharges.Refresh(Now);return VerificationMode||(Progress.CanSpend&&(!catalog.chargesEnabled||Progress.Player.Data.explorationCharges.current>0));};
            session.HuntStarted+=OnHuntStarted;
            session.ExperienceRewardReady+=OnRoundReward;
            session.CapturedBattleUnavailable+=OnCapturedBattleUnavailable;
            session.HuntInventorySource=()=>VerificationMode?null:HuntSupplies();
            session.HuntItemUsed+=OnHuntItemUsed;
            session.Wording=text=>wording.TryGetValue(text,out var replaced)?replaced:null;
            EnsureStartingRecipes();
        }
        /// <summary>The hunt's inventory is the player's own: every owned consumable with a hunt effect, at its
        /// owned quantity. Materials and equipment are not usable in a hunt and are not listed.</summary>
        public HuntInventory HuntSupplies()
        {
            var owned=Progress.Player.Data.inventory.items;
            var usable=catalog.items.Where(i=>i&&i.kind==ItemKind.Consumable&&i.consumable&&(owned.Find(s=>s.id==i.id)?.quantity??0)>0).ToArray();
            var inventory=new HuntInventory(usable.Select(i=>{var d=i.consumable.Snapshot();return new HuntItemDefinition(i.id,i.displayName,d.Description,d.Effect,d.Duration);}));
            foreach(var item in usable)inventory.Add(item.id,owned.Find(s=>s.id==item.id).quantity);
            return inventory;
        }
        // Used means spent, whatever the hunt's outcome. Saved through the reward path (queued and retried on failure).
        void OnHuntItemUsed(HuntRound round,string itemId)
            =>Apply("use:"+round.RoundId+":"+Guid.NewGuid().ToString("N"),ProgressEventKind.ItemUse,0,itemId);
        /// <summary>Starting recipes are known without a save write; they are persisted with the next ordinary save.
        /// Called again after recovery replaces the player model.</summary>
        void EnsureStartingRecipes()
        {
            var known=Progress.Player.Data.knownRecipeIds;
            foreach(var recipe in catalog.startingRecipes)if(recipe&&!known.Contains(recipe.id))known.Add(recipe.id);
        }
        void Start(){session.Boss.Completed+=OnBattleCompleted;}
        string RewardText(string id)
        {
            if(!Progress.Results.TryGetValue(id,out var grant))return "";
            if(!grant.Changed)return "이미 지급된 보상";
            return $"경험치 +{grant.Experience}"+(grant.LeveledUp?$" · 레벨 업! Lv.{grant.LevelBefore} → Lv.{grant.LevelAfter}":"")+(id.StartsWith("battle:")?$"\n골드 +{grant.Gold:N0} G":"")+LootText(grant.Loot);
        }
        static string ChargeHint(ActionCharges charges,string label)
            => $"{label} 부족 · {(charges.SecondsToNextCharge(Now)+59)/60}분 후 충전";
        void TickProgress()
        {
            if(Progress==null||VerificationMode)return;
            EnsureStartingRecipes();
            if(Time.unscaledTime>=retryAt){retryAt=Time.unscaledTime+2;Progress.Retry();}
        }
        void OnApplicationPause(bool pause){if(pause&&!VerificationMode)Progress?.Retry();}
        void StopProgress()
        {
            ClearPreviews();
            if(!VerificationMode)Progress?.Retry();
            if(session){session.HuntStarted-=OnHuntStarted;session.ExperienceRewardReady-=OnRoundReward;session.CapturedBattleUnavailable-=OnCapturedBattleUnavailable;session.HuntItemUsed-=OnHuntItemUsed;if(session.Boss)session.Boss.Completed-=OnBattleCompleted;}
        }
        ExperienceGrant Apply(string id,ProgressEventKind kind,int value=0,string monster=null,int gold=0,LootReward loot=null)
        {if(VerificationMode)return default;return Progress.Apply(new ProgressEvent(id,kind,value,Now,monster,gold,loot));}
        void OnHuntStarted(HuntRound round)
        {
            // The result screens that showed the previous round's rewards are gone.
            if(!VerificationMode)Progress.ForgetResults("round:","battle:");
            pendingRoundId=null;
            if(catalog.chargesEnabled)Apply("spend:"+round.RoundId,ProgressEventKind.ExplorationSpend);
            Apply("seen:"+round.RoundId,ProgressEventKind.Seen,0,session.ActiveHuntMonster.id);
        }
        void OnRoundReward(string id,int xp)
        {
            // A failed hunt is no reward event at all. A capture only becomes a success once its battle is won,
            // so the hunt reward waits for the battle result (or for the battle turning out to be unavailable).
            if(session.Round.Phase!=RoundPhase.Won){pendingRoundId=null;return;}
            pendingRoundId=id;pendingRoundExperience=xp;pendingRoundMonster=session.ActiveHuntMonster.id;
        }
        void GrantPendingRound()
        {
            if(pendingRoundId==null)return;
            Apply("round:"+pendingRoundId,ProgressEventKind.Experience,pendingRoundExperience);
            Apply("captured:"+pendingRoundId,ProgressEventKind.Captured,0,pendingRoundMonster);
            pendingRoundId=null;
        }
        /// <summary>The captured battle could not start (invalid combat data): the hunt itself still counts.</summary>
        void OnCapturedBattleUnavailable(string roundId){if(pendingRoundId==roundId)GrantPendingRound();}
        void OnBattleCompleted(BattleCompletion c)
        {
            bool won=c.outcome==EncounterOutcome.Won;
            if(c.mode==EncounterMode.Captured)
            {
                bool matches=pendingRoundId!=null&&pendingRoundId==c.sourceRoundId;
                if(won)
                {
                    if(matches)GrantPendingRound();
                    Apply("battle:"+c.encounterId,ProgressEventKind.Experience,c.experience,gold:c.gold,loot:c.loot);
                    Apply("defeated:"+c.encounterId,ProgressEventKind.Defeated,0,c.monsterId);
                }
                // Lost or abandoned: the whole hunt failed. No reward event, no permanent ID, nothing to display.
                if(matches)pendingRoundId=null;
                return;
            }
            if(!won)return;
            if(c.bossStage>0)Apply("bossStage:"+c.encounterId,ProgressEventKind.BossStage,c.bossStage);
            Apply("battle:"+c.encounterId,ProgressEventKind.Experience,c.experience,gold:c.gold,loot:c.loot);
        }
        public bool BeginStage(int stage)
        {
            if(!session.Opening || session.FlowHud.SettingsOpen || session.FlowHud.RecordsOpen || session.Boss.Active || stage<1||stage>catalog.bosses.Length)return false;
            if(!VerificationMode&&stage>Progress.Player.Data.bossStagesCleared+1)return false;
            if(!VerificationMode&&!Progress.CanSpend){notice=StorageHint;return false;}
            var charges=Progress.Player.Data.bossCharges;charges.Refresh(Now);
            if(!VerificationMode&&catalog.chargesEnabled&&charges.current==0){notice=ChargeHint(charges,"BP");return false;}
            var selected=catalog.bosses[stage-1];
            if(!VerificationMode)Progress.ForgetResults("battle:");
            session.Boss.BeginStage(selected.boss,selected.stage,selected.experienceReward,selected.goldReward);
            if(session.Boss.Active)afterOpening=Page.BossStages;
            if(session.Boss.Active&&catalog.chargesEnabled)Apply("bossSpend:"+session.Boss.Encounter.Id,ProgressEventKind.BossSpend);
            return session.Boss.Active;
        }
        string ProgressText()
        {
            var p=Progress.Player;var d=p.Data;
            string Charges(ActionCharges c){long seconds=c.SecondsToNextCharge(Now);return $"{c.current}/{ActionCharges.Maximum}"+(seconds>0?$" ({(seconds+59)/60}분)":"");}
            return $"Lv.{p.Level} · "+(p.AtMaxLevel?"최대 레벨":$"경험치 {p.ExperienceIntoLevel} / {p.ExperienceToNextLevel}")+"\nAP "+Charges(d.explorationCharges)+" · BP "+Charges(d.bossCharges)+$"\n골드 {d.gold:N0} G"+(Progress.HasUnsaved||!Progress.CanWrite?" · 저장 대기":"");
        }
        void DrawCatalogPage(float x,float y,float width,float height)
        {
            var rows=new List<string>();var data=Progress.Player.Data;
            var portraits=new List<MonsterDefinition>();var silhouettes=new List<bool>();var rowElements=new List<ElementDefinition>();
            if(CurrentPage==Page.Crafting)
            {
                DrawCrafting(x,y,width,height);return;
            }
            if(CurrentPage==Page.Inventory)
            {
                if(tab==2){DrawEquipment(x,y,width,height);return;}
                if(tab==0)rows.AddRange(data.inventory.materials.Select(m=>(catalog.materials.FirstOrDefault(a=>a.id==m.id)?.displayName??m.id)+$" · {m.quantity}"));
                else rows.AddRange(catalog.items.Where(i=>i.kind==(tab==1?ItemKind.Consumable:ItemKind.Equipment))
                    .Select(i=>new{item=i,count=data.inventory.items.Find(s=>s.id==i.id)?.quantity??0}).Where(i=>i.count>0).Select(i=>i.item.displayName+$" · {i.count}"));
                if(rows.Count==0)rows.Add("소지품이 없어요");
            }
            else if(tab==0)
                foreach(var m in catalog.monsters.OrderBy(m=>m.order))
                {
                    var entry=data.codex.Find(c=>c.monsterId==m.monster.id);
                    portraits.Add(m.monster);silhouettes.Add(entry==null);
                    rowElements.Add(entry==null?null:m.element);
                    rows.Add(entry==null?"???":$"{m.monster.displayName} · {(m.element?m.element.displayName:"무속성")}\n발견 {entry.seen} · 포획 {entry.captured} · 토벌 {entry.defeated}\n{m.description}\n선호 바닥: {string.Join(", ",m.preferredFloors.Select(FloorMaterials.Korean))}\n드랍 재료·레시피: {string.Join(", ",m.drops.Select(d=>d.material.displayName).Concat(m.recipeDrops.Select(r=>r.recipe.displayName)))}");
                }
            else if(tab==1){rows.AddRange(catalog.bosses.Select(b=>b.stage<=data.bossStagesCleared?$"{b.stage}단계 {b.displayName} · 클리어\n경험치 {b.experienceReward} · 골드 {b.goldReward:N0} G":b.stage==data.bossStagesCleared+1?$"{b.stage}단계 · 도전 가능":$"{b.stage}단계 · 잠김"));foreach(var b in catalog.bosses){portraits.Add(b.boss);silhouettes.Add(b.stage>data.bossStagesCleared);}}
            else foreach(var s in session.settings.attackSpells.spells.OrderBy(s=>s.unlockLevel))
            {
                bool available=s.Available(Progress.Player.Level,data.craftedSpellIds);
                var recipe=catalog.recipes.FirstOrDefault(r=>r.resultSpell==s);
                var element=catalog.elements.FirstOrDefault(e=>e.id==s.elementId);
                rowElements.Add(available?element:null);
                string state=available?string.Join(" → ",s.sequence.Select(AttackSpellCatalog.SignName))+$"\n{(element?element.displayName:"무속성")} · 기본 피해 {s.damage} · 습득":s.acquisitionMode==SpellAcquisition.Level?$"Lv.{s.unlockLevel} 자동 해금":recipe&&data.knownRecipeIds.Contains(recipe.id)?"제작 필요":"레시피 미획득";
                rows.Add(s.displayName+"\n"+state);
            }
            float rowHeight=CurrentPage==Page.Codex&&tab==0?220:110;
            listScroll=GUI.BeginScrollView(new Rect(x,y,width,Mathf.Max(100,height)),listScroll,new Rect(0,0,width-25,rows.Count*rowHeight));
            for(int i=0;i<rows.Count;i++)
            {bool portrait=i<portraits.Count;var element=i<rowElements.Count?rowElements[i]:null;
                if(element)CozyGui.Box(new Rect(0,i*rowHeight+8,5,rowHeight-26),element.color);
                CozyGui.Text(new Rect(12,i*rowHeight,width-(portrait?142:42),rowHeight-10),rows[i],CozyGui.HintSize,CozyGui.Ink,TextAnchor.MiddleLeft);
                if(portrait){var color=GUI.color;GUI.color=silhouettes[i]?Color.black:Color.white;GUI.DrawTexture(new Rect(width-125,i*rowHeight,95,95),Preview(portraits[i]),ScaleMode.ScaleToFit,true);GUI.color=color;}}
            GUI.EndScrollView();
        }
        public string CraftGoldText(RecipeDefinition recipe)
            => $"골드 {Progress.Player.Data.gold:N0} / {recipe.goldCost:N0} G"+(recipe.CanAffordGold(Progress.Player.Data.gold)?"":" · 부족");
    }
}

