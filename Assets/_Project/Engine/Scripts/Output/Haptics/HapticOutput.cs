using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public sealed class HapticOutput : MonoBehaviour
    {
        GameSettings settings;
        IHapticDevice device;
        AudioSource testAudio;
        AudioClip[] tones;
        bool paused,
            focused = true;
        double until;
        public AudioOutput MovementAudio { get; set; }
        public float CurrentStrength { get; private set; }
        double nextPulse;

        /// <summary>
        /// Vibration strength from the movement sound's distance gain (the same value that sets its volume),
        /// so vibration tracks distance exactly regardless of direction, material loop or the clip's own loudness.
        /// `envelope` (0–1) is an optional future hook for a mono clip's loudness pattern; 1 = distance only.
        /// </summary>
        public static float GainStrength(float distanceGain, float maximum, float envelope = 1) =>
            float.IsNaN(distanceGain) || float.IsInfinity(distanceGain) || float.IsNaN(envelope)
                ? 0
                : Mathf.Clamp01(distanceGain) * Mathf.Clamp01(envelope) * Mathf.Clamp01(maximum);

        public bool Available => device?.Available ?? false;
        public bool AmplitudeControl => device?.AmplitudeControl ?? false;
        public string DeviceStatus => device?.Status ?? "초기화 대기";
        public string Message { get; private set; } = "재질 버튼을 눌러 시험해 주세요.";
        public float TestDistance = .2f;
        public bool RepeatTest,
            WithSound;

        /// <summary>Player setting: game vibration off. Diagnostic tests still vibrate.</summary>
        public bool Muted;
        public bool Diagnostic { get; private set; }
        public bool Playing { get; private set; }
        public bool HardwareRequested { get; private set; }
        public FloorMaterial Material { get; private set; }
        public HapticPattern Pattern { get; private set; }
        public int Cycles { get; private set; }
        public float SnapshotDistance { get; private set; }
        public float NextStrength =>
            HapticPattern.DistanceStrength(
                TestDistance,
                settings.hapticNearDistance,
                settings.hapticFarDistance,
                settings.maximumHapticAmplitude
            );
        public AudioSource TestAudio => testAudio;
        bool Foreground => !paused && (Application.isEditor || focused);

        public void Initialize(GameSettings configuration, IHapticDevice injected = null)
        {
            settings = configuration;
            device = injected ?? new AndroidHapticDevice();
            TestDistance = settings.hapticNearDistance;
            testAudio = gameObject.AddComponent<AudioSource>();
            testAudio.playOnAwake = false;
            testAudio.spatialBlend = 0;
            testAudio.spatialize = false;
            testAudio.volume = settings.uiVolume;
            tones = new AudioClip[FloorMaterials.Count];
            foreach (FloorMaterial m in Enum.GetValues(typeof(FloorMaterial)))
                try
                {
                    tones[(int)m] = CreateTone(m);
                }
                catch (Exception e)
                {
                    Message = "시험 소리 생성 실패: " + e.Message;
                }
        }

        AudioClip CreateTone(FloorMaterial material)
        {
            var feedback = settings.Feedback(material);
            var shape = new HapticPattern(feedback.vibrationMilliseconds, feedback.vibrationAmplitudes, 1);
            const int rate = 24000;
            var data = new float[(int)(shape.Seconds * rate)];
            int cursor = 0;
            for (int s = 0; s < shape.Count; s++)
            {
                int count = (int)(shape.Duration(s) * rate / 1000);
                float level = shape.Amplitude(s) / 255f;
                for (int j = 0; j < count && cursor < data.Length; j++, cursor++)
                    data[cursor] =
                        .15f
                        * level
                        * Mathf.Sin(2 * Mathf.PI * (180 + (int)material * 85) * cursor / rate)
                        * Mathf.Min(1, Mathf.Min(j, count - j) / 100f);
            }
            var clip = AudioClip.Create("Temporary haptic test " + material, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Test(FloorMaterial material)
        {
            Stop("새 진동 시험");
            if (!Foreground || !isActiveAndEnabled)
            {
                Message = "앱 활성 상태에서 시험해 주세요.";
                return;
            }
            Diagnostic = true;
            StartCycle(material, TestDistance, Time.realtimeSinceStartupAsDouble, WithSound);
        }

        void StartCycle(FloorMaterial material, float distance, double now, bool sound)
        {
            try
            {
                var feedback = settings.Feedback(material);
                if (feedback == null)
                    throw new ArgumentException("No pattern for the material");
                var pattern = new HapticPattern(
                    feedback.vibrationMilliseconds,
                    feedback.vibrationAmplitudes,
                    HapticPattern.DistanceStrength(
                        distance,
                        settings.hapticNearDistance,
                        settings.hapticFarDistance,
                        settings.maximumHapticAmplitude
                    )
                );
                Pattern = pattern;
                SnapshotDistance = distance;
                Material = material;
                HardwareRequested = device.Play(pattern);
                Playing = true;
                until = now + pattern.Seconds;
                Cycles++;
                if (sound)
                {
                    testAudio.clip = feedback.movementLoop ? feedback.movementLoop : tones[(int)material];
                    testAudio.Play();
                }
                Message =
                    pattern.Silent ? "거리 범위 밖 · 진동 0"
                    : HardwareRequested ? "진동 API 요청 전달 · 실제 느낌은 폰에서 확인"
                    : "패턴 미리보기 · 실제 진동 요청 없음";
            }
            catch (Exception e)
            {
                Stop("패턴 오류: " + e.Message);
            }
        }

        void Update()
        {
            if (!Diagnostic)
                return;
            if (!Foreground)
            {
                Stop("앱 비활성 · 시험 중지");
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (Playing && now < until)
                return;
            Playing = false;
            HardwareRequested = false;
            testAudio.Stop();
            if (RepeatTest)
                StartCycle(Material, TestDistance, now, WithSound);
            else
            {
                Diagnostic = false;
                Message = "1회 시험 완료";
            }
        }

        public void Present(HuntRound round, FloorGrid grid, bool tracking, bool frozen, double now)
        {
            if (Diagnostic)
                return;
            if (Muted)
            {
                if (Playing)
                    Stop("설정 · 진동 끔");
                return;
            }
            bool moving =
                Foreground
                && isActiveAndEnabled
                && tracking
                && !frozen
                && round?.Phase == RoundPhase.Playing
                && round.Simulation.Moving;
            if (!moving)
            {
                if (Playing)
                    Stop("이동/추적 중지 · 진동 끔");
                return;
            }
            var position = round.Simulation.Motion.Position;
            var material = grid.MaterialAt(position);
            LogMoleMaterial(grid, position, material, now);
            PresentDistance(material, Vector2.Distance(round.Player.Ground, position), now);
        }

        // Pulses while the movement sound plays; strength follows its distance gain. Amplitude-capable devices
        // refresh every 100 ms, others pulse more often the closer the mole is.
        public void PresentDistance(FloorMaterial material, float distance, double now)
        {
            if (Diagnostic)
                return;
            if (Muted)
            {
                if (Playing)
                    Stop("설정 · 진동 끔");
                return;
            }
            if (
                !Foreground
                || !isActiveAndEnabled
                || !MovementAudio
                || !MovementAudio.MovementPlaying
                || AudioListener.pause
            )
            {
                Stop("이동 소리 대기");
                return;
            }
            if (now < nextPulse)
                return;
            CurrentStrength = GainStrength(MovementAudio.DistanceGain, settings.maximumHapticAmplitude);
            if (CurrentStrength < .005f)
            {
                Stop("거리 밖 · 진동 끔");
                return;
            }
            Material = material;
            SnapshotDistance = distance;
            Pattern = new HapticPattern(new[] { 35 }, new[] { 1f }, CurrentStrength);
            HardwareRequested = device.Play(Pattern);
            Playing = true;
            Cycles++;
            nextPulse =
                now
                + (
                    AmplitudeControl
                        ? .1
                        : Mathf.Lerp(1.6f, .25f, CurrentStrength / Mathf.Max(.001f, settings.maximumHapticAmplitude))
                );
            Message = $"거리 {distance:F2}m · 거리 음량 {MovementAudio.DistanceGain:P0} · 진동 {CurrentStrength:P0}";
        }

        FloorGrid loggedGrid;
        FloorMaterial? loggedMaterial;
        double nextMaterialLog;

        // Which scanned cell (and its camera colour) chose the sound/vibration under the moving mole.
        void LogMoleMaterial(FloorGrid grid, Vector2 position, FloorMaterial material, double now)
        {
            if (grid != loggedGrid)
            {
                loggedGrid = grid;
                loggedMaterial = null;
            }
            if (loggedMaterial == material || now < nextMaterialLog)
                return;
            loggedMaterial = material;
            nextMaterialLog = now + .5;
            int index = grid.Index(position);
            var cell = index >= 0 ? grid[index] : default;
            string source =
                index < 0 || !cell.Observed ? "미관측 칸 → 기본 흙"
                : settings.virtualMaterialZones ? "가상 구역(카메라 색 아님)"
                : "카메라 색 규칙";
            DeviceLog.Detail(
                $"[MoleMaterial] mole=({position.x:F2}, {position.y:F2})m cell={index} {(cell.Observed ? FloorMaterials.Rgb(cell.Color) : "RGB 없음")} → {material}({FloorMaterials.Korean(material)}) · {source} · 진동/소리 패턴 {material}"
            );
        }

        public void PresentMaterial(FloorMaterial material, float distance, double now)
        {
            if (Muted || !Foreground || !isActiveAndEnabled || Diagnostic || (Playing && now < until))
                return;
            Playing = false;
            HardwareRequested = false;
            StartCycle(material, distance, now, false);
        }

        public void Stop(string reason)
        {
            device?.Stop();
            if (testAudio)
                testAudio.Stop();
            Playing = HardwareRequested = Diagnostic = false;
            Message = reason;
            CurrentStrength = 0;
            nextPulse = 0;
        }

        void OnApplicationPause(bool value)
        {
            paused = value;
            if (value)
                Stop("백그라운드 · 진동 중지");
        }

        void OnApplicationFocus(bool value)
        {
            focused = value;
            if (!value)
                Stop("앱 포커스 해제 · 진동 중지");
        }

        void OnDisable() => Stop("출력 비활성 · 진동 중지");

        void OnDestroy()
        {
            device?.Dispose();
            if (tones != null)
                foreach (var clip in tones)
                    if (clip)
                        Destroy(clip);
        }
    }
}
