using System.Linq;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace MoleHunt.Prototype
{
    public sealed class BossBattleController : MonoBehaviour
    {
        readonly System.Collections.Generic.HashSet<string> capturedRounds=new System.Collections.Generic.HashSet<string>();
        PrototypeBootstrap app;
        BossMoleView boss;
        public MonsterEncounter Encounter { get; private set; }
        MonsterDefinition monster => Encounter?.Monster;
        public bool Captured => Encounter?.Mode==EncounterMode.Captured;
        public event System.Action<BattleCompletion> Completed;
        public BattleCompletion LastResult { get; private set; }
        readonly BattleHud hud = new BattleHud();
        SpellEffects effects;
        BattleEnvironmentScope environment;
        public string MonsterName => monster ? monster.displayName : "";
        bool paused, focused=true;
        float defenceYaw;
        public string ComboText => Battle == null ? "" : string.Join(" → ",Battle.Combo.Select(s=>s==HandSign.Rock ? "주먹" : AttackSpellCatalog.SignName(s)));
        public bool Active { get; private set; }
        public BossBattle Battle { get; private set; }
        public Camera Camera => app.Desktop ? app.desktopInput.playerCamera : app.arInput.playerCamera;
        public bool Tracking => app.Desktop || ARSession.state==ARSessionState.SessionTracking;
        public bool Available => Active && boss && Tracking && !paused && focused && !app.Pauses.SuspendedExcept(PauseReason.Battle);
        public BossPart AimPart { get; private set; }
        public DodgeDirection PlayerDirection => BossBattle.Direction(Mathf.DeltaAngle(defenceYaw,Camera.transform.eulerAngles.y),Battle?.DodgeAngle ?? 15);
        public void Initialize(PrototypeBootstrap owner)
        { app=owner; effects=new SpellEffects(gameObject); app.HandForeground.GestureRecognized+=OnGesture; }
        void OnGesture(HandSign sign) => Recognize(sign);
        public void Recognize(HandSign sign)
        {
            if(!Available || Battle.Phase!=BattlePhase.PlayerTurn || sign==HandSign.None) return;
            Battle.Add(sign);
        }
        public void ResetCombo() { if(!Available || Battle.Phase!=BattlePhase.PlayerTurn) return; Battle.ClearCombo(); app.HandForeground.ResetGestureInput(); }
        BossBattle CreateBattle(MonsterDefinition definition,EncounterMode mode,string roundId=null)
        {
            if(!app.settings.attackSpells)throw new System.InvalidOperationException("Attack Spell Database를 지정하세요.");
            definition.BuildRules(app.settings.playerBattle,mode==EncounterMode.Captured);
            var catalog=app.settings.attackSpells.BuildCatalog(app.settings.playerBattle.maximumCombo);
            var next=new MonsterEncounter(definition,mode,roundId);
            var battle=new BossBattle(next.Monster.BuildRules(app.settings.playerBattle,mode==EncounterMode.Captured),System.Environment.TickCount,catalog);
            Encounter?.Dispose();Encounter=next;LastResult=null;
            return battle;
        }
        public void Begin()
        {
            if(Active || !app.Opening)return;
            Begin(app.settings.testBoss,EncounterMode.Boss,null);
        }
        public bool BeginCaptured(MonsterDefinition captured,string roundId)
        {
            if(Active || capturedRounds.Contains(roundId) || app.Round==null || app.Round.Phase!=RoundPhase.Won || app.Round.RoundId!=roundId)return false;
            Begin(captured,EncounterMode.Captured,roundId);capturedRounds.Add(roundId);return true;
        }
        void Begin(MonsterDefinition definition,EncounterMode mode,string roundId)
        {
            Battle=CreateBattle(definition,mode,roundId);Active=true;
            if(mode==EncounterMode.Boss)app.BeginScanning();
            environment = new BattleEnvironmentScope(app, Camera);
            app.HandForeground.ResetGestureInput();app.UpdateHudVisibility();
            if(app.Desktop){app.desktopInput.ReleasePointer();Spawn();}
        }
        void PublishResult(EncounterOutcome outcome)
        {
            if(Encounter==null || !Encounter.Complete(outcome))return;
            LastResult=new BattleCompletion(Encounter);
            try{Completed?.Invoke(LastResult);}catch(System.Exception error){Debug.LogException(error);}
        }
        void Spawn()
        {
            if(boss || !Tracking) return;

            Vector3 forward=Vector3.ProjectOnPlane(Camera.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.5f) forward=Vector3.forward;
            var position=Camera.transform.position+forward*monster.combatProfile.spawnDistance;
            // Test arena needs no floor scan. Feet are placed at the configured eye-height offset.
            position.y=Camera.transform.position.y-monster.combatProfile.cameraHeightOffset;
            boss=new GameObject(monster.displayName).AddComponent<BossMoleView>();
            boss.transform.SetPositionAndRotation(position,Quaternion.LookRotation(-forward));
            boss.Initialize(monster.combatProfile);
            if(app.Desktop) Camera.transform.LookAt(boss.Bounds.center);
            Physics.SyncTransforms();
        }
        public void Exit(bool returnToOpening=true)
        {
            if(!Active) return;
            PublishResult(Battle.Phase==BattlePhase.Won ? EncounterOutcome.Won : Battle.Phase==BattlePhase.Lost ? EncounterOutcome.Lost : EncounterOutcome.Abandoned);
            Active=false; effects.Clear();
            if(boss) { boss.gameObject.SetActive(false); Destroy(boss.gameObject); } boss=null;
            app.HandForeground.ResetGestureInput();
            environment?.Dispose(); environment=null;
            Encounter?.Dispose();Encounter=null;
            if(returnToOpening)app.ReturnToOpening();else app.UpdateHudVisibility();
        }
        public void Retry()
        {
            if(!Active || Captured) return;
            PublishResult(Battle.Phase==BattlePhase.Won ? EncounterOutcome.Won : EncounterOutcome.Abandoned);
            Battle=CreateBattle(app.settings.testBoss,EncounterMode.Boss);
            if(boss) { boss.gameObject.SetActive(false); Destroy(boss.gameObject); boss=null; }
            effects.Clear();
            app.HandForeground.ResetGestureInput(); Spawn();
        }
        public bool Attack()
        {
            if(!Available || !Battle.CanAttack) return false;
            var ray=Camera.ViewportPointToRay(new Vector3(.5f,.5f,0));
            AimPart=boss.Pick(ray,out var hit,true);
            var presentation=Battle.Spell.Presentation;
            if(!Battle.Attack(AimPart)) return false;
            app.HandForeground.ResetGestureInput();
            if(AimPart!=BossPart.Miss) boss.Flash();
            effects.Show(ray.origin+Camera.transform.TransformDirection(presentation.cameraOffset),hit,presentation);
            return true;
        }
        void Update()
        {
            if(!Active) return;
            if(Tracking && !paused && focused && !boss) Spawn();
            if(boss) boss.gameObject.SetActive(Tracking);
            effects.Tick(Time.unscaledDeltaTime);
            if(!Available) return;
            if(!Battle.Finished && !Captured) boss.Advance(Time.unscaledDeltaTime);
            if(app.Desktop) BattleDesktopInput.Poll(this, app.settings.mouseSensitivity);
            AimPart=boss.Pick(Camera.ViewportPointToRay(new Vector3(.5f,.5f,0)),out _);
            var before=Battle.Phase;
            Battle.Tick(Time.unscaledDeltaTime,PlayerDirection);
            if(Battle.Finished)PublishResult(Battle.Phase==BattlePhase.Won ? EncounterOutcome.Won : EncounterOutcome.Lost);
            if(before!=Battle.Phase)
            {
                if(Battle.Phase==BattlePhase.BossTell) defenceYaw=Camera.transform.eulerAngles.y;
                if(Battle.Phase==BattlePhase.PlayerTurn) { app.HandForeground.ResetGestureInput(); }
            }
        }
        void OnApplicationPause(bool value) { paused=value; if(app) app.HandForeground.ResetGestureInput(); }
        void OnApplicationFocus(bool value) { focused=value; if(app) app.HandForeground.ResetGestureInput(); }
        void OnDestroy()
        {
            if(app && app.HandForeground) app.HandForeground.GestureRecognized-=OnGesture;
            Encounter?.Dispose();Encounter=null;
            environment?.Dispose(); environment=null;
            effects?.Dispose();
            if(boss) Destroy(boss.gameObject);
        }
        void OnGUI() => hud.Draw(this);
    }
}
