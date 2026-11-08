using System;
using System.Collections.Generic;
using System.Linq;

namespace MoleHunt.Prototype.Core
{
    [Serializable] public sealed class ActionCharges
    {
        public const int Maximum=5, RefillSeconds=3600;
        public int current=Maximum;
        public long lastRefillUtc;
        public void Refresh(long now)
        {
            current=Math.Max(0,Math.Min(Maximum,current));
            if(lastRefillUtc<=0 || now<lastRefillUtc || current==Maximum){lastRefillUtc=now;return;}
            long steps=(now-lastRefillUtc)/RefillSeconds;
            if(steps<=0)return;
            current=(int)Math.Min(Maximum,current+steps);
            lastRefillUtc=current==Maximum?now:lastRefillUtc+steps*RefillSeconds;
        }
        public bool TrySpend(long now){Refresh(now);if(current==0)return false;current--;return true;}
        public long SecondsToNextCharge(long now){Refresh(now);return current==Maximum?0:Math.Max(0,RefillSeconds-(now-lastRefillUtc));}
    }
    [Serializable] public sealed class MonsterCodexEntry
    { public string monsterId,firstSeenUtc; public int seen,captured,defeated; }
    [Serializable] public sealed class PlayerProgressData
    {
        public int formatVersion=2,totalExperience,bossStagesCleared;
        public List<string> grantedSources=new List<string>(),knownRecipeIds=new List<string>(),craftedSpellIds=new List<string>();
        public List<MonsterCodexEntry> codex=new List<MonsterCodexEntry>();
        public ActionCharges explorationCharges=new ActionCharges(),bossCharges=new ActionCharges();
    }
    public enum ProgressEventKind { Experience, Seen, Captured, Defeated, BossStage, ExplorationSpend, BossSpend }
    public readonly struct ProgressEvent
    {
        public readonly string Id,MonsterId; public readonly int Value; public readonly long Time; public readonly ProgressEventKind Kind;
        public ProgressEvent(string id,ProgressEventKind kind,int value,long time,string monsterId=null)
        {Id=id;Kind=kind;Value=value;Time=time;MonsterId=monsterId;}
    }
    public readonly struct ExperienceGrant
    {
        public readonly bool Changed; public readonly int Experience,LevelBefore,LevelAfter;
        public bool LeveledUp=>LevelAfter>LevelBefore;
        public ExperienceGrant(bool changed,int xp,int before,int after){Changed=changed;Experience=xp;LevelBefore=before;LevelAfter=after;}
    }
    public sealed class PlayerProgress
    {
        readonly int[] thresholds; readonly int baseHealth,healthPerLevel;
        public PlayerProgressData Data {get;}
        public int Level=>1+thresholds.Skip(1).Count(x=>Data.totalExperience>=x);
        public bool AtMaxLevel=>Level==thresholds.Length;
        public int ExperienceIntoLevel=>Data.totalExperience-thresholds[Level-1];
        public int ExperienceToNextLevel=>AtMaxLevel?0:thresholds[Level]-thresholds[Level-1];
        public int Health=> (int)Math.Min(int.MaxValue,(long)baseHealth+(long)(Level-1)*healthPerLevel);
        public PlayerProgress(PlayerProgressData data,int[] levels,int health=100,int perLevel=10)
        {
            if(levels==null || levels.Length==0 || levels[0]!=0 || health<1 || perLevel<0)throw new ArgumentException("Invalid progression rules");
            for(int i=1;i<levels.Length;i++)if(levels[i]<=levels[i-1])throw new ArgumentException("Thresholds must increase");
            thresholds=(int[])levels.Clone();baseHealth=health;healthPerLevel=perLevel;Data=data??new PlayerProgressData();
            if(Data.formatVersion>2 || Data.totalExperience<0 || Data.bossStagesCleared<0)throw new ArgumentException("Invalid progress data");
            Data.grantedSources=Data.grantedSources??new List<string>();Data.codex=Data.codex??new List<MonsterCodexEntry>();
            Data.knownRecipeIds=Data.knownRecipeIds??new List<string>();Data.craftedSpellIds=Data.craftedSpellIds??new List<string>();
            Data.explorationCharges=Data.explorationCharges??new ActionCharges();Data.bossCharges=Data.bossCharges??new ActionCharges();Data.formatVersion=2;
            if(Data.codex.Any(x=>x==null||string.IsNullOrWhiteSpace(x.monsterId)||x.seen<0||x.captured<0||x.defeated<0)
                ||Data.codex.Select(x=>x.monsterId).Distinct().Count()!=Data.codex.Count)throw new ArgumentException("Invalid codex data");
        }
        public ExperienceGrant Apply(ProgressEvent e,bool replay=false)
        {
            if(string.IsNullOrWhiteSpace(e.Id)||e.Value<0||!Enum.IsDefined(typeof(ProgressEventKind),e.Kind))throw new ArgumentException("Invalid reward");
            int before=Level,old=Data.totalExperience;
            if(Data.grantedSources.Contains(e.Id))return new ExperienceGrant(false,0,before,before);
            if(e.Kind==ProgressEventKind.ExplorationSpend || e.Kind==ProgressEventKind.BossSpend)
            {
                var charges=e.Kind==ProgressEventKind.BossSpend?Data.bossCharges:Data.explorationCharges;
                if(!charges.TrySpend(e.Time) && !replay)return new ExperienceGrant(false,0,before,before);
            }
            else if(e.Kind==ProgressEventKind.Experience)Data.totalExperience=(int)Math.Min(int.MaxValue,(long)old+e.Value);
            else if(e.Kind==ProgressEventKind.BossStage)Data.bossStagesCleared=Math.Max(Data.bossStagesCleared,e.Value);
            else
            {
                if(string.IsNullOrWhiteSpace(e.MonsterId))throw new ArgumentException("Monster ID required");
                var entry=Data.codex.Find(x=>x.monsterId==e.MonsterId);
                if(entry==null){entry=new MonsterCodexEntry{monsterId=e.MonsterId,firstSeenUtc=DateTimeOffset.FromUnixTimeSeconds(e.Time).UtcDateTime.ToString("O")};Data.codex.Add(entry);}
                if(e.Kind==ProgressEventKind.Seen)entry.seen++;else if(e.Kind==ProgressEventKind.Captured)entry.captured++;else entry.defeated++;
            }
            Data.grantedSources.Add(e.Id);return new ExperienceGrant(true,Data.totalExperience-old,before,Level);
        }
    }
}
