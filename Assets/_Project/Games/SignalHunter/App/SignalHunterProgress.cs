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
            Progress=new ProgressStore(identity.StorageDirectory,catalog.levelThresholds,catalog.baseHealth,catalog.healthPerLevel);
            var fallback=session.settings.huntTarget;
            session.SelectMonster=(grid,seed)=>VerificationMode?null:catalog.Select(grid,seed,fallback);
            session.PlayerRules=original=>VerificationMode?original:new PlayerBattleSettings{health=Progress.Player.Health,maximumCombo=original.maximumCombo,attackSeconds=original.attackSeconds};
            session.SpellAvailable=spell=>VerificationMode || spell.Available(Progress.Player.Level,Progress.Player.Data.craftedSpellIds);
            session.BattleResultText=id=>Progress.Results.TryGetValue("battle:"+id,out var g)?$"경험치 +{g.Experience}"+(g.LeveledUp?$" · 레벨 업! Lv.{g.LevelBefore} → Lv.{g.LevelAfter}":""):"";
            session.HuntResultText=id=>Progress.Results.TryGetValue("round:"+id,out var g)?$"경험치 +{g.Experience}"+(g.LeveledUp?$" · 레벨 업! Lv.{g.LevelBefore} → Lv.{g.LevelAfter}":""):"";
            session.CanRetryBoss=()=>{Progress.Player.Data.bossCharges.Refresh(Now);return VerificationMode||!catalog.chargesEnabled||Progress.Player.Data.bossCharges.current>0;};
            session.BossRestarted=id=>{if(catalog.chargesEnabled)Apply("bossSpend:"+id,ProgressEventKind.BossSpend);};
            session.CanStartHunt=round=>
            {Progress.Player.Data.explorationCharges.Refresh(Now);return VerificationMode||!catalog.chargesEnabled||Progress.Player.Data.explorationCharges.current>0;};
            session.HuntStarted+=OnHuntStarted;
            session.ExperienceRewardReady+=OnRoundReward;
        }
        void Start(){session.Boss.Completed+=OnBattleCompleted;}
        void TickProgress()
        {
            if(Progress==null||VerificationMode)return;
            if(Time.unscaledTime>=retryAt){retryAt=Time.unscaledTime+2;Progress.Retry();}
        }
        void OnApplicationPause(bool pause){if(pause&&!VerificationMode)Progress?.Retry();}
        void StopProgress()
        {
            ClearPreviews();
            if(!VerificationMode)Progress?.Retry();
            if(session){session.HuntStarted-=OnHuntStarted;session.ExperienceRewardReady-=OnRoundReward;if(session.Boss)session.Boss.Completed-=OnBattleCompleted;}
        }
        ExperienceGrant Apply(string id,ProgressEventKind kind,int value=0,string monster=null)
        {if(VerificationMode)return default;return Progress.Apply(new ProgressEvent(id,kind,value,Now,monster));}
        void OnHuntStarted(HuntRound round)
        {
            if(catalog.chargesEnabled)Apply("spend:"+round.RoundId,ProgressEventKind.ExplorationSpend);
            Apply("seen:"+round.RoundId,ProgressEventKind.Seen,0,session.ActiveHuntMonster.id);
        }
        void OnRoundReward(string id,int xp)
        {
            Apply("round:"+id,ProgressEventKind.Experience,xp);
            if(session.Round.Phase==RoundPhase.Won)Apply("captured:"+id,ProgressEventKind.Captured,0,session.ActiveHuntMonster.id);
        }
        void OnBattleCompleted(BattleCompletion c)
        {
            int xp=c.experience;
            if(c.mode==EncounterMode.Boss && c.outcome==EncounterOutcome.Won && c.bossStage>0)
                Apply("bossStage:"+c.encounterId,ProgressEventKind.BossStage,c.bossStage);
            var grant=Apply("battle:"+c.encounterId,ProgressEventKind.Experience,xp);
            if(c.mode==EncounterMode.Captured&&c.outcome==EncounterOutcome.Won)Apply("defeated:"+c.encounterId,ProgressEventKind.Defeated,0,c.monsterId);
            notice=$"경험치 +{grant.Experience}"+(grant.LeveledUp?$" · 레벨 업! Lv.{grant.LevelBefore} → Lv.{grant.LevelAfter}":"");
        }
        public bool BeginStage(int stage)
        {
            if(!session.Opening || session.Boss.Active || stage<1||stage>catalog.bosses.Length)return false;
            if(!VerificationMode&&stage>Progress.Player.Data.bossStagesCleared+1)return false;
            var charges=Progress.Player.Data.bossCharges;charges.Refresh(Now);
            if(!VerificationMode&&catalog.chargesEnabled&&charges.current==0){notice="보스 도전 횟수가 부족해요";return false;}
            var selected=catalog.bosses[stage-1];
            session.Boss.BeginStage(selected.boss,selected.stage,selected.experienceReward);
            if(session.Boss.Active&&catalog.chargesEnabled)Apply("bossSpend:"+session.Boss.Encounter.Id,ProgressEventKind.BossSpend);
            return session.Boss.Active;
        }
        string ProgressText()
        {
            var p=Progress.Player;var d=p.Data;
            string Charges(ActionCharges c){long seconds=c.SecondsToNextCharge(Now);return $"{c.current}/5"+(seconds>0?$" ({(seconds+59)/60}분)":"");}
            return $"Lv.{p.Level} · "+(p.AtMaxLevel?"최대 레벨":$"경험치 {p.ExperienceIntoLevel} / {p.ExperienceToNextLevel}")+"\n탐험 "+Charges(d.explorationCharges)+" · 보스 "+Charges(d.bossCharges)+(Progress.HasUnsaved||!Progress.CanWrite?" · 저장 대기":"");
        }
        void DrawCatalogPage(float x,float y,float width,float height)
        {
            var rows=new List<string>();var data=Progress.Player.Data;
            var portraits=new List<MonsterDefinition>();var silhouettes=new List<bool>();
            if(CurrentPage==Page.Crafting)
            {
                var available=catalog.recipes.Where(r=>data.knownRecipeIds.Contains(r.id)&&(tab==2?r.resultSpell!=null:r.resultItem&&r.resultItem.kind==(tab==0?ItemKind.Consumable:ItemKind.Equipment))).ToArray();
                if(selectedRecipe&&!available.Contains(selectedRecipe))selectedRecipe=null;
                string detail=selectedRecipe?selectedRecipe.displayName+"\n"+string.Join(" · ",selectedRecipe.ingredients.Select(i=>$"{i.material.displayName} 0/{i.amount}")):"목록에서 제작법을 선택하세요";
                CozyGui.Text(new Rect(x,y,width,95),detail,CozyGui.HintSize,CozyGui.Ink);
                CozyGui.Secondary(new Rect(x,y+100,width,50),"제작 기능 준비 중",false);
                listScroll=GUI.BeginScrollView(new Rect(x,y+165,width,Mathf.Max(80,height-165)),listScroll,new Rect(0,0,width-25,Mathf.Max(60,available.Length*65)));
                for(int i=0;i<available.Length;i++)if(CozyGui.Secondary(new Rect(0,i*65,width-30,55),available[i].displayName))selectedRecipe=available[i];
                if(available.Length==0)CozyGui.Text(new Rect(0,0,width-30,55),"획득한 레시피가 없어요",CozyGui.HintSize,CozyGui.InkSoft);
                GUI.EndScrollView();return;
            }
            if(CurrentPage==Page.Inventory)
            {
                rows.Add("획득 기능 준비 중");
                if(tab==0)rows.AddRange(catalog.materials.Select(m=>m.displayName+" · 0"));
                else rows.AddRange(catalog.items.Where(i=>i.kind==(tab==1?ItemKind.Consumable:ItemKind.Equipment)).Select(i=>i.displayName+" · 0"));
                if(tab==2)rows.Add("장착 슬롯 · 준비 중");
            }
            else if(tab==0)
                foreach(var m in catalog.monsters.OrderBy(m=>m.order))
                {
                    var entry=data.codex.Find(c=>c.monsterId==m.monster.id);
                    portraits.Add(m.monster);silhouettes.Add(entry==null);
                    rows.Add(entry==null?"???":$"{m.monster.displayName} · {(m.element?m.element.displayName:"무속성")}\n발견 {entry.seen} · 포획 {entry.captured} · 토벌 {entry.defeated}\n{m.description}\n선호 바닥: {string.Join(", ",m.preferredFloors.Select(FloorMaterials.Korean))}\n관련 재료·레시피 (준비 중): {string.Join(", ",m.drops.Select(d=>d.material.displayName).Concat(m.recipeDrops.Select(r=>r.recipe.displayName)))}");
                }
            else if(tab==1){rows.AddRange(catalog.bosses.Select(b=>b.stage<=data.bossStagesCleared?$"{b.stage}단계 {b.displayName} · 클리어 · 경험치 {b.experienceReward}":b.stage==data.bossStagesCleared+1?$"{b.stage}단계 · 도전 가능":$"{b.stage}단계 · 잠김"));foreach(var b in catalog.bosses){portraits.Add(b.boss);silhouettes.Add(b.stage>data.bossStagesCleared);}}
            else foreach(var s in session.settings.attackSpells.spells.OrderBy(s=>s.unlockLevel))
            {
                bool available=s.Available(Progress.Player.Level,data.craftedSpellIds);
                var recipe=catalog.recipes.FirstOrDefault(r=>r.resultSpell==s);
                var element=catalog.elements.FirstOrDefault(e=>e.id==s.elementId);
                string state=available?string.Join(" → ",s.sequence.Select(AttackSpellCatalog.SignName))+$"\n{(element?element.displayName:"무속성")} · 기본 피해 {s.damage} · 습득":s.acquisitionMode==SpellAcquisition.Level?$"Lv.{s.unlockLevel} 자동 해금":recipe&&data.knownRecipeIds.Contains(recipe.id)?"제작 필요":"레시피 미획득";
                rows.Add(s.displayName+"\n"+state);
            }
            float rowHeight=CurrentPage==Page.Codex&&tab==0?220:110;
            listScroll=GUI.BeginScrollView(new Rect(x,y,width,Mathf.Max(100,height)),listScroll,new Rect(0,0,width-25,rows.Count*rowHeight));
            for(int i=0;i<rows.Count;i++)
            {bool portrait=i<portraits.Count;CozyGui.Text(new Rect(0,i*rowHeight,width-(portrait?130:30),rowHeight-10),rows[i],CozyGui.HintSize,CozyGui.Ink,TextAnchor.MiddleLeft);
                if(portrait){var color=GUI.color;GUI.color=silhouettes[i]?Color.black:Color.white;GUI.DrawTexture(new Rect(width-125,i*rowHeight,95,95),Preview(portraits[i]),ScaleMode.ScaleToFit,true);GUI.color=color;}}
            GUI.EndScrollView();
        }
    }
}

