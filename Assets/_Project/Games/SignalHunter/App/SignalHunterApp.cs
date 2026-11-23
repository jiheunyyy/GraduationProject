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
        public enum Page { Title, Home, Inventory, Codex, Crafting, Hunting, BossStages }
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
            SignalSkin.ApplyTypeface();
            InitializeProgress();
            SignalAudio.EffectVolume=catalog.effectVolume;SignalAudio.MusicVolume=catalog.musicVolume;
        }
        void Update()
        {
            TickProgress();
            // Menus have music; scanning, the hunt and battles do not (the player listens for the monster).
            SignalAudio.Music(session.Opening && !session.Boss.Active && !VerificationMode);
            if (session.Opening && !wasOpening && CurrentPage != Page.Title) { Navigate(afterOpening); afterOpening = Page.Home; }
            wasOpening = session.Opening;
        }
        void OnDestroy() { CozyGui.UseTypeface(null); StopProgress(); if (session && ReferenceEquals(session.FrontEnd, this)) session.FrontEnd = null; }
        public void Navigate(Page page) { ClearPreviews(); CurrentPage = page; tab = 0; listScroll=Vector2.zero; notice=""; detail=null; selectedEntry=null; sheetBottom=0; }
        public void Back() => Navigate(CurrentPage==Page.BossStages?Page.Hunting:Page.Home);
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
        public void DrawHome(float w, float h)
        {
            SignalSkin.Backdrop(w, h);
            CozyGui.BlockWorldInput(new Rect(0,0,w,h));
            float x=24, width=w-48, top=CozyGui.SafeTop+12, bottom=h-CozyGui.SafeBottom-12;
            if (CurrentPage == Page.Title)
            {
                SignalSkin.Banner(new Rect(x+100,h*.2f,width-200,60),"들어라!",28);
                SignalSkin.Panel(new Rect(x,h*.2f+72,width,132));
                SignalSkin.Text(new Rect(x,h*.2f+84,width,64),"AR 시그널 헌터",38,false,TextAnchor.MiddleCenter,true);
                SignalSkin.Text(new Rect(x,h*.2f+150,width,34),identity.englishTitle,18,true,TextAnchor.MiddleCenter);
                // Same place as the home screen's hunt button: the scenery stays open above it.
                if(SignalSkin.Button(new Rect(x,bottom-SignalSkin.MainHeight,width,SignalSkin.MainHeight),"시작",SignalSkin.Tone.Gold,true,28,CozyIcon.Play)) Navigate(Page.Home);
                return;
            }
            // Home, inventory, codex and crafting are the four places of the bottom bar. Hunting and the boss
            // stages are steps into a hunt: entered from home, left with "뒤로", and shown without the bar.
            int place=System.Array.IndexOf(BarPages,CurrentPage);
            if(place>=0)
            {
                float barTop=bottom-BarHeight;
                int picked=SignalSkin.NavBar(new Rect(-4,barTop-10,w+8,h-barTop+14),new Rect(x,barTop,width,BarHeight),BarLabels,BarIcons,place);
                if(picked>=0&&picked!=place){Navigate(BarPages[picked]);return;}
                bottom=barTop-22;
            }
            if(CurrentPage==Page.Home)
            {
                DrawStatus(x,top,width);
                SignalSkin.Banner(new Rect(x+40,top+146,width-80,56),identity.title,24);
                // The scenery stays open in the middle; the hunt is the one large button, within thumb reach.
                if(SignalSkin.IconButton(new Rect(x,bottom-SignalSkin.MainHeight,width,SignalSkin.MainHeight),"헌팅","menu_hunting",SignalSkin.Tone.Gold,true,30)) Navigate(Page.Hunting);
                return;
            }
            string title=CurrentPage==Page.Inventory?"인벤토리":CurrentPage==Page.Codex?"도감":CurrentPage==Page.Crafting?"제작대":CurrentPage==Page.BossStages?"보스전":"헌팅";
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
            if(CurrentPage==Page.Hunting)
            {
                // No sheet: the scenery stays open. What the two modes are sits under the title; the entries sit
                // at the bottom within thumb reach, like the home screen.
                var about=new Rect(x,body,width,88);SignalSkin.Panel(about);
                SignalSkin.Text(new Rect(about.x+22,about.y+16,about.width-44,56),"바닥을 스캔해 몬스터를 몰아 잡는 탐험과,\n단계별 보스에 도전하는 보스전이 있어요.",17,true);
                const float gap=12, entry=SignalSkin.MainHeight;
                float bossY=bottom-entry, exploreY=bossY-gap-entry, chargeY=exploreY-gap-ChargeLine;
                if(!string.IsNullOrEmpty(notice))
                {
                    var warning=new Rect(x,chargeY-gap-72,width,72);SignalSkin.Panel(warning);
                    SignalSkin.Text(new Rect(warning.x+22,warning.y+8,warning.width-44,52),notice,17,false,TextAnchor.MiddleCenter);
                }
                DrawChargeLine(x,chargeY,width);
                if(SignalSkin.Button(new Rect(x,exploreY,width,entry),catalog.chargesEnabled?"탐험 · AP 1":"탐험",SignalSkin.Tone.Gold,true,28,CozyIcon.Floor)) BeginExploration();
                if(SignalSkin.Button(new Rect(x,bossY,width,entry),"보스전",SignalSkin.Tone.Red,true,28,CozyIcon.Target))Navigate(Page.BossStages);
                return;
            }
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
        /// <summary>Top status: level and experience, charges, gold, settings.</summary>
        void DrawStatus(float x,float y,float width)
        {
            var p=Progress.Player;var d=p.Data;
            SignalSkin.Panel(new Rect(x,y,width,134),dark:true);
            CozyGui.Title(new Rect(x+20,y+14,110,36),$"Lv.{p.Level}",26,SignalSkin.Gold,TextAnchor.MiddleLeft,true);
            float barX=x+124, barW=width-124-78;
            SignalSkin.Bar(new Rect(barX,y+20,barW,26),p.AtMaxLevel?1:p.ExperienceIntoLevel/(float)Mathf.Max(1,p.ExperienceToNextLevel),SignalSkin.Experience,
                p.AtMaxLevel?"최대 레벨":$"경험치 {p.ExperienceIntoLevel} / {p.ExperienceToNextLevel}");
            if(SignalSkin.Button(new Rect(x+width-64,y+12,48,46),"",SignalSkin.Tone.Grey,true,18,CozyIcon.Gear)) session.FlowHud.OpenSettings();
            float third=(width-40-16)/3, cy=y+72;
            SignalSkin.Chip(new Rect(x+20,cy,third,40),"AP",ChargeText(d.explorationCharges));
            SignalSkin.Chip(new Rect(x+20+third+8,cy,third,40),"BP",ChargeText(d.bossCharges));
            SignalSkin.Chip(new Rect(x+20+2*(third+8),cy,third,40),"G",d.gold.ToString("N0"));
            if(Progress.HasUnsaved||!Progress.CanWrite)CozyGui.Text(new Rect(x,y+138,width,24),"저장 대기 중",15,SignalSkin.Ink,TextAnchor.MiddleCenter);
        }
    }
}
