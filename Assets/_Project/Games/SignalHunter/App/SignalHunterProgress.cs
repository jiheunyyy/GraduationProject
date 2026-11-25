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
            {"쓸 수 있는 아이템이 없어요","쓸 수 있는 아이템이 없어요.\n제작대에서 멈추기나 위치 공개를 만들 수 있어요."},
        };
        const string StorageHint="저장 복구 중이에요. 잠시 후 다시 시도해 주세요";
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
            session.HuntRetryText=()=>"다시 도전";
            session.BossRetryText=()=>"다시 도전";
            session.BossRestarted=id=>{if(catalog.chargesEnabled)Apply("bossSpend:"+id,ProgressEventKind.BossSpend);};
            session.CanStartHunt=round=>
            {Progress.Player.Data.explorationCharges.Refresh(Now);return VerificationMode||(Progress.CanSpend&&(!catalog.chargesEnabled||Progress.Player.Data.explorationCharges.current>0));};
            session.HuntStarted+=OnHuntStarted;
            session.ExperienceRewardReady+=OnRoundReward;
            session.CapturedBattleUnavailable+=OnCapturedBattleUnavailable;
            session.HuntInventorySource=()=>VerificationMode?null:HuntSupplies();
            session.HuntItemUsed+=OnHuntItemUsed;
            session.ExtraCredits="시그널 헌터 글꼴: Mushsooni - 물마루 (SIL OFL 1.1)\n배경: CraftPix.net - Simple Nature Pixel Background (OGA-BY 3.0, 세로 화면용으로 재배치)\nUI: Crusenho - Complete UI Essential Pack (CC BY 4.0, 색 변경, 확대)\n아이콘: Matt Firth (shikashipx) - Shikashi's Fantasy Icons Pack, game-icons.net 도안 기반 (CC BY 4.0, 일부 색 변경)\n효과음: Juhani Junkala - 512 Sound Effects (8-bit style) (CC0), Little Robot Sound Factory - 8-Bit Sound Effects Library (CC BY 3.0, 편집), FrogPog - Chiptune SFX Pack (CC0), Kenney - Interface Sounds (CC0)\n음악: Zane Little Music - Apple Cider, Juhani Junkala - Chiptune Adventures, Spring Spring - Great Boss, HydroGene - 8-bit Danger!! Strong Boss (CC0)\n마법 이펙트: nerijs - PVFX Foundry (CC0), ansimuz - Gothicvania Magic Pack 9 (CC0), CodeManu - Free Pixel Effects Pack (CC0)\n몬스터 모델: Moped - Crazy Critter Crate: Madcap, Swinecone, Deadweight, Rosehips (CC BY 4.0, 전시용 바닥 제거)\n보스 모델: xJiyu - Tree Monster, tranb95 - Oni Yokai, Golem Yokai (CC BY 4.0)";
            // This game's whole credits: its own lines first (it uses its own font, so the shared font line is left out),
            // then the shared lines for what it also ships (objects, the mole, hunt sounds, voice recognition).
            string shared=PrototypeFlowHud.ModelCredits;
            session.ProductCredits=session.ExtraCredits.Replace("시그널 헌터 글꼴:","글꼴:")+shared.Substring(shared.IndexOf('\n'));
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
        void Start()
        {
            session.Boss.Completed+=OnBattleCompleted;
            // On a PC the exploration shows the phone's screens too (the bare developer overlay is not this game's UI).
            if(session.hud)session.hud.PhonePreview=true;
        }
        /// <summary>
        /// Development aid: opens everything on this save, through the same paths the game uses - top level (all
        /// level spells), gold, every material and recipe, every boss stage and the whole codex. With
        /// <paramref name="craft"/> it also crafts every recipe once (consumables five times); without, the
        /// workbench is left to try by hand, crafted spells included. The save file is copied aside first (once).
        /// F9 on a PC opens without crafting, Shift+F9 with.
        /// </summary>
        public string UnlockEverythingForTesting(bool craft=true)
        {
            if(VerificationMode||!Progress.CanSpend)return "지금은 저장할 수 없어요";
            string backup=Progress.Path+".before-unlock";
            if(System.IO.File.Exists(Progress.Path)&&!System.IO.File.Exists(backup))System.IO.File.Copy(Progress.Path,backup);
            string run=Guid.NewGuid().ToString("N");
            var loot=new LootReward(catalog.materials.Where(m=>m).Select(m=>new LootStack(m.id,99)),catalog.recipes.Where(r=>r).Select(r=>r.id));
            Progress.Apply(new ProgressEvent("test-unlock:"+run,ProgressEventKind.Experience,catalog.levelThresholds[catalog.levelThresholds.Length-1],Now,null,99999,loot));
            int crafted=0;
            if(craft)foreach(var recipe in catalog.recipes.Where(r=>r))
                for(int n=0,times=recipe.resultSpell||recipe.resultItem&&recipe.resultItem.kind!=ItemKind.Consumable?1:5;n<times;n++)
                    if(Progress.TryCraft(recipe.CraftRules(),"test-unlock:"+run+":"+recipe.id+":"+n)==CraftStatus.Completed)crafted++;
            foreach(var stage in catalog.bosses)Progress.Apply(new ProgressEvent("bossStage:test-unlock:"+run+":"+stage.stage,ProgressEventKind.BossStage,stage.stage,Now));
            foreach(var entry in catalog.monsters)Progress.Apply(new ProgressEvent("seen:test-unlock:"+run+":"+entry.monster.id,ProgressEventKind.Seen,0,Now,entry.monster.id));
            var d=Progress.Player.Data;
            return $"Lv.{Progress.Player.Level}, {d.gold:N0} G, 재료 {d.inventory.materials.Count}종, 제작 {crafted}회, 제작법 {d.knownRecipeIds.Count}개, 보스 {d.bossStagesCleared}단계, 도감 {d.codex.Count}종";
        }
        string RewardText(string id)
        {
            if(!Progress.Results.TryGetValue(id,out var grant))return "";
            if(!grant.Changed)return "이미 지급된 보상";
            return $"경험치 +{grant.Experience}"+(grant.LeveledUp?$"\n레벨 업! Lv.{grant.LevelBefore} → Lv.{grant.LevelAfter}":"")+(id.StartsWith("battle:")?$"\n골드 +{grant.Gold:N0} G":"")+LootText(grant.Loot);
        }
        static string ChargeHint(ActionCharges charges,string label)
        {long seconds=charges.SecondsToNextCharge(Now);return $"{label}가 부족해요. {seconds/60:00}:{seconds%60:00} 뒤에 하나 충전돼요";}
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
        {if(VerificationMode)return default;var grant=Progress.Apply(new ProgressEvent(id,kind,value,Now,monster,gold,loot));NoteLevelUp(grant);return grant;}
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
            SignalAudio.Play(won?"win":"lose");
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
        // A tapped tile opens its detail in place of the grid; the X returns to the grid.
        Action<Rect> detail;
        const int Columns=4;
        // Item cells are about as tall as they are wide on a phone (a bag of square slots); portraits get a little more room.
        const float CellGap=8, ScrollGutter=25, ItemCell=108, PortraitCell=128;
        static float GridHeight(int count,float cellHeight)=>(count+Columns-1)/Columns*(cellHeight+CellGap)-CellGap;
        /// <summary>Cells of a bag that fills its room: what is owned, then empty slots down to the bottom of the sheet.</summary>
        static int FillCells(int count,float height,float cellHeight)
            =>Mathf.Max((count+Columns-1)/Columns,Mathf.FloorToInt((height+CellGap)/(cellHeight+CellGap)))*Columns;
        /// <summary>Cell width of a grid in the given room: full width while everything fits, a gutter for the scrollbar once it does not.</summary>
        static float CellWidth(float width,float height,int count,float cellHeight)
            =>(width-(GridHeight(count,cellHeight)>height+.5f?ScrollGutter:0)-CellGap*(Columns-1))/Columns;
        /// <summary>Four-column grid; scrolls only when it is taller than the room. Returns the y just below it.</summary>
        float Grid(float x,float y,float width,float height,int count,float cellHeight,Action<int,Rect> cell)
        {
            float content=GridHeight(count,cellHeight), w=CellWidth(width,height,count,cellHeight);bool scrolls=content>height+.5f;
            float shown=scrolls?Mathf.Max(100,height):content;
            listScroll=GUI.BeginScrollView(new Rect(x,y,width,shown),listScroll,new Rect(0,0,scrolls?width-ScrollGutter:width,content));
            for(int i=0;i<count;i++)cell(i,new Rect(i%Columns*(w+CellGap),i/Columns*(cellHeight+CellGap),w,cellHeight));
            GUI.EndScrollView();
            return y+shown;
        }
        /// <summary>One grid tile: picture area on top, caption below, optional corner badge. Returns true when tapped.</summary>
        // The icon is the sprite set on the content's own asset; iconId (a file of Resources/SignalIcons) is the fallback and names the fixed pictures (lock, empty slot).
        bool Tile(Rect r,string caption,Texture picture=null,bool silhouette=false,Sprite sprite=null,string iconId=null,string glyph=null,Color? glyphColor=null,string badge=null,Color? stripe=null,bool selected=false,bool dim=false,bool clickable=true)
        {
            bool clicked=SignalSkin.Card(r,selected,clickable);
            // Picture on top, caption under it, both clear of the card's bottom lip.
            // With an element stripe on top, the picture starts below it with a little air between the two.
            var art=stripe.HasValue?new Rect(r.x+8,r.y+20,r.width-16,r.height-58):new Rect(r.x+6,r.y+6,r.width-12,r.height-44);
            if(stripe.HasValue)CozyGui.Box(new Rect(r.x+8,r.y+8,r.width-16,6),stripe.Value,3);
            if(picture){var color=GUI.color;GUI.color=silhouette?Color.black:Color.white;GUI.DrawTexture(art,picture,ScaleMode.ScaleToFit,true);GUI.color=color;}
            else if(glyph!=null)
            {
                float s=Mathf.Min(art.width,art.height);var circle=new Rect(art.center.x-s/2,art.center.y-s/2,s,s);
                // Colour pixel icons stand on the card by themselves; the tinted disc only backs the letter fallback.
                var icon=sprite?sprite.texture:SignalSkin.Icon(iconId);
                if(icon)SignalSkin.DrawIcon(circle,icon,dim);
                else{CozyGui.Circle(circle,dim?new Color(.82f,.78f,.7f):glyphColor??SignalSkin.Gold);CozyGui.Title(circle,glyph,22,dim?SignalSkin.InkSoft:SignalSkin.Ink,TextAnchor.MiddleCenter,true);}
            }
            SignalSkin.Text(new Rect(r.x+4,r.yMax-38,r.width-8,26),caption,14,dim,TextAnchor.MiddleCenter,!dim);
            if(!string.IsNullOrEmpty(badge))
            {
                var b=new Rect(r.xMax-44,r.y+6,38,22);CozyGui.Box(b,SignalSkin.Track,8);CozyGui.Text(b,badge,14,SignalSkin.Light,TextAnchor.MiddleCenter,true);
            }
            return clicked;
        }
        static string Glyph(string name)=>string.IsNullOrEmpty(name)?"?":name.Substring(0,1);
        /// <summary>A detail's name, and one line of facts under it: against the left edge, the right edge and, with three, the middle.</summary>
        void DetailHeader(Rect area,string title,string subtitle=null,string right=null,string middle=null)
        {
            SignalSkin.Text(new Rect(area.x,area.y,area.width-110,40),title,26,false,TextAnchor.MiddleLeft,true);
            if(subtitle!=null)SignalSkin.Text(new Rect(area.x,area.y+40,area.width,28),subtitle,16,true,TextAnchor.MiddleLeft);
            if(middle!=null)SignalSkin.Text(new Rect(area.x,area.y+40,area.width,28),middle,16,true,TextAnchor.MiddleCenter);
            if(right!=null)SignalSkin.Text(new Rect(area.x,area.y+40,area.width,28),right,16,true,TextAnchor.MiddleRight);
            if(SignalSkin.Close(new Rect(area.xMax-32,area.y+6,26,26))){detail=null;notice="";}
        }
        void ElementBadge(Rect r,ElementDefinition element)
        {
            CozyGui.Box(r,element?element.color:new Color(.86f,.84f,.8f),8);
            CozyGui.Text(r,element?element.displayName:"무속성",15,SignalSkin.Ink,TextAnchor.MiddleCenter,true);
        }
        void DrawCatalogPage(float x,float y,float width,float height)
        {
            var data=Progress.Player.Data;var area=new Rect(x,y,width,height);
            if(CurrentPage==Page.Crafting){DrawCrafting(x,y,width,height);return;}
            if(detail!=null){detail(area);return;}
            if(CurrentPage==Page.Inventory&&tab==2){DrawEquipment(x,y,width,height);return;}
            if(CurrentPage==Page.Inventory)
            {
                // A bag of slots: owned stacks first, empty slots after, so it reads as a bag even when nearly empty.
                var owned=tab==0
                    ? data.inventory.materials.Select(m=>(id:m.id,icon:catalog.materials.FirstOrDefault(a=>a.id==m.id)?.icon,name:catalog.materials.FirstOrDefault(a=>a.id==m.id)?.displayName??m.id,count:m.quantity,
                        text:catalog.materials.FirstOrDefault(a=>a.id==m.id)?.description,use:"제작 재료예요. 몬스터를 토벌하면 얻어요.",color:new Color(.8f,.9f,.7f))).ToArray()
                    : catalog.items.Where(i=>i.kind==ItemKind.Consumable&&(data.inventory.items.Find(s=>s.id==i.id)?.quantity??0)>0)
                        .Select(i=>(id:i.id,icon:i.icon,name:i.displayName,count:data.inventory.items.Find(s=>s.id==i.id).quantity,
                            text:i.consumable?i.consumable.Snapshot().Description:i.description,use:"탐험 중 인벤토리에서 써요. 쓰면 1개가 줄어요.",color:new Color(.7f,.85f,.98f))).ToArray();
                float hint=owned.Length==0?48:0;
                int slots=FillCells(owned.Length,height-hint,ItemCell);
                float below=Grid(x,y,width,height-hint,slots,ItemCell,(i,r)=>
                {
                    if(i>=owned.Length){SignalSkin.Slot(r);return;}
                    var o=owned[i];
                    if(Tile(r,o.name,sprite:o.icon,iconId:o.id,glyph:Glyph(o.name),glyphColor:o.color,badge:"×"+o.count))
                        detail=a=>{DetailHeader(a,o.name,"보유 "+o.count+"개");SignalSkin.Text(new Rect(a.x,a.y+86,a.width,200),(string.IsNullOrEmpty(o.text)?"":o.text+"\n\n")+o.use,18);};
                });
                if(owned.Length==0)
                {
                    SignalSkin.Text(new Rect(x,below+8,width,40),tab==0?"아직 재료가 없어요. 몬스터를 토벌하면 얻어요.":"아직 아이템이 없어요. 제작대에서 만들 수 있어요.",16,true,TextAnchor.MiddleCenter);
                }
                return;
            }
            if(tab==0)
            {
                var monsters=catalog.monsters.OrderBy(m=>m.order).ToArray();
                int found=monsters.Count(m=>data.codex.Any(c=>c.monsterId==m.monster.id));
                SignalSkin.Text(new Rect(x,y,width,26),$"발견 {found} / {monsters.Length}",16,true,TextAnchor.MiddleLeft);
                Grid(x,y+32,width,height-32,monsters.Length,PortraitCell,(i,r)=>
                {
                    var m=monsters[i];var entry=data.codex.Find(c=>c.monsterId==m.monster.id);
                    if(Tile(r,entry==null?"???":m.monster.displayName,Preview(m.monster),entry==null,stripe:entry==null?(Color?)null:m.element?m.element.color:(Color?)null,dim:entry==null,clickable:entry!=null))
                        detail=a=>
                        {
                            DetailHeader(a,m.monster.displayName,$"발견 {entry.seen}",$"토벌 {entry.defeated}",$"포획 {entry.captured}");
                            GUI.DrawTexture(new Rect(a.x,a.y+84,170,170),Preview(m.monster),ScaleMode.ScaleToFit,true);
                            ElementBadge(new Rect(a.x+190,a.y+92,96,32),m.element);
                            SignalSkin.Text(new Rect(a.x+190,a.y+136,a.width-190,120),"선호 바닥\n"+string.Join(", ",m.preferredFloors.Select(FloorMaterials.Korean)),17);
                            string drops=string.Join(", ",m.drops.Select(d=>d.material.displayName).Concat(m.recipeDrops.Select(d=>d.recipe.displayName)));
                            SignalSkin.Text(new Rect(a.x,a.y+270,a.width,220),m.description+"\n\n드랍: "+(drops.Length>0?drops:"없음"),18);
                        };
                });
                return;
            }
            if(tab==1)
            {
                Grid(x,y,width,height,catalog.bosses.Length,PortraitCell,(i,r)=>
                {
                    var b=catalog.bosses[i];bool cleared=b.stage<=data.bossStagesCleared,next=b.stage==data.bossStagesCleared+1;
                    if(Tile(r,cleared||next?b.displayName:"???",Preview(b.boss),!cleared,badge:b.stage+"단계",stripe:cleared&&b.element?b.element.color:(Color?)null,dim:!cleared,clickable:cleared||next))
                        detail=a=>
                        {
                            DetailHeader(a,$"{b.stage}단계 {b.displayName}",cleared?"클리어":"도전 가능",cleared?null:"홈의 헌팅에서 토벌로 들어가요");
                            var color=GUI.color;GUI.color=cleared?Color.white:Color.black;GUI.DrawTexture(new Rect(a.x,a.y+84,170,170),Preview(b.boss),ScaleMode.ScaleToFit,true);GUI.color=color;
                            if(cleared)ElementBadge(new Rect(a.x+190,a.y+92,96,32),b.element);
                            SignalSkin.Text(new Rect(a.x+190,a.y+136,a.width-190,120),$"보상\n경험치 {b.experienceReward}\n골드 {b.goldReward:N0} G",17);
                            if(!string.IsNullOrEmpty(b.description))SignalSkin.Text(new Rect(a.x,a.y+270,a.width,200),b.description,18);
                        };
                });
                return;
            }
            var spells=session.settings.attackSpells.spells.OrderBy(s=>s.unlockLevel).ThenBy(s=>s.sequence.Length).ToArray();
            int usable=spells.Count(s=>s.Available(Progress.Player.Level,data.craftedSpellIds));
            SignalSkin.Text(new Rect(x,y,width,26),$"습득 {usable} / {spells.Length}",16,true,TextAnchor.MiddleLeft);
            Grid(x,y+32,width,height-32,spells.Length,ItemCell,(i,r)=>
            {
                var s=spells[i];bool available=s.Available(Progress.Player.Level,data.craftedSpellIds);
                var element=catalog.elements.FirstOrDefault(e=>e.id==s.elementId);var recipe=catalog.recipes.FirstOrDefault(c=>c.resultSpell==s);
                string locked=s.acquisitionMode==SpellAcquisition.Level?"Lv."+s.unlockLevel:"제작";
                // A spell shows its own picture; the stripe keeps its element readable at a glance.
                if(Tile(r,available?s.displayName:"???",sprite:available?s.icon:null,iconId:available?(element?"element_"+element.id:"element_none"):"lock",glyph:available?s.sequence.Length.ToString():"?",glyphColor:element?element.color:new Color(.9f,.88f,.82f),badge:available?null:locked,stripe:available&&element?element.color:(Color?)null,dim:!available))
                    detail=a=>
                    {
                        DetailHeader(a,available?s.displayName:"???",available?"습득한 마법":"아직 쓸 수 없는 마법");
                        if(available)
                        {
                            ElementBadge(new Rect(a.x,a.y+86,96,32),element);
                            SignalSkin.Text(new Rect(a.x+110,a.y+86,a.width-110,32),"기본 피해 "+s.damage,19,false,TextAnchor.MiddleLeft,true);
                            SignalSkin.Text(new Rect(a.x,a.y+136,a.width,30),"손동작",16,true);
                            DrawSigns(new Rect(a.x,a.y+164,a.width,44),s.sequence,24,false);
                            if(!string.IsNullOrEmpty(s.description))SignalSkin.Text(new Rect(a.x,a.y+224,a.width,200),s.description,18);
                        }
                        else SignalSkin.Text(new Rect(a.x,a.y+90,a.width,160),s.acquisitionMode==SpellAcquisition.Level?$"레벨 {s.unlockLevel}이 되면 자동으로 배워요.":recipe&&data.knownRecipeIds.Contains(recipe.id)?"제작법을 갖고 있어요. 제작대에서 만들면 영구히 배워요.":RecipeSource(recipe)+" 제작대에서 만들면 영구히 배워요.",18);
                    };
            });
        }
        /// <summary>Where a recipe is learnt, as a sentence for the codex: the first boss stage that drops it, else the first monster.</summary>
        string RecipeSource(RecipeDefinition recipe)
        {
            var stage=recipe?catalog.bosses.FirstOrDefault(b=>b.recipeDrops.Any(d=>d.recipe==recipe)):null;
            if(stage!=null)return $"제작법은 토벌 {stage.stage}단계에서 얻어요.";
            var entry=recipe?catalog.monsters.FirstOrDefault(m=>m.recipeDrops.Any(d=>d.recipe==recipe)):null;
            return entry!=null?$"제작법은 {entry.monster.displayName} 토벌에서 얻어요.":"제작법은 몬스터 토벌에서 얻어요.";
        }
        public string CraftGoldText(RecipeDefinition recipe)
            => $"골드 {Progress.Player.Data.gold:N0} / {recipe.goldCost:N0} G"+(recipe.CanAffordGold(Progress.Player.Data.gold)?"":" 부족");
    }
}

