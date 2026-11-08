using MoleHunt.Prototype;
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
        public enum Page { Title, Home, Inventory, Codex, Crafting, Hunting }
        public Page CurrentPage { get; private set; } = Page.Title;
        int tab;
        bool wasOpening;

        void Awake()
        {
            if (!session) session = GetComponent<PrototypeBootstrap>();
            if (!identity) throw new System.InvalidOperationException("Signal Hunter identity is required.");
            identity.Validate();
            session.gameIdentity = identity;
            session.FrontEnd = this;
            InitializeProgress();
        }
        void Update()
        {
            TickProgress();
            if (session.Opening && !wasOpening && CurrentPage != Page.Title) Navigate(Page.Home);
            wasOpening = session.Opening;
        }
        void OnDestroy() { StopProgress(); if (session && ReferenceEquals(session.FrontEnd, this)) session.FrontEnd = null; }
        public void Navigate(Page page) { ClearPreviews(); CurrentPage = page; tab = 0; listScroll=Vector2.zero; notice=""; }
        public void BeginExploration()
        {
            if (!session.Opening || session.FlowHud.SettingsOpen || session.FlowHud.RecordsOpen) return;
            Progress.Player.Data.explorationCharges.Refresh(Now);
            if(!VerificationMode&&catalog.chargesEnabled&&Progress.Player.Data.explorationCharges.current==0){notice="탐험 횟수가 부족해요";return;}
            session.FlowHud.StartGame();
        }
        public void BeginBoss()
        {
            if (!session.Opening || session.FlowHud.SettingsOpen || session.FlowHud.RecordsOpen) return;
            BeginStage(1);
        }
        public void DrawHome(float w, float h)
        {
            CozyGui.Box(new Rect(-20,-20,w+40,h+40),CozyGui.Cream);
            CozyGui.BlockWorldInput(new Rect(0,0,w,h));
            float x=30, width=w-60, top=CozyGui.SafeTop+20;
            if (CurrentPage == Page.Title)
            {
                CozyGui.Title(new Rect(x,h*.22f,width,110),identity.title,36,CozyGui.Ink,TextAnchor.MiddleCenter,true);
                CozyGui.Text(new Rect(x,h*.22f+120,width,60),identity.englishTitle,20,CozyGui.InkSoft,TextAnchor.MiddleCenter);
                if(CozyGui.Primary(new Rect(x,h*.65f,width,CozyGui.Action),"시작")) Navigate(Page.Home);
                return;
            }
            if(CurrentPage==Page.Home)
            {
                CozyGui.Title(new Rect(x,top,width-70,85),identity.title,28,CozyGui.Ink,TextAnchor.MiddleLeft,true);
                if(CozyGui.Secondary(new Rect(w-100,top,70,55),"설정")) session.FlowHud.OpenSettings();
                CozyGui.Text(new Rect(x,top+95,width,70),ProgressText(),CozyGui.HintSize,CozyGui.InkSoft,TextAnchor.MiddleCenter);
                string[] labels={"인벤토리","도감","제작대","헌팅"};
                Page[] pages={Page.Inventory,Page.Codex,Page.Crafting,Page.Hunting};
                float y=top+175, gap=16, row=Mathf.Min(90,(h-y-CozyGui.SafeBottom-3*gap)/4);
                for(int i=0;i<labels.Length;i++)
                    if(CozyGui.Primary(new Rect(x,y+i*(row+gap),width,row),labels[i])) Navigate(pages[i]);
                return;
            }
            if(CozyGui.Secondary(new Rect(x,top,90,50),"뒤로")) { Navigate(Page.Home); return; }
            string title=CurrentPage==Page.Inventory?"인벤토리":CurrentPage==Page.Codex?"도감":CurrentPage==Page.Crafting?"제작대":"헌팅";
            CozyGui.Title(new Rect(x+110,top,width-110,50),title,30);
            float body=top+90;
            if(CurrentPage==Page.Hunting)
            {
                if(CozyGui.Primary(new Rect(x,body,width,75),"탐험")) BeginExploration();
                for(int i=0;i<catalog.bosses.Length;i++)
                {var stage=catalog.bosses[i];bool open=stage.stage<=Progress.Player.Data.bossStagesCleared+1;
                    if(CozyGui.Secondary(new Rect(x,body+95+i*70,width,60),open?$"보스 {stage.stage}단계 · {stage.displayName}":$"보스 {stage.stage}단계 · 잠김",open))BeginStage(stage.stage);}
                CozyGui.Text(new Rect(x,body+105+catalog.bosses.Length*70,width,55),notice,CozyGui.HintSize,CozyGui.InkSoft);
                return;
            }
            string[] tabs=CurrentPage==Page.Inventory?new[]{"재료","아이템","장비"}:CurrentPage==Page.Codex?new[]{"몬스터","보스","마법"}:new[]{"아이템","장비","마법"};
            float tw=(width-16)/3;
            for(int i=0;i<tabs.Length;i++)
                if(CozyGui.Secondary(new Rect(x+i*(tw+8),body,tw,55),tabs[i],tab!=i)){ClearPreviews();tab=i;listScroll=Vector2.zero;}
            DrawCatalogPage(x,body+80,width,h-body-120);
        }
    }
}
