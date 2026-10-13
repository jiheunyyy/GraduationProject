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
        public int RequiredImpacts = 2;
        public void Validate()
        {
            foreach (float v in new[] { Sensitivity, AmbientSeconds, WarmupSeconds, MinimumRms, NoiseRatio,
                MotionDiscount, MinimumDuration, MaximumDuration, QuietSeconds, MotionThreshold, BackThreshold,
                BackAxisRatio, BackMaximumDuration, Cooldown, PairSeconds, EvidenceSeconds })
                if (float.IsNaN(v) || float.IsInfinity(v) || v <= 0) throw new ArgumentException("Invalid impact settings");
            if (MaximumDuration < MinimumDuration || PairSeconds <= Cooldown || RequiredImpacts < 1 || RequiredImpacts > 2
                || MotionDiscount > 1 || BackAxisRatio > 1) throw new ArgumentException("Invalid impact timing/settings");
        }
    }

    /// <summary>Timestamped features only. No device, permission, audio recording or game state dependencies.</summary>
    public sealed class ImpactDetector
    {
        readonly ImpactRules rules;
        double started = double.NaN, lastMotion = -100, lastMic = -100, lastBack = -100;
        double micStart, micLastLoud, micPeakTime, backStart, previousMic = -100, previousBack = -100;
        bool micActive, micLong, backActive, backLong;
        float micPeak, micBaseThreshold;
        public float Ambient { get; private set; } = .001f;
        public float Threshold { get; private set; }
        public float Rms { get; private set; }
        public float Motion { get; private set; }
        public int MicrophoneEvents { get; private set; }
        public int BackEvents { get; private set; }
        public int MicImpacts { get; private set; }
        public int BackImpacts { get; private set; }
        public string Decision { get; private set; } = "주변 소음 측정 중";
        public ImpactDetector(ImpactRules rules) { rules.Validate(); this.rules = rules; }
        public void MotionSample(Vector3 acceleration, double time, float duration)
        {
            Motion = acceleration.magnitude;
            if (Motion >= rules.MotionThreshold) lastMotion = time;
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
                    if (Pair(ref previousBack, time, 2)) { BackEvents++; Decision = "뒷면 톡톡 인정"; }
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
                bool enough = micPeak >= micBaseThreshold ||
                    Math.Abs(lastMotion - micPeakTime) <= rules.EvidenceSeconds && micPeak >= micBaseThreshold * rules.MotionDiscount;
                if (enough && !micLong && length + .00001f >= rules.MinimumDuration && time - lastMic >= rules.Cooldown)
                {
                    lastMic = time; MicImpacts++;
                    if (Pair(ref previousMic, time, rules.RequiredImpacts)) { MicrophoneEvents++; Decision = "발 구르기 인정"; }
                    else Decision = "충격음 1회 · 다음 입력 대기";
                }
                else Decision = "기준 미달/긴 소리/너무 빠른 입력 제외";
            }
        }
        bool Pair(ref double previous, double time, int count)
        {
            if (count == 1 || time - previous <= rules.PairSeconds)
            { previous = -100; return true; }
            previous = time; return false;
        }
    }
}
