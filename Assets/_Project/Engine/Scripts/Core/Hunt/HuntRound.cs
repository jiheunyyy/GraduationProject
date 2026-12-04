using System;
using UnityEngine;

namespace ArHunt.Core
{
    public enum RoundPhase
    {
        Ready,
        Confirming,
        Playing,
        Emerging,
        AwaitingLight,
        Submerging,
        Won,
        Lost,
    }

    public sealed class RoundRules
    {
        public float Confirmation = 10,
            Emergence = .6f,
            Submerge = .5f,
            WaitForLight = 5,
            NoLightEmergence = 1.5f;
        public int LightUses = 2;
        public float LightRange = 2,
            RestoredBreath = .6f;
        public Vector2 CentralViewport = new Vector2(.4f, .4f);

        /// <summary>Stage 4 detection sensors; Sensors.Limit 0 turns them off.</summary>
        public SensorRules Sensors = SensorRules.Default;
        public Func<HuntInventory> InventoryFactory;

        public void Validate(float exhaustionThreshold)
        {
            if (Sensors.Limit < 0 || !(Sensors.EnterRadius > 0) || Sensors.ExitRadius < Sensors.EnterRadius)
                throw new ArgumentException("Invalid sensor rules.");
            foreach (float v in new[] { Confirmation, Emergence, Submerge, WaitForLight, NoLightEmergence, LightRange })
                if (!(v > 0) || float.IsInfinity(v))
                    throw new ArgumentException("Round times and range must be finite and positive.");
            if (
                LightUses < 0
                || !(RestoredBreath > exhaustionThreshold && RestoredBreath <= 1)
                || !(CentralViewport.x > 0 && CentralViewport.x <= 1 && CentralViewport.y > 0 && CentralViewport.y <= 1)
            )
                throw new ArgumentException("Invalid light count, restored breath or viewport.");
        }
    }

    public readonly struct RoundResult
    {
        public readonly bool Won;
        public readonly float Seconds;
        public readonly int Stomps,
            Objects,
            Lights;

        /// <summary>Obstacles registered during the round in total; Objects is how many were still registered at the end.</summary>
        public readonly int ObjectsRegistered;

        public RoundResult(bool won, float seconds, int stomps, int objects, int lights, int objectsRegistered = -1)
        {
            Won = won;
            Seconds = seconds;
            Stomps = stomps;
            Objects = objects;
            Lights = lights;
            ObjectsRegistered = objectsRegistered < 0 ? objects : objectsRegistered;
        }
    }

    /// <summary>Single-round lifecycle. Input adapters supply snapshots; rendering never determines a result.</summary>
    public sealed class HuntRound
    {
        readonly HuntInputQueue inputs,
            movementInputs = new HuntInputQueue();
        readonly RoundRules rules;
        readonly Vector2[] holes;
        float phaseDuration;
        public HuntSimulation Simulation { get; private set; }
        public RoundPhase Phase { get; private set; } = RoundPhase.Ready;
        public HuntInventory Inventory { get; }

        public bool TryUseItem(string id)
        {
            return Phase == RoundPhase.Playing
                && Simulation != null
                && !Simulation.Surfaced
                && Inventory.TryUse(id, Simulation);
        }

        public bool CanStart => holes != null;
        public System.Collections.Generic.IReadOnlyList<Vector2> PreparedHoles =>
            holes == null ? null : Array.AsReadOnly(holes);
        public bool Finished => Phase == RoundPhase.Won || Phase == RoundPhase.Lost;
        public float Remaining { get; private set; }
        public float Elapsed { get; private set; }
        public int LightsRemaining { get; private set; }
        public int LightsUsed { get; internal set; }

        /// <summary>Identity of the round that started last (empty before Start) and its facts (expansion plan §2).</summary>
        public string RoundId { get; private set; } = "";
        public RoundEventLog Events { get; private set; } = new RoundEventLog();

        /// <summary>The round's detection sensors (stage 4). New per Start; nothing in the simulation knows about them.</summary>
        public SensorField Detection { get; private set; }

