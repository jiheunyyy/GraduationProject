using System;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    [Serializable]
    public sealed class ImpactRules
    {
        public float Sensitivity = 1, AmbientSeconds = 3, WarmupSeconds = 1;
        public float MinimumRms = .008f, NoiseRatio = 3, MotionDiscount = .65f;
        public float MinimumDuration = .01f, MaximumDuration = .16f, QuietSeconds = .035f;
        public float MotionThreshold = .10f, BackThreshold = .7f, BackAxisRatio = .65f;
        public float BackMaximumDuration = .10f, Cooldown = .12f, PairSeconds = .5f, EvidenceSeconds = .15f;
        /// <summary>Slow average of hand motion; a stomp must be a jolt above it, not sustained walking/shaking.</summary>
        public float MotionBaselineSeconds = 1;
        /// <summary>No accelerometer sample this long before a sound means motion is unavailable (sound-only fallback).</summary>
        public float MotionStaleSeconds = 1;
        public int RequiredImpacts = 2;
        /// <summary>How many sounds of one stomp need a coinciding phone jolt. 0 = sound only (old behaviour).</summary>
        public int MotionConfirmedImpacts = 1;
        public void Validate()
        {
            foreach (float v in new[] { Sensitivity, AmbientSeconds, WarmupSeconds, MinimumRms, NoiseRatio,
                MotionDiscount, MinimumDuration, MaximumDuration, QuietSeconds, MotionThreshold, BackThreshold,
                BackAxisRatio, BackMaximumDuration, Cooldown, PairSeconds, EvidenceSeconds, MotionBaselineSeconds, MotionStaleSeconds })
                if (float.IsNaN(v) || float.IsInfinity(v) || v <= 0) throw new ArgumentException("Invalid impact settings");
            if (MaximumDuration < MinimumDuration || PairSeconds <= Cooldown || RequiredImpacts < 1 || RequiredImpacts > 2
                || MotionConfirmedImpacts < 0 || MotionConfirmedImpacts > 2
                || MotionDiscount > 1 || BackAxisRatio > 1) throw new ArgumentException("Invalid impact timing/settings");
        }
    }

    /// <summary>Everything the detector knew when it judged one short sound. Logged on the phone for tuning.</summary>
    public struct ImpactRecord
    {
        public int Index;
        public double Time;
        public float Peak, Threshold, Ambient, Duration;
        public float MotionPeak, MotionBaseline, MotionLag;
        public bool MotionAvailable, MotionConfirmed, Accepted, Stomp;
        public string Reason;
        public override string ToString() =>
            $"#{Index} t={Time:F2}s 소리 최고 {Peak:F4} / 기준 {Threshold:F4} (주변 {Ambient:F4}, x{(Ambient > 0 ? Peak / Ambient : 0):F1}) 길이 {Duration * 1000:F0}ms · " +
            (MotionAvailable ? $"흔들림 최고 {MotionPeak:F3}g (평소 {MotionBaseline:F3}g, 시차 {MotionLag * 1000:+0;-0}ms) {(MotionConfirmed ? "동반" : "부족")}" : "가속도 없음") +
            $" → {(Stomp ? "발 구르기 인정" : Accepted ? "충격음 인정" : "제외")} · {Reason}";
    }

    /// <summary>Timestamped features only. No device, permission, audio recording or game state dependencies.</summary>
    public sealed class ImpactDetector
    {
        readonly ImpactRules rules;
        double started = double.NaN, lastMotion = -100, lastMic = -100, lastBack = -100, lastMotionSample = -100;
        double micStart, micLastLoud, micPeakTime, backStart, previousBack = -100;
        bool micActive, micLong, backActive, backLong;
        float micPeak, micBaseThreshold;
        // A sound is judged once the motion window after its peak has been received.
        bool pending; ImpactRecord pendingRecord; bool pendingStrong;
        double previousImpact = -100; bool previousConfirmed;
        // About 2.5 s of 100 Hz accelerometer jolts (magnitude above the slow baseline).
        readonly double[] motionTimes = new double[256];
        readonly float[] motionSpikes = new float[256];
        int motionCursor, motionCount;
        public float Ambient { get; private set; } = .001f;
        public float Threshold { get; private set; }
        public float Rms { get; private set; }
        public float Motion { get; private set; }
        public float MotionBaseline { get; private set; }
        public int MicrophoneEvents { get; private set; }
        public int BackEvents { get; private set; }
        public int MicImpacts { get; private set; }
        public int BackImpacts { get; private set; }
        public int Judged { get; private set; }
        public string Decision { get; private set; } = "주변 소음 측정 중";
        public ImpactRecord Last { get; private set; }
        public event Action<ImpactRecord> Recorded;
        public ImpactDetector(ImpactRules rules) { rules.Validate(); this.rules = rules; }
        public void MotionSample(Vector3 acceleration, double time, float duration)
        {
            Motion = acceleration.magnitude;
            float spike = Mathf.Max(0, Motion - MotionBaseline);
            // Short jolts cannot immediately raise the baseline; sustained shaking does.
            MotionBaseline = Mathf.Lerp(MotionBaseline, Mathf.Min(Motion, MotionBaseline * 2 + .02f),
                1 - Mathf.Exp(-Mathf.Max(duration, .001f) / rules.MotionBaselineSeconds));
            motionTimes[motionCursor] = time; motionSpikes[motionCursor] = spike;
            motionCursor = (motionCursor + 1) % motionTimes.Length; motionCount = Mathf.Min(motionCount + 1, motionTimes.Length);
            lastMotionSample = Math.Max(lastMotionSample, time);
            if (spike >= rules.MotionThreshold) lastMotion = time;
            float axis = Mathf.Abs(acceleration.z);
            bool high = axis >= rules.BackThreshold / rules.Sensitivity && axis >= Motion * rules.BackAxisRatio;
            if (high)
            {
                if (!backActive) { backActive = true; backLong = false; backStart = time; }
                if (time - backStart > rules.BackMaximumDuration) backLong = true;
            }
            else if (backActive)
            {
                backActive = false;
                if (!backLong && time - backStart <= rules.BackMaximumDuration && time - lastBack >= rules.Cooldown)
                {
                    lastBack = time; BackImpacts++;
                    if (PairBack(time)) { BackEvents++; Decision = "뒷면 톡톡 인정"; }
                    else Decision = "톡 1회 · 다음 입력 대기";
                }
                else Decision = "긴 흔들림 제외";
            }
        }
        public void MicrophoneSample(float rms, double time, float duration)
        {
            if (float.IsNaN(rms) || float.IsInfinity(rms) || duration <= 0) return;
            if (double.IsNaN(started)) started = time;
            Rms = Mathf.Max(0, rms);
            float alpha = 1 - Mathf.Exp(-duration / rules.AmbientSeconds);
            bool warm = time - started < rules.WarmupSeconds;
            float baseThreshold = Mathf.Max(rules.MinimumRms, Ambient * rules.NoiseRatio) / rules.Sensitivity;
            bool assisted = Math.Abs(time - lastMotion) <= rules.EvidenceSeconds;
            Threshold = baseThreshold * (assisted ? rules.MotionDiscount : 1);
            // Continuous sound updates the floor; isolated impact peaks cannot immediately raise it.
            Ambient = Mathf.Lerp(Ambient, warm ? Rms : Mathf.Min(Rms, Mathf.Max(.002f, Ambient * 2)),
                warm ? 1 - Mathf.Exp(-duration / .2f) : alpha);
            if (warm) { Decision = "주변 소음 측정 중 · 잠시 조용히"; return; }
            Resolve(time);
            if (Rms >= baseThreshold * rules.MotionDiscount)
            {
                if (!micActive) { micActive = true; micLong = false; micStart = time; micPeak = 0; micBaseThreshold = baseThreshold; }
                micLastLoud = time;
                if (Rms > micPeak) { micPeak = Rms; micPeakTime = time; }
                if (time - micStart + duration > rules.MaximumDuration) micLong = true;
            }
            else if (micActive && time - micLastLoud >= rules.QuietSeconds)
            {
                micActive = false;
                float length = (float)(micLastLoud - micStart) + duration;
                var record = new ImpactRecord { Time = micPeakTime, Peak = micPeak, Threshold = micBaseThreshold, Ambient = Ambient, Duration = length };
                if (micLong) Reject(record, "긴 소리 (말소리·음악 등 지속음)");
                else if (length + .00001f < rules.MinimumDuration) Reject(record, "너무 짧은 소리");
                else if (time - lastMic < rules.Cooldown) Reject(record, "직전 소리와 너무 가까움");
                else
                {
                    lastMic = time;
                    Resolve(double.PositiveInfinity); // At most one sound waits for its motion window.
                    pending = true; pendingRecord = record; pendingStrong = micPeak >= micBaseThreshold;
                    Decision = "충격음 감지 · 휴대폰 흔들림 확인 중";
                    Resolve(time);
                }
            }
        }
        /// <summary>Judges a waiting sound once motion up to EvidenceSeconds after its peak can have arrived.</summary>
        public void Resolve(double time)
        {
            if (!pending || time < pendingRecord.Time + rules.EvidenceSeconds) return;
            pending = false;
            var r = pendingRecord;
            FillMotion(ref r);
            if (!pendingStrong && !(r.MotionAvailable && r.MotionConfirmed)) { Reject(r, "약한 소리 + 흔들림 없음"); return; }
            r.Accepted = true; MicImpacts++;
            int need = Mathf.Min(rules.MotionConfirmedImpacts, rules.RequiredImpacts);
            int confirmed = r.MotionConfirmed ? 1 : 0;
            if (rules.RequiredImpacts == 1)
            {
                r.Stomp = confirmed >= need;
                r.Reason = r.Stomp ? "단일 충격" : "흔들림 없는 소리 · 주변 소음으로 판단";
            }
            else if (r.Time - previousImpact <= rules.PairSeconds)
            {
                int total = confirmed + (previousConfirmed ? 1 : 0);
                r.Stomp = total >= need;
                r.Reason = r.Stomp ? $"2회 연속 · 흔들림 동반 {total}/{need}" : $"소리 2회지만 흔들림 동반 {total}/{need} · 주변 소음으로 판단";
                // A rejected pair keeps the newer sound so a real stomp right after it can still pair.
                previousImpact = r.Stomp ? -100 : r.Time; previousConfirmed = !r.Stomp && r.MotionConfirmed;
            }
            else
            {
                previousImpact = r.Time; previousConfirmed = r.MotionConfirmed;
                r.Reason = "1회 · 다음 충격 대기";
            }
            if (r.Stomp) MicrophoneEvents++;
            if (!r.MotionAvailable) r.Reason += " (가속도 없음 · 소리만 판정)";
            Decision = r.Stomp ? "발 구르기 인정" : r.Reason;
            Emit(r);
        }
        void FillMotion(ref ImpactRecord r)
        {
            r.MotionAvailable = lastMotionSample >= r.Time - rules.MotionStaleSeconds;
            r.MotionBaseline = MotionBaseline; r.MotionPeak = 0; r.MotionLag = 0;
            for (int i = 0; i < motionCount; i++)
            {
                double dt = motionTimes[i] - r.Time;
                if (Math.Abs(dt) <= rules.EvidenceSeconds && motionSpikes[i] > r.MotionPeak) { r.MotionPeak = motionSpikes[i]; r.MotionLag = (float)dt; }
            }
            r.MotionConfirmed = !r.MotionAvailable || r.MotionPeak >= rules.MotionThreshold;
        }
        void Reject(ImpactRecord r, string reason) { if (!r.MotionAvailable && r.MotionPeak == 0) FillMotion(ref r); r.Reason = reason; Decision = "제외 · " + reason; Emit(r); }
        void Emit(ImpactRecord r) { r.Index = ++Judged; Last = r; Recorded?.Invoke(r); }
        bool PairBack(double time)
        {
            if (time - previousBack <= rules.PairSeconds) { previousBack = -100; return true; }
            previousBack = time; return false;
        }
    }
}
