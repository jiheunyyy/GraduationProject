using System.Linq;
using ArHunt.Core;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt
{
    public sealed class BossBattleController : MonoBehaviour
    {
        readonly System.Collections.Generic.HashSet<string> capturedRounds =
            new System.Collections.Generic.HashSet<string>();
        HuntSession app;

        /// <summary>The running product's screen text, for the battle screens.</summary>
        public UiText Text => app.Text;
        BossModelView boss;

        // Hierarchy: ARAnchor (device only, when one could be created) → battle root → boss view → model.
        // The model motion moves the boss view in root-local space, so anchor corrections and motion never fight.
        Transform battleRoot;
        ARAnchor anchor;
        int anchorGeneration,
            anchorAttempts;
        bool anchorPending;
        double anchorLostSince = -1,
            nextAnchorRecovery,
            anchorRequestedAt;

        // rootBase: the root's local pose offset under the anchor at attach time. The absorb offset is added on top of
        // it, never written over it. Only position is smoothed; rotation follows the anchor directly.
        Vector3 anchorLastPosition,
            absorb,
            rootBase;
        const float AbsorbLimit = .3f,
            AbsorbSeconds = .3f;

        // Request budget per spawn (first request, retries after failure/timeout and lost-anchor replacements all
        // count). Reset by every Spawn, so a new battle or a retry starts fresh.
        const int MaximumAnchorAttempts = 3;
        const double AnchorRecoveryDelaySeconds = 2,
            AnchorRecoveryIntervalSeconds = 5,
            AnchorRequestTimeoutSeconds = 5;

        // A subsystem that is not running yet (session still starting) is waited for, in short re-checks, up to this
        // long; only a missing anchor manager or an exhausted wait gives up on anchoring for this spawn.
        const double AnchorSubsystemWaitSeconds = 15,
            AnchorSubsystemRecheckSeconds = 1;
        double anchorWaitStarted = -1;
        public bool Anchored => anchor;
        public int AnchorAttempts => anchorAttempts;
        public Transform BattleRoot => battleRoot;
        public MonsterEncounter Encounter { get; private set; }
        MonsterDefinition monster => Encounter?.Monster;
        public bool Captured => Encounter?.Mode == EncounterMode.Captured;
        public event System.Action<BattleCompletion> Completed;
        public BattleCompletion LastResult { get; private set; }
        readonly BattleHud hud = new BattleHud();
        SpellEffects effects;
        BattleEnvironmentScope environment;
        ARCameraManager arCamera;
        bool trackedCameraFrame;
        public string MonsterName => monster ? monster.displayName : "";
        internal bool paused,
            focused = true;
        bool wasAvailable;
        const float MaximumBattleDelta = .1f;
        float defenceYaw;
        public string ComboText =>
            Battle == null ? "" : string.Join(" → ", Battle.Combo.Select(Text.battle.Sign));
        public bool Active { get; private set; }
        public BossBattle Battle { get; private set; }
        public Camera Camera => app.Viewer.Camera;
        public bool Tracking => app.Platform.WorldTracked;
        public bool Available =>
            Active && boss && Tracking && !paused && focused && !app.Pauses.SuspendedExcept(PauseReason.Battle);
        public BossPart AimPart { get; private set; }
        public DodgeDirection PlayerDirection =>
            BossBattle.Direction(
                Mathf.DeltaAngle(defenceYaw, Camera.transform.eulerAngles.y),
                Battle?.DodgeAngle ?? MonsterAttackRule.DefaultDodgeAngle
            );

        public void Initialize(HuntSession owner)
        {
            app = owner;
            effects = new SpellEffects(gameObject);
            app.HandForeground.GestureRecognized += OnGesture;
        }

        void OnGesture(HandSign sign)
        {
            bool cameraAllowed = app.Rules.CameraSignsAllowed;
            bool ready = Available && Battle.Phase == BattlePhase.PlayerTurn;
            bool added = cameraAllowed && ready && Battle.Add(sign);
            if (Active && app.HandForeground.DiagnosticsEnabled)
            {
                string outcome =
                    !cameraAllowed ? "버튼 입력 모드"
                    : !ready ? "전투 입력 대기"
                    : added ? "콤보 입력"
                    : Text.battle.Notice(Battle);
                Debug.Log($"[HandTrace] {Text.battle.Sign(sign)} · {outcome} ({Battle.Combo.Count})");
            }
        }

        public void Recognize(HandSign sign)
        {
            if (!Available || Battle.Phase != BattlePhase.PlayerTurn || sign == HandSign.None)
                return;
            Battle.Add(sign);
        }

        public void ResetCombo()
        {
            if (!Available || Battle.Phase != BattlePhase.PlayerTurn)
                return;
            Battle.ClearCombo();
            app.HandForeground.ResetGestureInput();
        }

        BossBattle CreateBattle(
            MonsterDefinition definition,
            EncounterMode mode,
            string roundId = null,
            int stage = 0,
            int? experience = null,
            int? gold = null,
            LootTable drops = null
        )
        {
            if (!app.settings.attackSpells)
                throw new System.InvalidOperationException("Assign an Attack Spell Database.");
            bool captured = mode == EncounterMode.Captured;
            // Validate the source asset and the catalog before any runtime copy exists, so a rejected
            // configuration allocates nothing. The copy below only re-snapshots the already validated values.
            var player = app.Rules.PlayerRules(app.settings.playerBattle);
            definition.BuildRules(player, captured);
            var catalog = app.settings.attackSpells.BuildCatalog(player.maximumCombo, app.Rules.SpellAvailable);
            var elements = app.Rules.BattleElementRules(definition, stage) ?? BattleElements.Neutral;
            var next = new MonsterEncounter(
                definition,
                mode,
                roundId,
                stage,
                experience,
                gold,
                drops ?? app.Rules.BattleDrops(definition, stage)
            );
            BossBattle battle;
            try
            {
                var rules = next.Monster.BuildRules(player, captured, elements);
                battle = new BossBattle(rules, System.Environment.TickCount, catalog);
            }
            catch
            {
                next.Dispose();
                throw;
            }
            Encounter?.Dispose();
            Encounter = next;
            LastResult = null;
            presentedPhase = BattlePhase.PlayerTurn;
            LastAttackPresentationId = null;
            return battle;
        }

        public void Begin()
        {
            if (Active || !app.Opening)
                return;
            Begin(app.settings.testBoss, EncounterMode.Boss, null);
        }

        public bool BeginStage(MonsterDefinition definition, int stage, int experience, int gold = 0)
        {
            if (Active || !app.Opening)
                return false;
            Begin(definition, EncounterMode.Boss, null, stage, experience, gold);
            return Active;
        }

        /// <summary>Whether the one battle attempt of a captured round was already made, started or not.</summary>
        public bool CapturedTried(string roundId) => capturedRounds.Contains(roundId);

        public bool BeginCaptured(MonsterDefinition captured, string roundId)
        {
            if (
                Active
                || capturedRounds.Contains(roundId)
                || app.Round == null
                || app.Round.Phase != RoundPhase.Won
                || app.Round.RoundId != roundId
            )
                return false;
            // One attempt per captured round, recorded before the battle is built: invalid combat data throws
            // below, and the round then goes on to its ordinary result instead of trying again every frame.
            capturedRounds.Add(roundId);
            Begin(captured, EncounterMode.Captured, roundId);
            return true;
        }

        void Begin(
            MonsterDefinition definition,
            EncounterMode mode,
            string roundId,
            int stage = 0,
            int? experience = null,
            int? gold = null
        )
        {
            Battle = CreateBattle(definition, mode, roundId, stage, experience, gold);
            environment = new BattleEnvironmentScope(app, Camera);
            Active = true;
            if (app.Platform.HasArCamera)
            {
                trackedCameraFrame = false;
                arCamera = Camera.GetComponent<ARCameraManager>();
                arCamera.frameReceived += OnCameraFrame;
            }
            if (mode == EncounterMode.Boss)
                app.BeginBossArena();
            app.HandForeground.Rearm();
            app.HandForeground.ResetGestureInput();
            app.UpdateHudVisibility();
            if (!app.Platform.HasArCamera)
            {
                app.desktopInput.ReleasePointer();
                Spawn();
            }
        }

        void PublishResult(EncounterOutcome outcome)
        {
            if (Encounter == null || !Encounter.Complete(outcome))
                return;
            LastResult = new BattleCompletion(Encounter);
            try
            {
                Completed?.Invoke(LastResult);
            }
            catch (System.Exception error)
            {
                Debug.LogException(error);
            }
        }

        void Spawn()
        {
            if (boss || !Tracking || (app.Platform.HasArCamera && !trackedCameraFrame))
                return;

            Vector3 forward = Vector3.ProjectOnPlane(Camera.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f)
                forward = Vector3.forward;
            var position = Camera.transform.position + forward * monster.combatProfile.spawnDistance;
            // Test arena needs no floor scan. Feet are placed at the configured eye-height offset.
            position.y = Camera.transform.position.y - monster.combatProfile.cameraHeightOffset;
            var pose = new Pose(position, Quaternion.LookRotation(-forward));
            battleRoot = new GameObject("Battle root").transform;
            battleRoot.SetPositionAndRotation(pose.position, pose.rotation);
            boss = new GameObject(monster.displayName).AddComponent<BossModelView>();
            boss.transform.SetParent(battleRoot, false);
            boss.Initialize(monster.combatProfile);
            if (!app.Platform.HasArCamera)
                Camera.transform.LookAt(boss.Bounds.center);
            else
            {
                // Centre the actual mesh on the crosshair, including camera pitch and
                // the AR projection's principal point, before fixing it to the world.
                var target = Camera.ViewportToWorldPoint(new Vector3(.5f, .5f, monster.combatProfile.spawnDistance));
                battleRoot.position += target - boss.Bounds.center;
                pose.position = battleRoot.position;
                Debug.Log(
                    $"[Battle] {MonsterName} placed at crosshair, distance={monster.combatProfile.spawnDistance:F1}m"
                );
            }
            Physics.SyncTransforms();
            // The boss is visible immediately at a world pose; a free anchor is requested for the same pose so that
            // ARCore keeps it on the real spot across drift and relocalisation. No floor plane is needed.
            anchorAttempts = 0;
            nextAnchorRecovery = 0;
            anchorWaitStarted = -1;
            absorb = Vector3.zero;
            rootBase = Vector3.zero;
            if (app.Platform.HasArCamera)
            {
                // Camera frames can already have classified a held sign while this fight was waiting for placement.
                app.HandForeground.ResetGestureInput();
                RequestAnchor(pose);
            }
        }

        /// <summary>One anchor request. Counts against the per-spawn budget; a late or stale result is destroyed.</summary>
        void RequestAnchor(Pose pose)
        {
            if (anchorPending || anchorAttempts >= MaximumAnchorAttempts)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            var anchors = app.arInput.anchors;
            if (!anchors)
            {
                anchorAttempts = MaximumAnchorAttempts;
                Debug.Log("[Battle] no anchor manager; world placement kept");
                return;
            }
            if (anchors.subsystem == null || !anchors.subsystem.running)
            {
                // Temporary: the AR session may still be starting. Re-check briefly without spending an attempt.
                if (anchorWaitStarted < 0)
                    anchorWaitStarted = now;
                if (now - anchorWaitStarted > AnchorSubsystemWaitSeconds)
                {
                    anchorAttempts = MaximumAnchorAttempts;
                    Debug.LogWarning("[Battle] anchor subsystem never started; world placement kept");
                }
                else
                    nextAnchorRecovery = now + AnchorSubsystemRecheckSeconds;
                return;
            }
            anchorWaitStarted = -1;
            anchorAttempts++;
            anchorRequestedAt = now;
            nextAnchorRecovery = anchorRequestedAt + AnchorRecoveryIntervalSeconds;
            _ = RequestAnchorAsync(anchors, pose, ++anchorGeneration, battleRoot);
        }

        async System.Threading.Tasks.Task RequestAnchorAsync(
            ARAnchorManager anchors,
            Pose pose,
            int version,
            Transform root
        )
        {
            anchorPending = true;
            try
            {
                var result = await anchors.TryAddAnchorAsync(pose);
                // A bumped generation (timeout, Retry, Exit, new spawn) does not cancel the request; it marks the
                // result stale, and a stale anchor is destroyed here so nothing leaks into the scene.
                bool stale = !this || !Active || version != anchorGeneration || !root || root != battleRoot;
                if (!result.status.IsSuccess() || !result.value)
                {
                    if (!stale)
                        Debug.LogWarning(
                            $"[Battle] anchor request failed ({anchorAttempts}/{MaximumAnchorAttempts}); world placement kept"
                        );
                    return;
                }
                if (stale)
                {
                    Destroy(result.value.gameObject);
                    return;
                }
                AttachTo(result.value);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Battle] anchor request threw; world placement kept: " + e.Message);
            }
            finally
            {
                if (this && version == anchorGeneration)
                    anchorPending = false;
            }
        }

        void AttachTo(ARAnchor next)
        {
            var old = anchor;
            anchor = next;
            anchor.name = "Battle anchor";
            // Only the parent changes; the boss keeps its current world pose. From now on ARCore moves the anchor.
            battleRoot.SetParent(anchor.transform, true);
            // Keep whatever local offset the attach produced (including an absorb offset still easing out) as the base.
            anchorLastPosition = anchor.transform.position;
            anchorLostSince = -1;
            rootBase = battleRoot.localPosition - anchor.transform.InverseTransformVector(absorb);
            if (old)
                Destroy(old.gameObject);
            Physics.SyncTransforms();
            Debug.Log(
                $"[Battle] boss anchored ({anchorAttempts}/{MaximumAnchorAttempts}); state={anchor.trackingState}"
            );
        }

        void TrackAnchor()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (anchorPending && now - anchorRequestedAt > AnchorRequestTimeoutSeconds)
            {
                // Give up on this request; its result, if it ever arrives, is stale and gets destroyed.
                anchorGeneration++;
                anchorPending = false;
                Debug.LogWarning($"[Battle] anchor request timed out ({anchorAttempts}/{MaximumAnchorAttempts})");
            }
            if (!anchor)
            {
                // No anchor yet: the first request failed, timed out or anchors were briefly unavailable. Retry within the budget.
                if (!anchorPending && Tracking && now > nextAnchorRecovery)
                    RequestAnchor(new Pose(battleRoot.position, battleRoot.rotation));
                return;
            }
            // Small position corrections glide: the root is pulled back by the correction and eased to zero over
            // AbsorbSeconds on top of its base offset. Large ones (relocalisation) snap; they coincide with tracking
            // loss, during which the boss is hidden. Rotation is not smoothed.
            var delta = anchor.transform.position - anchorLastPosition;
            anchorLastPosition = anchor.transform.position;
            if (delta.sqrMagnitude > 0 && delta.magnitude < AbsorbLimit)
                absorb -= delta;
            absorb = Vector3.MoveTowards(
                absorb,
                Vector3.zero,
                Mathf.Max(absorb.magnitude, AbsorbLimit) / AbsorbSeconds * Time.unscaledDeltaTime
            );
            battleRoot.localPosition = rootBase + anchor.transform.InverseTransformVector(absorb);
            // The anchor alone lost tracking while the session still tracks: replace it after a grace period, as the board does.
            if (anchor.trackingState == TrackingState.Tracking || !Tracking)
            {
                anchorLostSince = -1;
                return;
            }
            if (anchorLostSince < 0)
                anchorLostSince = now;
            else if (!anchorPending && now - anchorLostSince > AnchorRecoveryDelaySeconds && now > nextAnchorRecovery)
                RequestAnchor(new Pose(battleRoot.position, battleRoot.rotation));
        }

        void DestroyBoss()
        {
            anchorGeneration++;
            anchorPending = false;
            anchorLostSince = -1;
            absorb = Vector3.zero;
            rootBase = Vector3.zero;
            AttackEffect = null;
            dying = false;
            if (attackAudio)
                attackAudio.Stop();
            var top =
                anchor ? anchor.gameObject
                : battleRoot ? battleRoot.gameObject
                : null;
            if (top)
            {
                top.SetActive(false);
                Destroy(top);
            }
            anchor = null;
            battleRoot = null;
            boss = null;
        }

        /// <summary>
        /// Ends the battle and goes back to where it came from: the fight for a captured monster to its hunt's
        /// result, a boss stage to the opening.
        /// </summary>
        public void Leave() => Exit(!Captured);

        public void Exit(bool returnToOpening = true)
        {
            if (!Active)
                return;
            PublishResult(
                Battle.Phase == BattlePhase.Won ? EncounterOutcome.Won
                : Battle.Phase == BattlePhase.Lost ? EncounterOutcome.Lost
                : EncounterOutcome.Abandoned
            );
            Active = false;
            effects.Clear();
            StopCameraFrames();
            DestroyBoss();
            app.HandForeground.ResetGestureInput();
            environment?.Dispose();
            environment = null;
            Encounter?.Dispose();
            Encounter = null;
            if (returnToOpening)
                app.ReturnToOpening();
            else
                app.UpdateHudVisibility();
        }

        public void Retry()
        {
            if (!Active || Captured)
                return;
            if (!CanRetry)
                return;
            // A won stage is cleared, never replayed from the result screen (CanRetry); leaving mid-fight abandons it.
            PublishResult(EncounterOutcome.Abandoned);
            Battle =
                Encounter.BossStage > 0
                    ? CreateBattle(
                        Encounter.Monster,
                        EncounterMode.Boss,
                        null,
                        Encounter.BossStage,
                        Encounter.ExperienceReward,
                        Encounter.GoldReward,
                        Encounter.Drops
                    )
                    : CreateBattle(app.settings.testBoss, EncounterMode.Boss);
            app.NotifyBossRestarted(Encounter.Id);
            DestroyBoss();
            effects.Clear();
            trackedCameraFrame = false;
            app.HandForeground.Rearm();
            app.HandForeground.ResetGestureInput();
            Spawn();
        }

        public bool Attack()
        {
            if (!Available || !Battle.CanAttack)
                return false;
            var ray = Camera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            AimPart = boss.Pick(ray, out var hit, true);
            var presentation = ((PresentedSpell)Battle.Spell).Presentation;
            if (!Battle.Attack(AimPart))
                return false;
            app.HandForeground.ResetGestureInput();
            if (AimPart != BossPart.Miss)
                boss.Flash();
            // A hit shows on the model too: it flinches, or goes down when this was the last blow.
            if (AimPart != BossPart.Miss && !Captured)
            {
                if (Battle.Phase == BattlePhase.Won)
                    dying = Trigger(DefeatTrigger);
                else
                    Trigger(HurtTrigger);
            }
            effects.Show(
                ray.origin + Camera.transform.TransformDirection(presentation.cameraOffset),
                hit,
                presentation,
                boss.Bounds,
                Camera.transform
            );
            return true;
        }

        void OnCameraFrame(ARCameraFrameEventArgs _)
        {
            trackedCameraFrame = Tracking;
        }

        void StopCameraFrames()
        {
            if (arCamera)
                arCamera.frameReceived -= OnCameraFrame;
            arCamera = null;
            trackedCameraFrame = false;
        }

        void LateUpdate()
        {
            if (Active && !boss && !paused && focused)
                Spawn();
        }

        void Update()
        {
            if (!Active)
                return;
            if (!Tracking)
                trackedCameraFrame = false;
            if (battleRoot)
                battleRoot.gameObject.SetActive(Tracking);
            if (boss && app.Platform.HasArCamera)
                TrackAnchor();
            effects.Tick(Time.unscaledDeltaTime, Camera ? Camera.transform : null);
            bool available = Available;
            // Tracking or focus came back mid-tell: the camera may have jumped during relocalisation, so the
            // dodge reference is the direction the player is actually facing now, not the pre-loss one.
            if (available && !wasAvailable && Battle.Phase == BattlePhase.BossTell)
                defenceYaw = Camera.transform.eulerAngles.y;
            wasAvailable = available;
            // The last hit may have ended the fight in Attack(); the result is final even while tracking is lost,
            // so the reward is granted and shown now rather than only when the player leaves the screen.
            if (Battle.Finished)
                PublishResult(Battle.Phase == BattlePhase.Won ? EncounterOutcome.Won : EncounterOutcome.Lost);
            if (!available)
                return;
            // A beaten boss keeps animating only to play its death clip to the end.
            if (!Captured && (!Battle.Finished || dying))
                boss.Advance(Time.unscaledDeltaTime);
            if (app.Platform.HasPointer)
                BattleDesktopInput.Poll(this, app.settings.mouseSensitivity);
            AimPart = boss.Pick(Camera.ViewportPointToRay(new Vector3(.5f, .5f, 0)), out _);
            var before = Battle.Phase;
            // Returning from pause, focus loss or tracking loss delivers one large unscaled delta. Clamp it so a
            // boss tell always keeps a real reaction window (tells are at least 0.1 s by rule).
            Battle.Tick(Mathf.Min(Time.unscaledDeltaTime, MaximumBattleDelta), PlayerDirection);
            if (Battle.Finished)
                PublishResult(Battle.Phase == BattlePhase.Won ? EncounterOutcome.Won : EncounterOutcome.Lost);
            if (before != Battle.Phase)
            {
                if (Battle.Phase == BattlePhase.BossTell)
                    defenceYaw = Camera.transform.eulerAngles.y;
                if (Battle.Phase == BattlePhase.PlayerTurn)
                {
                    app.HandForeground.ResetGestureInput();
                }
            }
            // Compared across frames, not around this Tick, so a phase reached by any path is presented once.
            if (presentedPhase != Battle.Phase)
            {
                presentedPhase = Battle.Phase;
                if (Battle.Phase == BattlePhase.BossTell)
                    PlayAttackPresentation();
                else if (Battle.Phase != BattlePhase.BossResult)
                    ClearAttackEffect();
            }
        }

        BattlePhase presentedPhase;
        bool dying;

        /// <summary>
        /// The animator triggers a hit sets on the monster's model, by the names the models' controllers use. A
        /// model without one of them simply does not play it.
        /// </summary>
        const string HurtTrigger = "Hurt",
            DefeatTrigger = "Die";

        /// <summary>Sets a trigger on the model's animator if its controller declares it (an unknown name would log a warning).</summary>
        bool Trigger(string trigger)
        {
            var animator = boss ? boss.GetComponentInChildren<Animator>() : null;
            if (!animator)
                return false;
            foreach (var parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == trigger)
                {
                    animator.SetTrigger(trigger);
                    return true;
                }
            return false;
        }

        AudioSource attackAudio;

        /// <summary>The effect instance of the attack being told or resolved (null when the pattern has none).</summary>
        public GameObject AttackEffect { get; private set; }

        /// <summary>ID of the last attack whose presentation entry was played; null when the attack had none.</summary>
        public string LastAttackPresentationId { get; private set; }

        void ClearAttackEffect()
        {
            if (AttackEffect)
                Destroy(AttackEffect);
            AttackEffect = null;
        }

        void PlayAttackPresentation()
        {
            ClearAttackEffect();
            LastAttackPresentationId = null;
            string id = Battle.CurrentAttack?.Id;
            if (string.IsNullOrEmpty(id) || !monster || !boss)
                return;
            MonsterAttackPresentation entry = null;
            foreach (
                var p in monster.combatProfile.attackPresentations ?? System.Array.Empty<MonsterAttackPresentation>()
            )
                if (p != null && p.attackId == id)
                {
                    entry = p;
                    break;
                }
            if (entry == null)
                return;
            LastAttackPresentationId = id;
            if (!string.IsNullOrEmpty(entry.animationTrigger))
            {
                Trigger(entry.animationTrigger);
            }
            // Parented to the battle root: hidden with it on tracking loss and destroyed with the boss.
            if (entry.effectPrefab)
                AttackEffect = Instantiate(entry.effectPrefab, boss.Bounds.center, battleRoot.rotation, battleRoot);
            if (entry.sound)
            {
                if (!attackAudio)
                {
                    attackAudio = gameObject.AddComponent<AudioSource>();
                    attackAudio.playOnAwake = false;
                }
                attackAudio.PlayOneShot(entry.sound);
            }
        }

        // Unity's two messages. Internal, not private, so a verification can say the app left or came back.
        internal void OnApplicationPause(bool value)
        {
            paused = value;
            if (app)
                app.HandForeground.ResetGestureInput();
        }

        internal void OnApplicationFocus(bool value)
        {
            focused = value;
            if (app)
                app.HandForeground.ResetGestureInput();
        }

        void OnDestroy()
        {
            StopCameraFrames();
            if (app && app.HandForeground)
                app.HandForeground.GestureRecognized -= OnGesture;
            Encounter?.Dispose();
            Encounter = null;
            environment?.Dispose();
            environment = null;
            effects?.Dispose();
            DestroyBoss();
        }

        void OnGUI()
        {
            if (Active && app.FrontEnd is IBattleFrontEnd product)
                product.DrawBattle(this);
            else
                hud.Draw(this);
        }

        public string RewardText =>
            LastResult == null ? "" : app.Presentation?.BattleResultText(LastResult.encounterId) ?? "";

        /// <summary>Retry exists for a lost or unfinished boss fight; a won stage is cleared and the player returns to the stage list.</summary>
        public bool CanRetry =>
            Active
            && !Captured
            && Battle != null
            && Battle.Phase != BattlePhase.Won
            && app.Rules.CanRetryBoss;

        public string RetryHint => app.Presentation?.BossRetryHint ?? "";
        public string RetryText => app.Presentation?.RetryText ?? app.Text.common.retry;
    }
}