        /// <summary>Biome visits (stage 5), consumed with the sensors right after each simulation tick, before any phase change.</summary>
        public BiomeVisitTracker Visits { get; private set; }
        BiomeLayout biomes;

        /// <summary>The biome layout the round's grid carries; set before Start (the tracker is made then).</summary>
        /// <summary>The biome layout; may change mid-round (biomes toggled): the tracker is swapped, synced to the mole's current cell so the switch itself is no entry. Earlier events stay in the log.</summary>
        public void SetBiomes(BiomeLayout layout)
        {
            biomes = layout;
            if (Simulation != null)
                Visits = layout != null ? new BiomeVisitTracker(grid, layout, Simulation.Motion.Position) : null;
        }

        void ObserveTrackers()
        {
            Detection.Observe(Simulation.Segments, Events);
            Visits?.Observe(Simulation.Segments, Events);
            Events.Commit(); // the tick's events (simulation + trackers) go out together, in time order
        }

        public int SensorInputs { get; private set; }
        public string LastSensorResult { get; private set; }

        /// <summary>The last sensor placement request handled (its point and whether a sensor was added), for the phone's placement card.</summary>
        public Vector2 LastSensorPoint { get; private set; }
        public bool LastSensorAccepted { get; private set; }

        public string SensorPlacementIssue(Vector2 point) =>
            Detection == null ? "게임 시작 전"
            : Phase != RoundPhase.Playing ? "게임 진행 중에만 설치할 수 있어요"
            : Detection.PlacementIssue(point, grid);

        /// <summary>
        /// Why a spot cannot take a sensor now, or None when it can; <paramref name="number"/> is the limit when
        /// there are too many.
        /// </summary>
        public InputReason SensorPlacementReason(Vector2 point, out int number)
        {
            number = 0;
            if (Detection == null || Phase != RoundPhase.Playing)
                return InputReason.NotPlaying;
            var reason = Detection.PlacementReason(point, grid);
            if (reason == InputReason.SensorLimit)
                number = Detection.Rules.Limit;
            return reason;
        }

        /// <summary>After a tracking gap or pause: sensors adopt the mole's current side without an event.</summary>
        public void ResyncTrackers()
        {
            if (Simulation == null)
                return;
            Detection?.Sync(Simulation.Motion.Position);
            Visits?.Sync(Simulation.Motion.Position);
        }

        public int Stomps { get; private set; }
        public int InputCount { get; private set; }
        public HuntInput LastInput { get; private set; }
        public string Message { get; private set; }
        public RoundResult? Result { get; private set; }
        public PlayerPose Player { get; set; }

        // Light exists only for the rescue window: presses at any other time are ignored and never spend a use.
        public bool LightEnabled => Phase == RoundPhase.AwaitingLight && LightsRemaining > 0;
        public bool Audible => Phase == RoundPhase.Playing && Simulation.Moving;
        public float SurfaceAmount =>
            Phase == RoundPhase.Confirming ? Mathf.Clamp01(Remaining / 2f)
            : Phase == RoundPhase.Emerging ? 1 - Remaining / phaseDuration
            : Phase == RoundPhase.Submerging ? Remaining / phaseDuration
            : Phase == RoundPhase.AwaitingLight || Finished ? 1
            : 0;
        readonly FloorGrid grid;

        /// <summary>The floor this round was prepared on (stage 2: the bootstrap rebuilds the round when the snapshot changes).</summary>
        public FloorGrid Grid => grid;
        readonly HuntRules behaviour;
        readonly int seed;
        HuntNavigation preparedNavigation;
        public HuntNavigation PreparedNavigation =>
            preparedNavigation
            ?? (
                preparedNavigation =
                    holes == null
                        ? null
                        : new HuntNavigation(grid, holes, behaviour.HoleRadius, behaviour.ObstacleRadius)
            );

