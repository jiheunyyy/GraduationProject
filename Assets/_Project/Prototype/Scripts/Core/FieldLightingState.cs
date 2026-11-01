using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoleHunt.Prototype.Core
{
    public enum FieldLightingMode { Off, Collecting, Default, DefaultLocked }
    /// <summary>Measurement only: a scan snapshot never changes scene lighting.</summary>
    public sealed class FieldLightingState
    {
        public bool Enabled;
        public bool Collecting { get; private set; }
        public bool Locked { get; private set; }
        public FieldLightingMode Mode => !Enabled ? FieldLightingMode.Off : Locked ? FieldLightingMode.DefaultLocked : Collecting ? FieldLightingMode.Collecting : FieldLightingMode.Default;
        struct Sample { public double time; public float? brightness; public Color? color; }
        readonly List<Sample> samples = new List<Sample>();
        double interval = .2, next, resumeAt, pausedAt;
        long? lastTimestamp;
        bool paused;
        public int Count => samples.Count;
        public string Snapshot { get; private set; } = "not-locked";
        public void Begin() { Clear(); Collecting = true; }
        public void Clear()
        { samples.Clear(); interval=.2; next=resumeAt=0; lastTimestamp=null; Locked=Collecting=paused=false; Snapshot="not-locked"; }
        public void Unlock() { if (!Locked) return; Locked=false; Collecting=true; Snapshot="not-locked"; }
        public void Pause(bool value, double now)
        {
            if (Locked)
            {
                // A scan may be locked while paused. Resume must release that flag even while locked.
                if (!value && paused) { paused=false; resumeAt=now+2; next=resumeAt; lastTimestamp=null; }
                return;
            }
            if (value) { if (!paused) pausedAt=now; paused=true; return; }
            if (!paused) return;
            bool collecting=Collecting;
            if (now-pausedAt >= 30) { Clear(); Collecting=collecting; }
            paused=false; resumeAt=now+2; next=resumeAt; lastTimestamp=null;
        }
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        public bool Observe(float? brightness, Color? color, long? timestamp, double now, bool tracked)
        {
            if (!Collecting || Locked || paused || !tracked || now<resumeAt || now<next) return false;
            if (timestamp.HasValue && lastTimestamp.HasValue && timestamp.Value<=lastTimestamp.Value) return false;
            bool b=brightness.HasValue && Finite(brightness.Value) && brightness.Value>=0 && brightness.Value<=1;
            bool c=color.HasValue && Finite(color.Value.r) && Finite(color.Value.g) && Finite(color.Value.b) && color.Value.r>0 && color.Value.g>0 && color.Value.b>0;
            if (!b && !c) return false;
            if (samples.Count>=100)
            {
                // Keep evenly spaced evidence from the full scan, rather than a moving final window.
                for(int i=samples.Count-1;i>=0;i--) if(i%2==1) samples.RemoveAt(i);
                interval*=2;
            }
            samples.Add(new Sample{time=now,brightness=b?brightness:null,color=c?color:null});
            next=now+interval; lastTimestamp=timestamp; return true;
        }
        static float Quantile(List<float> values, float q)
        { values.Sort(); float p=(values.Count-1)*q; int lo=(int)p; return Mathf.Lerp(values[lo],values[Math.Min(lo+1,values.Count-1)],p-lo); }
        public string Summary()
        {
            var b=new List<float>(); var r=new List<float>();var g=new List<float>();var bl=new List<float>();
            double bf=0,bt=0,cf=0,ct=0;
            foreach(var s in samples)
            {
                if(s.brightness.HasValue){if(b.Count==0)bf=s.time;bt=s.time;b.Add(s.brightness.Value);}
                if(s.color.HasValue){if(r.Count==0)cf=s.time;ct=s.time;r.Add(s.color.Value.r);g.Add(s.color.Value.g);bl.Add(s.color.Value.b);}
            }
            float median=b.Count>0?Quantile(b,.5f):float.NaN;
            float iqr=b.Count>0?Quantile(b,.75f)-Quantile(b,.25f):float.NaN;
            string br=b.Count<10||bt-bf<2?"insufficient":median<=.0001f?"zero-median":iqr/median>.5f?"high-spread":"usable";
            float cr=r.Count>0?Quantile(r,.5f):float.NaN,cg=g.Count>0?Quantile(g,.5f):float.NaN,cb=bl.Count>0?Quantile(bl,.5f):float.NaN;
            string co=r.Count<10||ct-cf<2?"insufficient":Mathf.Max(Mathf.Abs(cr-1),Mathf.Max(Mathf.Abs(cg-1),Mathf.Abs(cb-1)))>.25f?"out-of-neutral-range":"usable";
            return FormattableString.Invariant($"samples={Count} interval={interval:F2}s brightness[n={b.Count},span={bt-bf:F1}s,median={median:F3},iqr={iqr:F3},{br}] color[n={r.Count},span={ct-cf:F1}s,median={cr:F3}/{cg:F3}/{cb:F3},{co}] applied=neutral measurement-only");
        }
        public void Lock() { if(Locked)return; Snapshot=Summary();Locked=true;Collecting=false; }
        public static int CullingMask(int portraitLayer) => ~(1 << portraitLayer);
        public static bool CastsShadow(float surfaceAmount) => surfaceAmount>0;
    }
}
