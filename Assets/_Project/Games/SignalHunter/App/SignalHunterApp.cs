using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
using MoleHunt.Shared;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>Signal Hunter's product flow. Hunt, AR and combat are supplied by the existing session host.</summary>
    [DefaultExecutionOrder(-250)]
    [RequireComponent(typeof(PrototypeBootstrap))]
    public sealed partial class SignalHunterApp : MonoBehaviour, IGameFrontEnd
    {
        public PrototypeBootstrap session;
        public GameIdentity identity;
        public enum Page { Title, Home, Inventory, Codex, Crafting, BossStages }
        public Page CurrentPage { get; private set; } = Page.Title;
        /// <summary>The hunt target asset the catalog falls back to; verification restores the session to it.</summary>
        public MonsterDefinition FallbackMonster { get; private set; }
        int tab;
        bool wasOpening;
        // Where returning to the opening lands: the stage list after a boss fight, otherwise home.
        Page afterOpening = Page.Home;

        void Awake()
        {
            if (!session) session = GetComponent<PrototypeBootstrap>();
            if (!identity) throw new System.InvalidOperationException("Signal Hunter identity is required.");
            identity.Validate();
            session.gameIdentity = identity;
            session.FrontEnd = this;
            gameObject.AddComponent<SignalAudio>();
            SignalSkin.Apply();
            InitializeProgress();
            SignalAudio.EffectVolume=catalog.effectVolume;SignalAudio.MusicVolume=catalog.musicVolume;
        }
        void Update()
        {
            TickProgress();
            // Development aid on a PC: F9 unlocks everything on this save (see UnlockEverythingForTesting).
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            if(keyboard!=null&&keyboard.f9Key.wasPressedThisFrame&&session.Opening&&CurrentPage!=Page.Title){notice=UnlockEverythingForTesting();SignalAudio.Play("levelup");}
            SignalAudio.Music(VerificationMode ? null : MusicFor(session));
            if (session.Opening && !wasOpening && CurrentPage != Page.Title) { Navigate(afterOpening); afterOpening = Page.Home; }
            wasOpening = session.Opening;
        }
        /// <summary>
        /// The menus, a captured monster's battle and a boss stage each have a music set; a battle draws one track of
        /// its set at random. Scanning and the hunt have none (the player listens for the monster), and a decided
        /// battle goes quiet for its win or lose jingle.
        /// </summary>
        public static string MusicFor(PrototypeBootstrap session)
        {
            var battle = session.Boss;
            if (battle.Active)
                return battle.Battle != null && battle.Battle.Phase is BattlePhase.Won or BattlePhase.Lost ? null
                    : battle.Captured ? SignalAudio.BattleMusic : SignalAudio.BossMusic;
            return session.Opening ? SignalAudio.MenuMusic : null;
        }
        void OnDestroy() { SignalSkin.Remove(); StopProgress(); if (session && ReferenceEquals(session.FrontEnd, this)) session.FrontEnd = null; }
        public void Navigate(Page page) { ClearPreviews(); CurrentPage = page; HuntMenuOpen = false; tab = 0; listScroll=Vector2.zero; notice=""; detail=null; selectedEntry=null; sheetBottom=0; }
        /// <summary>Home's hunt choice (탐험 / 토벌): a popup over the home screen, not a page of its own.</summary>
        public bool HuntMenuOpen { get; private set; }
        public void OpenHuntMenu() { if(CurrentPage==Page.Home){ HuntMenuOpen=true; notice=""; } }
        public void CloseHuntMenu() { HuntMenuOpen=false; notice=""; }
        /// <summary>Back to home. The boss stages were reached through the hunt choice, so that is where "뒤로" lands.</summary>
        public void Back() { bool fromStages=CurrentPage==Page.BossStages; Navigate(Page.Home); HuntMenuOpen=fromStages; }
        public void BeginExploration()
        {
            if (!session.Opening || session.FlowHud.SettingsOpen || session.FlowHud.RecordsOpen) return;
            Progress.Player.Data.explorationCharges.Refresh(Now);
            if(!VerificationMode&&catalog.chargesEnabled&&Progress.Player.Data.explorationCharges.current==0){notice=ChargeHint(Progress.Player.Data.explorationCharges,"AP");return;}
            session.FlowHud.StartGame();
        }
        public void BeginBoss()
        {
            if (!session.Opening || session.FlowHud.SettingsOpen || session.FlowHud.RecordsOpen) return;
            BeginStage(1);
        }
        // The title screen has no button: the logo drops in over the scenery and a touch anywhere washes the
        // screen out to the home screen.
        const float TitleDrop=.55f, TitleWash=.22f;
        static readonly Color TitleOutline=new Color32(64,40,28,255), TitleWashColor=new Color32(255,246,224,255);
        float titleShown=-1, titleLeft=-1;
        /// <summary>Leaves the title screen for the home screen (what a touch on the title does).</summary>
        public void EnterFromTitle()
        {
            if(CurrentPage!=Page.Title||titleLeft>=0)return;
            titleLeft=Time.unscaledTime;SignalAudio.Play("confirm");
        }
        void DrawTitle(float w,float h,float top,float bottom)
        {
            float now=Time.unscaledTime;
            if(titleShown<0)titleShown=now;
            // Movement snaps to whole pixels of the pixel art (two screen units).
            float Snap(float value)=>Mathf.Round(value*.5f)*2;
            float age=now-titleShown, fall=1-Mathf.Clamp01(age/TitleDrop);
            // Drops from above the screen, overshoots a little and settles; afterwards it floats.
            float settle=age<TitleDrop?-fall*fall*h*.45f:Mathf.Sin(Mathf.Min(1,(age-TitleDrop)/.25f)*Mathf.PI)*10;
            float logo=Snap(top+h*.09f+settle+(age>TitleDrop+.25f?Mathf.Sin(now*1.6f)*4:0));
            SignalSkin.Banner(new Rect(w*.5f-120,logo,240,60),"들어라!",30);
            SignalSkin.Outlined(new Rect(0,logo+62,w,84),"AR 시그널 헌터",56,SignalSkin.Light,TitleOutline,3);
            SignalSkin.Outlined(new Rect(0,logo+146,w,30),identity.englishTitle,18,SignalSkin.Gold,TitleOutline,2);

            if(titleLeft<0&&age>TitleDrop&&Mathf.Repeat(now,1.1f)<.75f)
                SignalSkin.Outlined(new Rect(0,bottom-54,w,40),"화면을 터치하면 시작해요",24,SignalSkin.Light,TitleOutline,2);
            if(titleLeft<0){if(CozyGui.Clickable(new Rect(0,0,w,h),age>TitleDrop,out _))EnterFromTitle();}
            else if(now-titleLeft>=TitleWash){Navigate(Page.Home);}
        }
        /// <summary>The wash that carries the title screen into the home screen: up to full on the title, down again on home.</summary>
        void DrawTitleWash(float w,float h)
        {
            if(titleLeft<0||Event.current.type!=EventType.Repaint)return;
            float t=(Time.unscaledTime-titleLeft)/TitleWash;
            if(t>=2){titleLeft=-1;return;}
            var color=TitleWashColor;color.a=t<1?t:2-t;
            CozyGui.Box(new Rect(-20,-20,w+40,h+40),color,0);
        }
        public void DrawHome(float w, float h)
        {
            DrawPage(w,h);
            DrawTitleWash(w,h);
        }
        void DrawPage(float w, float h)
        {
            SignalSkin.Backdrop(w, h);
            CozyGui.BlockWorldInput(new Rect(0,0,w,h));
            float x=24, width=w-48, top=CozyGui.SafeTop+12, bottom=h-CozyGui.SafeBottom-12;
            if (CurrentPage == Page.Title)
            {
                DrawTitle(w,h,top,bottom);
                return;
            }
            // Home, inventory, codex and crafting are the four places of the bottom bar. The boss stages are a
            // step into a hunt: entered from home's hunt choice, left with "뒤로", and shown without the bar.
            int place=System.Array.IndexOf(BarPages,CurrentPage);
            // The hunt choice is a modal: everything of home under it is drawn but takes no input.
            bool inert=CozyGui.Inert;
            CozyGui.Inert=inert||HuntMenuOpen;
            if(place>=0)
            {
                float barTop=bottom-BarHeight;
                int picked=SignalSkin.NavBar(new Rect(-4,barTop-10,w+8,h-barTop+14),new Rect(x,barTop,width,BarHeight),BarLabels,BarIcons,place);
                if(picked>=0&&picked!=place){CozyGui.Inert=inert;Navigate(BarPages[picked]);return;}
                bottom=barTop-22;
            }
            if(CurrentPage==Page.Home)
            {
                // Top: who you are and what you can spend. Under it: how far along you are. The scenery stays open
                // in the middle, and the one large button within thumb reach opens the hunt choice in place.
                DrawStatus(x,top,width);
                DrawJournal(x,top+StatusHeight+10,width);
                CozyGui.Inert=inert;
                if(HuntMenuOpen)DrawHuntMenu(x,width,bottom,w,h);
                else if(SignalSkin.IconButton(new Rect(x,bottom-SignalSkin.MainHeight,width,SignalSkin.MainHeight),"헌팅","menu_hunting",SignalSkin.Tone.Gold,true,30)) OpenHuntMenu();
                return;
            }
            CozyGui.Inert=inert;
            string title=CurrentPage==Page.Inventory?"인벤토리":CurrentPage==Page.Codex?"도감":CurrentPage==Page.Crafting?"제작대":"토벌";
            // The title ribbon is a label, not the loudest thing on the page: one control tall, no wider than it needs.
            const float bar=SignalSkin.ControlHeight;
            if(place>=0)SignalSkin.Banner(new Rect(x+108,top,width-216,bar),title,24);
            else
            {
                if(SignalSkin.Button(new Rect(x,top,96,bar),"뒤로",SignalSkin.Tone.Grey,true,18,CozyIcon.Back)) { Back(); return; }
                // Centred on the screen like the ribbon of the tabbed pages, clear of the back button.
                SignalSkin.Banner(new Rect(x+108,top,width-216,bar),title,24);
            }
            float body=top+bar+14;
            // Folder tabs stand on the sheet's top edge: the unselected ones behind it, the selected one joined to it.
            const float tabHeight=46;
            float sheetTop=place>=0?body+tabHeight-2:body, full=bottom-sheetTop;
            // The sheet is only as tall as its content (measured by the last pass), so the scenery shows below a short list.
            var sheet=new Rect(x,sheetTop,width,sheetBottom>0?Mathf.Clamp(sheetBottom+22-sheetTop,140,full):full);
            var tabRow=new Rect(x+12,body,width-24,tabHeight);
            if(place>=0)DrawTabs(tabRow,false);
            SignalSkin.Panel(sheet);
            if(place>=0)DrawTabs(tabRow,true);
            contentBottom=0;
            DrawSheet(sheet);
            sheetBottom=contentBottom;
        }
        static readonly Page[] BarPages={Page.Home,Page.Inventory,Page.Codex,Page.Crafting};
        static readonly string[] BarLabels={"홈","인벤토리","도감","제작대"}, BarIcons={"menu_home","menu_inventory","menu_codex","menu_crafting"};
        const float BarHeight=88, ChargeLine=40;
        /// <summary>The page's categories as folder tabs. Drawn in two passes around the sheet: unselected first, the selected one last.</summary>
        void DrawTabs(Rect row,bool selected)
        {
            string[] tabs=CurrentPage==Page.Inventory?new[]{"재료","아이템","장비"}:CurrentPage==Page.Codex?new[]{"몬스터","보스","마법"}:new[]{"아이템","장비","마법"};
            const float gap=4;float tw=(row.width-gap*(tabs.Length-1))/tabs.Length;
            for(int i=0;i<tabs.Length;i++)
            {
                if((tab==i)!=selected)continue;
                if(SignalSkin.Tab(new Rect(row.x+i*(tw+gap),row.y,tw,row.height),tabs[i],selected)&&!selected)
                {ClearPreviews();tab=i;listScroll=Vector2.zero;notice="";selectedEntry=null;detail=null;selectedRecipe=null;return;}
            }
        }
        // Lowest point the current sheet page drew to, and that of the last finished pass (0: not measured yet).
        float contentBottom, sheetBottom;
        void Need(float y) => contentBottom=Mathf.Max(contentBottom,y);
        void DrawSheet(Rect sheet)
        {
            float ix=sheet.x+22, iw=sheet.width-44, iy=sheet.y+22, ih=sheet.height-44;
            if(CurrentPage==Page.BossStages)
            {
                DrawChargeLine(ix,iy,iw);
                float listTop=iy+ChargeLine+12, content=catalog.bosses.Length*112-12, room=ih-ChargeLine-12-(string.IsNullOrEmpty(notice)?0:68);
                bool scrolls=content>room+.5f;float listHeight=scrolls?Mathf.Max(80,room):content, cardWidth=scrolls?iw-25:iw;
                Need(listTop+content+(string.IsNullOrEmpty(notice)?0:68));
                listScroll=GUI.BeginScrollView(new Rect(ix,listTop,iw,listHeight),listScroll,new Rect(0,0,cardWidth,content));
                for(int i=0;i<catalog.bosses.Length;i++)
                {
                    var stage=catalog.bosses[i];int cleared=Progress.Player.Data.bossStagesCleared;bool open=stage.stage<=cleared+1;
                    var card=new Rect(0,i*112,cardWidth,100);
                    SignalSkin.Card(card,false,false);
                    SignalSkin.Text(new Rect(card.x+18,card.y+12,card.width-170,34),$"{stage.stage}단계 · {(open?stage.displayName:"???")}",21,false,TextAnchor.MiddleLeft,true);
                    string state=stage.stage<=cleared?"클리어":open?$"보상: 경험치 {stage.experienceReward} · {stage.goldReward:N0} G":$"{stage.stage-1}단계를 클리어하면 열려요";
                    SignalSkin.Text(new Rect(card.x+18,card.y+50,card.width-170,34),state,16,true,TextAnchor.MiddleLeft);
                    if(SignalSkin.Button(new Rect(card.xMax-146,card.y+22,130,56),open?(catalog.chargesEnabled?"도전 · BP 1":"도전"):"잠김",stage.stage<=cleared?SignalSkin.Tone.Wood:SignalSkin.Tone.Red,open,19))BeginStage(stage.stage);
                }
                GUI.EndScrollView();
                SignalSkin.Text(new Rect(ix,listTop+listHeight+8,iw,60),notice,17,true);
                return;
            }
            DrawCatalogPage(ix,iy,iw,ih);
        }
        string selectedEntry;
        static string ChargeText(ActionCharges c){long seconds=c.SecondsToNextCharge(Now);return $"{c.current}/{ActionCharges.Maximum}"+(seconds>0?$" · {(seconds+59)/60}분":"");}
        void DrawChargeLine(float x,float y,float width)
        {
            var d=Progress.Player.Data;float half=(width-10)/2;
            SignalSkin.Chip(new Rect(x,y,half,ChargeLine),"AP",ChargeText(d.explorationCharges));
            SignalSkin.Chip(new Rect(x+half+10,y,half,ChargeLine),"BP",ChargeText(d.bossCharges));
        }
        const float StatusHeight=134, JournalHeight=104;
        /// <summary>Top status: level and experience, charges, gold, settings.</summary>
        void DrawStatus(float x,float y,float width)
        {
            var p=Progress.Player;var d=p.Data;
            SignalSkin.Panel(new Rect(x,y,width,StatusHeight),dark:true);
            // One row on one centre line: level, experience, settings. The gear ends where the chips below end.
            const float row=44, gear=44;float rowY=y+14, right=x+width-20;
            CozyGui.Title(new Rect(x+20,rowY,96,row),$"Lv.{p.Level}",26,SignalSkin.Gold,TextAnchor.MiddleLeft,true);
            float barX=x+116, barW=right-gear-10-barX;
            SignalSkin.Bar(new Rect(barX,rowY+8,barW,row-16),p.AtMaxLevel?1:p.ExperienceIntoLevel/(float)Mathf.Max(1,p.ExperienceToNextLevel),SignalSkin.Experience,
                p.AtMaxLevel?"최대 레벨":$"경험치 {p.ExperienceIntoLevel} / {p.ExperienceToNextLevel}");
            // Settings is the gear itself, not a button with a gear on it.
            if(SignalSkin.BareIcon(new Rect(right-gear+8,rowY+7,30,30),CozyIcon.Gear,SignalSkin.Light)) session.FlowHud.OpenSettings();
            float third=(width-40-16)/3, cy=y+72;
            SignalSkin.Chip(new Rect(x+20,cy,third,40),"AP",ChargeText(d.explorationCharges));
            SignalSkin.Chip(new Rect(x+20+third+8,cy,third,40),"BP",ChargeText(d.bossCharges));
            SignalSkin.Chip(new Rect(x+20+2*(third+8),cy,third,40),"G",d.gold.ToString("N0"));
        }
        /// <summary>Home's progress card: how much of the codex is found and how many bosses are down.</summary>
        void DrawJournal(float x,float y,float width)
        {
            var d=Progress.Player.Data;
            int found=0;foreach(var m in catalog.monsters)if(d.codex.Exists(c=>c.monsterId==m.monster.id))found++;
            int cleared=Mathf.Min(d.bossStagesCleared,catalog.bosses.Length);
            SignalSkin.Panel(new Rect(x,y,width,JournalHeight));
            void Line(float ly,string icon,string label,int have,int all,Color fill)
            {
                SignalSkin.DrawIcon(new Rect(x+18,ly,32,32),SignalSkin.Icon(icon));
                SignalSkin.Text(new Rect(x+60,ly,70,32),label,18,false,TextAnchor.MiddleLeft,true);
                SignalSkin.Bar(new Rect(x+132,ly+3,width-152,26),all>0?have/(float)all:0,fill,$"{have} / {all}");
            }
            Line(y+14,"menu_codex","도감",found,catalog.monsters.Length,SignalSkin.Experience);
            Line(y+56,"action_boss","토벌",cleared,catalog.bosses.Length,SignalSkin.Gold);
            if(Progress.HasUnsaved||!Progress.CanWrite)SignalSkin.Outlined(new Rect(x,y+JournalHeight+4,width,24),"저장 대기 중",15,SignalSkin.Light,TitleOutline,1);
        }
        /// <summary>
        /// The hunt choice, opened in place over the home screen: 탐험 on the left, 토벌 on the right. The whole
        /// screen dims under it; the status panel stays where it is, so AP and BP are still read at the top.
        /// </summary>
        void DrawHuntMenu(float x,float width,float bottom,float w,float h)
        {
            bool warn=!string.IsNullOrEmpty(notice);
            const float pad=18, head=44, choice=148;
            float height=pad+head+10+choice+(warn?10+52:0)+pad;
            var panel=new Rect(x,bottom-height,width,height);
            if(Event.current.type==EventType.Repaint)CozyGui.Box(new Rect(-20,-20,w+40,h+40),new Color(.16f,.1f,.06f,.55f),0);
            SignalSkin.Panel(panel);
            SignalSkin.Text(new Rect(panel.x+pad,panel.y+pad,panel.width-pad*2,head),"어디로 갈까요?",22,false,TextAnchor.MiddleLeft,true);
            if(SignalSkin.Close(new Rect(panel.xMax-pad-30,panel.y+pad+8,26,26))){CloseHuntMenu();return;}
            float half=(panel.width-pad*2-12)/2, cy=panel.y+pad+head+10;
            bool Choice(float cx,string label,string icon,string cost,SignalSkin.Tone tone)
            {
                var rect=new Rect(cx,cy,half,choice);
                bool clicked=SignalSkin.Button(rect,"",tone);
                Color ink=tone==SignalSkin.Tone.Gold?SignalSkin.Ink:SignalSkin.Light;
                SignalSkin.DrawIcon(new Rect(rect.center.x-28,rect.y+12,56,56),SignalSkin.Icon(icon));
                CozyGui.Title(new Rect(rect.x,rect.y+68,rect.width,38),label,28,ink,TextAnchor.MiddleCenter,true);
                if(catalog.chargesEnabled)CozyGui.Text(new Rect(rect.x,rect.y+106,rect.width,26),cost,17,ink,TextAnchor.MiddleCenter,true);
                return clicked;
            }
            if(Choice(panel.x+pad,"탐험","action_explore","AP 1",SignalSkin.Tone.Gold)){BeginExploration();return;}
            if(Choice(panel.x+pad+half+12,"토벌","action_boss","BP 1",SignalSkin.Tone.Red)){Navigate(Page.BossStages);return;}
            if(warn)SignalSkin.Text(new Rect(panel.x+pad,cy+choice+10,panel.width-pad*2,52),notice,17,true,TextAnchor.MiddleCenter);
            // A touch on the dimmed screen closes the choice. Asked last: the buttons above have had their turn.
            if(CozyGui.Clickable(new Rect(0,0,w,h),true,out _)&&!panel.Contains(Event.current.mousePosition))CloseHuntMenu();
        }
    }
}