        public HuntRound(
            FloorGrid grid,
            Vector2[] preparedHoles,
            HuntRules behaviour,
            RoundRules rules,
            HuntInputQueue inputs,
            int seed,
            string unavailableReason = null
        )
        {
            behaviour.Validate();
            rules.Validate(behaviour.Threshold);
            this.grid = grid;
            holes = preparedHoles == null ? null : (Vector2[])preparedHoles.Clone();
            this.behaviour = behaviour;
            this.rules = rules;
            this.inputs = inputs;
            this.seed = seed;
            Inventory = rules.InventoryFactory?.Invoke() ?? new HuntInventory();
            LightsRemaining = rules.LightUses;
            Message =
                holes == null
                    ? unavailableReason ?? "바닥을 더 넓게 스캔해 주세요"
                    : "준비 완료 · 시작 버튼을 눌러 주세요";
        }

        public bool Start()
        {
            if (Phase != RoundPhase.Ready || !CanStart)
                return false;
            inputs.Clear();
            movementInputs.Clear();
            RoundId = Guid.NewGuid().ToString("N");
            Events = new RoundEventLog(RoundId);
            Detection = new SensorField(rules.Sensors);
            Simulation = new HuntSimulation(PreparedNavigation, behaviour, movementInputs, 0, seed, Events)
            {
                OwnerCommits = true,
            };
            Visits = biomes != null ? new BiomeVisitTracker(grid, biomes, Simulation.Motion.Position) : null;
            SetPhase(RoundPhase.Confirming, rules.Confirmation);
            Message = "덫이 놓인 굴과 몰이 대상의 시작 굴을 확인해 주세요";
            return true;
        }

        void SetPhase(RoundPhase phase, float seconds)
        {
            Phase = phase;
            Remaining = phaseDuration = seconds;
        }

        internal void Finish(bool won)
        {
            Phase = won ? RoundPhase.Won : RoundPhase.Lost;
            Remaining = 0;
            Events.Record(
                Simulation.Elapsed,
                won ? RoundEventKind.RoundWon : RoundEventKind.RoundLost,
                RoundEventSource.System,
                -1,
                Simulation.Motion.Position,
                $"elapsed:{Elapsed:F2}"
            );
            Result = new RoundResult(
                won,
                Elapsed,
                Simulation.EffectiveStomps,
                Simulation.Navigation.Obstacles.Count,
                LightsUsed,
                Simulation.ObstaclesRegistered
            );
            Message = won ? "덫 굴로 몰아넣었어요!" : "몰이 대상이 다른 굴로 빠져나갔어요.";
            inputs.Clear();
            movementInputs.Clear();
        }

        public float LightRange => rules.LightRange;

        public float LightDistance(PlayerPose pose)
        {
            if (
                Simulation == null
                || !Simulation.Surfaced
                || Simulation.CurrentHole == Simulation.TrapHole
                || !pose.Tracked
            )
                return float.PositiveInfinity;
            var ground = Simulation.Navigation.Holes[Simulation.CurrentHole];
            return Vector3.Distance(new Vector3(ground.x, 0, ground.y), pose.Position);
        }

        public bool IsLightInRange(PlayerPose pose) => LightDistance(pose) <= rules.LightRange;

        public bool CanHitLight(PlayerPose pose)
        {
            if (!IsLightInRange(pose))
                return false;
            var ground = Simulation.Navigation.Holes[Simulation.CurrentHole];
            Vector3 target = new Vector3(ground.x, 0, ground.y);
            Vector3 local = Quaternion.Inverse(pose.Rotation) * (target - pose.Position);
            if (!(local.z > .0001f))
                return false;
            Vector4 clip = pose.Projection * new Vector4(local.x, local.y, -local.z, 1);
            if (!(clip.w > 0))
                return false;
            Vector2 viewport = new Vector2(clip.x / clip.w * .5f + .5f, clip.y / clip.w * .5f + .5f);
            return Mathf.Abs(viewport.x - .5f) <= rules.CentralViewport.x * .5f
                && Mathf.Abs(viewport.y - .5f) <= rules.CentralViewport.y * .5f;
        }

