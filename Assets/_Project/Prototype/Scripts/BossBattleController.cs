using System.Linq;
using MoleHunt.Prototype.Core;
using UnityEngine;
using UnityEngine.InputSystem;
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
        AudioSource castAudio;
        LineRenderer beam; Material beamMaterial; float beamTime;
        bool paused, focused=true;
        float defenceYaw;
        Vector3 savedPosition; Quaternion savedRotation;
        public string ComboText => Battle == null ? "" : string.Join(" → ",Battle.Combo.Select(s=>s==HandSign.Rock ? "주먹" : AttackSpellCatalog.SignName(s)));
        public bool Active { get; private set; }
        public BossBattle Battle { get; private set; }
        public Camera Camera => app.Desktop ? app.desktopInput.playerCamera : app.arInput.playerCamera;
        public bool Tracking => app.Desktop || ARSession.state==ARSessionState.SessionTracking;
        public bool Available => Active && boss && Tracking && !paused && focused;
        public BossPart AimPart { get; private set; }
        public DodgeDirection PlayerDirection => BossBattle.Direction(Mathf.DeltaAngle(defenceYaw,Camera.transform.eulerAngles.y),Battle?.DodgeAngle ?? 15);
        public void Initialize(PrototypeBootstrap owner)
        { app=owner; app.HandForeground.GestureRecognized+=OnGesture; }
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
            var catalog=app.settings.attackSpells.BuildCatalog();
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
            savedPosition=Camera.transform.position;savedRotation=Camera.transform.rotation;
            Battle=CreateBattle(definition,mode,roundId);Active=true;
            if(mode==EncounterMode.Boss)app.BeginScanning();
            app.Sensors.CancelPractice();app.Sensors.FreezeGame=true;
            app.audioOutput.PauseOutputs();app.Torch.Stop("전투");app.Haptics.Stop("전투");
            app.Depth.enabled=false;app.FloorScanner.enabled=false;app.boardRoot.gameObject.SetActive(false);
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
            Active=false; if(castAudio)castAudio.Stop();
            if(boss) { boss.gameObject.SetActive(false); Destroy(boss.gameObject); } boss=null;
            if(beam) Destroy(beam.gameObject); if(beamMaterial) Destroy(beamMaterial);
            app.HandForeground.ResetGestureInput(); app.Depth.enabled=true; app.FloorScanner.enabled=true;
            app.Sensors.FreezeGame=false; app.boardRoot.gameObject.SetActive(true);
            if(app.Desktop) { app.desktopInput.ReleasePointer(); Camera.transform.SetPositionAndRotation(savedPosition,savedRotation); }
            Encounter?.Dispose();Encounter=null;
            if(returnToOpening)app.ReturnToOpening();else app.UpdateHudVisibility();
        }
        public void Retry()
        {
            if(!Active || Captured) return;
            PublishResult(Battle.Phase==BattlePhase.Won ? EncounterOutcome.Won : EncounterOutcome.Abandoned);
            Battle=CreateBattle(app.settings.testBoss,EncounterMode.Boss);
            if(boss) { boss.gameObject.SetActive(false); Destroy(boss.gameObject); boss=null; }
            if(beam) beam.enabled=false;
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
            ShowBeam(ray.origin+Camera.transform.TransformDirection(presentation.cameraOffset),hit,presentation);
            return true;
        }
        void ShowBeam(Vector3 start,Vector3 end,SpellPresentation presentation)
        {
            if(!beam)
            {
                beam=new GameObject("Test spell ray").AddComponent<LineRenderer>(); beam.positionCount=2;
                beamMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                beam.sharedMaterial=beamMaterial;
                beam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            beamMaterial.SetColor("_BaseColor",presentation.color);
            beam.startWidth=presentation.startWidth; beam.endWidth=presentation.endWidth;
            if(presentation.castSound)
            {
                if(!castAudio) { castAudio=gameObject.AddComponent<AudioSource>(); castAudio.playOnAwake=false; }
                castAudio.PlayOneShot(presentation.castSound,presentation.volume);
            }
            beam.SetPosition(0,start); beam.SetPosition(1,end); beam.enabled=true; beamTime=presentation.seconds;
        }
        void Update()
        {
            if(!Active) return;
            if(Tracking && !paused && focused && !boss) Spawn();
            if(boss) boss.gameObject.SetActive(Tracking);
            if(beam && (beamTime-=Time.unscaledDeltaTime)<=0) beam.enabled=false;
            if(!Available) return;
            if(!Battle.Finished && !Captured) boss.Advance(Time.unscaledDeltaTime);
            if(app.Desktop) DesktopControls();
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
        void DesktopControls()
        {
            var k=Keyboard.current; var mouse=Mouse.current;
            if(mouse!=null && mouse.rightButton.isPressed)
            {
                var delta=mouse.delta.ReadValue()*app.settings.mouseSensitivity;
                var angles=Camera.transform.eulerAngles;
                float pitch=Mathf.DeltaAngle(0,angles.x);
                Camera.transform.rotation=Quaternion.Euler(Mathf.Clamp(pitch-delta.y,-75,75),angles.y+delta.x,0);
            }
            if(k==null) return;
            if(k.digit1Key.wasPressedThisFrame) Recognize(HandSign.Scissors);
            if(k.digit2Key.wasPressedThisFrame) Recognize(HandSign.Rock);
            if(k.digit3Key.wasPressedThisFrame) Recognize(HandSign.Paper);
            if(k.spaceKey.wasPressedThisFrame) Attack();
        }
        void OnApplicationPause(bool value) { paused=value; if(app) app.HandForeground.ResetGestureInput(); }
        void OnApplicationFocus(bool value) { focused=value; if(app) app.HandForeground.ResetGestureInput(); }
        void OnDestroy()
        {
            if(app && app.HandForeground) app.HandForeground.GestureRecognized-=OnGesture;
            Encounter?.Dispose();Encounter=null;
            if(boss) Destroy(boss.gameObject); if(beam) Destroy(beam.gameObject); if(beamMaterial) Destroy(beamMaterial);
        }
        void OnGUI()
        {
            if(!Active) return;
            GUI.depth=-110; CozyGui.Begin(); float w=CozyGui.Width,h=CozyGui.Height;
            var top=new Rect(16,CozyGui.SafeTop,w-32,106); CozyGui.Card(top);
            CozyGui.Title(new Rect(32,top.y+10,w-112,28),$"{monster.displayName} · {Battle.Turn}턴",22);
            if(CozyGui.IconButton(new Rect(w-64,top.y+6,36,36),CozyIcon.Back,CozyGui.Sky,CozyGui.SkyDark,hitPadding:6)) { Exit(!Captured); CozyGui.End(); return; }
            Bar(new Rect(32,top.y+46,w-64,22),Captured ? "몬스터" : "보스",Battle.BossHealth,Battle.MaximumBossHealth,CozyGui.AlertRed);
            Bar(new Rect(32,top.y+76,w-64,22),"나",Battle.PlayerHealth,Battle.MaximumPlayerHealth,CozyGui.Leaf);
            CozyGui.Crosshair(new Vector2(w*.5f,h*.5f));
            if(Battle.Finished)
            {
                AimText(w,h*.5f-80,Battle.Phase==BattlePhase.Won ? "토벌 성공" : "전투 패배",24);
                if(CozyGui.Primary(new Rect(w*.5f-120,h-CozyGui.SafeBottom-80,240,56),Captured ? "몰이 결과" : "다시 도전")) { if(Captured) Exit(false); else Retry(); }
            }
            else if(!Available) AimText(w,h*.5f-60,"추적 대기",18);
            else if(Battle.Phase==BattlePhase.PlayerTurn)
            {
                if(Battle.Combo.Count>0) AimText(w,top.yMax+16,ComboText,18);
                if(Battle.CanAttack) AimText(w,top.yMax+44,Battle.Spell.Name,20);
                const float action=96, reset=48;
                float bottom=h-CozyGui.SafeBottom;
                var attackRect=new Rect(w*.5f-action*.5f,bottom-action-110,action,action);
                if(CozyGui.CircleButton(attackRect,CozyIcon.Target,CozyGui.Leaf,CozyGui.LeafDark,Battle.CanAttack)) Attack();
                if(CozyGui.CircleButton(new Rect(w*.5f-reset*.5f,bottom-reset-16,reset,reset),CozyIcon.Refresh,CozyGui.Sky,CozyGui.SkyDark,Battle.Combo.Count>0)) ResetCombo();
            }
            else if(Battle.Phase==BattlePhase.BossTell)
            {
                AimText(w,h*.5f-82,$"{Battle.AttackName} {Battle.Remaining:F1}",20);
                AimText(w,h*.5f-54,AttackSpellCatalog.DirectionName(PlayerDirection),18);
            }
            else
            {
                string result=Battle.Phase==BattlePhase.PlayerAttack
                    ? (Battle.LastDamage==0 ? "MISS" : $"{Battle.LastDamage} 피해")
                    : Battle.Interrupted ? "공격 차단" : Battle.Message;
                AimText(w,h*.5f-60,result,18);
            }
            CozyGui.End();
        }
        static void AimText(float width,float y,string text,int size)
        {
            var rect=new Rect(16,y,width-32,26);
            var shadow=rect; shadow.position+=new Vector2(1,1);
            CozyGui.Text(shadow,text,size,new Color(0,0,0,.85f),TextAnchor.MiddleCenter);
            CozyGui.Text(rect,text,size,Color.white,TextAnchor.MiddleCenter);
        }
        static void Bar(Rect rect,string label,int value,int max,Color color)
        {
            CozyGui.Box(rect,CozyGui.Sky); var fill=rect; fill.width*=Mathf.Clamp01(value/(float)Mathf.Max(1,max)); CozyGui.Box(fill,color);
            CozyGui.Text(rect,$"{label}  {value} / {max}",18,CozyGui.Ink,TextAnchor.MiddleCenter);
        }
    }
}