        bool HandleSensor(HuntInput input, out InputReason reason, out int number)
        {
            reason = InputReason.None;
            number = 0;
            SensorInputs++;
            if (input.Kind == HuntInputKind.SensorRequested)
            {
                LastSensorPoint = input.GroundPosition;
                LastSensorAccepted = false;
            }
            if (Phase != RoundPhase.Playing)
            {
                LastSensorResult = "센서: 게임 진행 중에만";
                reason = InputReason.NotPlaying;
                return false;
            }
            if (input.Kind == HuntInputKind.SensorRequested)
            {
                string issue = Detection.PlacementIssue(input.GroundPosition, grid);
                if (issue != null)
                {
                    LastSensorResult = issue;
                    reason = SensorPlacementReason(input.GroundPosition, out number);
                    return false;
                }
                var sensor = Detection.Add(input.GroundPosition, Simulation.Motion.Position);
                LastSensorAccepted = true;
                Events.Record(
                    Simulation.Elapsed,
                    RoundEventKind.SensorPlaced,
                    RoundEventSource.System,
                    sensor.Id,
                    sensor.Position,
                    sensor.Inside ? RoundEventReason.Inside : RoundEventReason.Outside
                );
                Detection.DetectInitialPresence(sensor, Simulation.Elapsed, Events);
                LastSensorResult =
                    $"센서 {sensor.DisplayNumber} 설치" + (sensor.Inside ? " · 대상 감지" : " · 감지 대기");
                reason = sensor.Inside ? InputReason.SensorDetecting : InputReason.SensorWaiting;
                number = sensor.DisplayNumber;
            }
            else
            {
                var sensor = Detection.Find(input.InstallationId);
                if (sensor == null)
                {
                    LastSensorResult = "센서 해제 무시: 이미 해제된 센서예요";
                    return false;
                }
                Detection.Remove(sensor.Id);
                Events.Record(
                    Simulation.Elapsed,
                    RoundEventKind.SensorRemoved,
                    RoundEventSource.System,
                    sensor.Id,
                    sensor.Position
                );
                LastSensorResult = $"센서 {sensor.DisplayNumber} 해제";
            }
            return true;
        }

        bool Flash(HuntInput input)
        {
            if (!LightEnabled || !IsLightInRange(input.Player))
                return false;
            LightsUsed++;
            LightsRemaining--;
            bool hit = CanHitLight(input.Player);
            Events.Record(
                Simulation != null ? Simulation.Elapsed : 0,
                RoundEventKind.FlashUsed,
                RoundEventSource.Light,
                -1,
                input.GroundPosition,
                hit ? RoundEventReason.Hit : RoundEventReason.Miss
            );
            if (hit)
            {
                SetPhase(RoundPhase.Submerging, rules.Submerge);
                Message = "빛 만회 성공 · 다시 땅속으로";
            }
            else
            {
                Message = "빛이 빗나갔어요 · 굴을 화면 중앙에 맞추고 가까이서";
                if (LightsRemaining == 0)
                    Finish(false);
            }
            return true;
        }

        public void Tick(float seconds, bool placementOnly = false)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (placementOnly)
                seconds = 0;
            while (inputs.TryRead(out var input))
            {
                if (placementOnly && !AllowedWhilePlacing(input))
                {
                    input.Cancel("도구 사용 중");
                    continue;
                }
                if (Phase == RoundPhase.Ready || Phase == RoundPhase.Confirming || Finished)
                {
                    input.Complete(false, "현재 입력을 처리하는 단계가 아니에요", InputReason.NotTaken);
                    continue;
                }
                Take(input);
            }
            if (Simulation != null)
                Simulation.Player = Player;
            if (Phase == RoundPhase.Playing)
            {
                Simulation.Tick(0);
                ObserveTrackers();
            }
            while (seconds > .000001f && Phase != RoundPhase.Ready && !Finished)
            {
                if (Phase == RoundPhase.Playing)
                {
                    float before = Simulation.Elapsed;
                    Simulation.Tick(seconds);
                    ObserveTrackers();
                    float used = Simulation.Elapsed - before;
                    Elapsed += used;
                    seconds = Mathf.Max(0, seconds - used);
                    if (!Simulation.Surfaced)
                        break;
                    bool noLight = LightsRemaining == 0 && Simulation.CurrentHole != Simulation.TrapHole;
                    SetPhase(RoundPhase.Emerging, noLight ? rules.NoLightEmergence : rules.Emergence);
                    Message = "몰이 대상이 굴에서 나와요";
                }
                else
                {
                    float dt = Mathf.Min(seconds, Remaining);
                    seconds -= dt;
                    Remaining -= dt;
                    // Item effects run on burrow time only (HuntSimulation.Advance): a surfaced target consumes neither Freeze nor Reveal.
                    if (Phase != RoundPhase.Confirming)
                        Elapsed += dt;
                    if (Remaining > .000001f)
                        continue;
                    EndPhase();
                }
            }
        }

        /// <summary>While a tool is being placed only its own inputs count: a placement by touch, a release by button.</summary>
        static bool AllowedWhilePlacing(HuntInput input)
        {
            bool placing =
                (input.Kind == HuntInputKind.ObstacleRequested || input.Kind == HuntInputKind.SensorRequested)
                && input.Source == HuntInputSource.TouchCorrection;
            bool releasing =
                (
                    input.Kind == HuntInputKind.ObstacleReleaseRequested
                    || input.Kind == HuntInputKind.SensorReleaseRequested
                ) && (input.Source == HuntInputSource.PhoneButton || input.Source == HuntInputSource.Desktop);
            return placing || releasing;
        }

        /// <summary>One input of a running round: the light and the sensors are the round's, the rest goes to the mole while it is hunted.</summary>
        void Take(HuntInput input)
        {
            LastInput = input;
            InputCount++;
            if (input.Kind == HuntInputKind.FlashRequested)
            {
                bool accepted = Flash(input);
                input.Complete(accepted, accepted ? Message : "빛을 사용할 수 없어요");
            }
            else if (
                input.Kind == HuntInputKind.SensorRequested
                || input.Kind == HuntInputKind.SensorReleaseRequested
            )
            {
                bool accepted = HandleSensor(input, out var reason, out int number);
                input.Complete(accepted, LastSensorResult, reason, number);
            }
            else if (input.Kind == HuntInputKind.Stomp)
            {
                Stomps++;
                if (Phase == RoundPhase.Playing)
                    movementInputs.Submit(input);
                else
                    input.Complete(false, "현재 몰이 시간이 아니에요", InputReason.NotPlaying);
            }
            else if (Phase == RoundPhase.Playing)
                movementInputs.Submit(input);
            else
                input.Complete(false, "현재 몰이 시간이 아니에요", InputReason.NotPlaying);
        }

        /// <summary>A timed phase ran out: what comes after it.</summary>
        void EndPhase()
        {
            switch (Phase)
            {
                case RoundPhase.Confirming:
                    Phase = RoundPhase.Playing;
                    Message = "소리로 몰이 대상을 찾아 덫으로 몰아 보세요";
                    break;
                case RoundPhase.Emerging:
                    if (Simulation.CurrentHole == Simulation.TrapHole)
                        Finish(true);
                    else if (LightsRemaining == 0)
                        Finish(false);
                    else
                    {
                        SetPhase(RoundPhase.AwaitingLight, rules.WaitForLight);
                        Message = "나온 굴을 중앙에 맞추고 빛을 눌러 주세요";
                    }
                    break;
                case RoundPhase.AwaitingLight:
                    Finish(false);
                    break;
                case RoundPhase.Submerging:
                    Simulation.ResumeAfterLight(rules.RestoredBreath);
                    Phase = RoundPhase.Playing;
                    Message = "숨 회복 · 몰이를 이어가 주세요";
                    break;
            }
        }
    }
}
