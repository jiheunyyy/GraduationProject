using System;
using System.Collections.Generic;
using System.IO;
using MoleHunt.Prototype.Core;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SignalHunter
{
    /// <summary>Owns pending events as well as disk state; recovery always replaces the live model.</summary>
    public sealed class ProgressStore
    {
        public string Path {get;}
        readonly int[] levels; readonly int health,perLevel;
        readonly List<ProgressEvent> pending=new List<ProgressEvent>();
        public readonly Dictionary<string,ExperienceGrant> Results=new Dictionary<string,ExperienceGrant>();
        public PlayerProgress Player {get;private set;}
        public bool CanWrite {get;private set;}
        public bool HasUnsaved {get;private set;}
        /// <summary>Charges may only be spent while the disk state is known and fully written; otherwise a fresh
        /// in-memory profile would hand out the full budget again and recovery could only honour the overspend.</summary>
        public bool CanSpend=>CanWrite&&!HasUnsaved;
        public string LastError {get;private set;}
        bool mainValid;
        // A corrupt file is archived once per store instance; Read() runs every retry while the store cannot write.
        bool mainArchived,backupArchived;
        public ProgressStore(string directory,int[] thresholds,int baseHealth=100,int healthPerLevel=10)
        {
            Path=System.IO.Path.Combine(directory,"progress.json");levels=(int[])thresholds.Clone();health=baseHealth;perLevel=healthPerLevel;
            Player=new PlayerProgress(Read(),levels,health,perLevel);
        }
        PlayerProgressData Parse(string json,out bool migrated)
        {
            migrated=false;
            JObject document;
            try { document=JObject.Parse(json,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error}); }
            catch(JsonException e) { throw new FormatException("진행도 JSON 형식 오류",e); }
            var version=document["formatVersion"];
            if(version==null||version.Type!=JTokenType.Integer)throw new FormatException("진행도 버전 없음");
            // Future schemas may rename or change every field other than their version header.
            if(version.Value<long>()>PlayerProgressData.CurrentVersion)throw new NotSupportedException("더 새로운 버전의 진행도입니다.");
            if(version.Value<long>()<1)throw new FormatException("지원하지 않는 진행도 버전입니다.");
            var experience=document["totalExperience"];
            if(experience==null||experience.Type!=JTokenType.Integer||experience.Value<long>()<0||experience.Value<long>()>int.MaxValue)
                throw new FormatException("진행도 경험치 값 오류");
            var gold=document["gold"];
            if((version.Value<long>()>=4||gold!=null)&&(gold==null||gold.Type!=JTokenType.Integer||gold.Value<long>()<0))
                throw new FormatException("진행도 골드 값 오류");
            // JsonUtility silently falls back to defaults on a type mismatch, which would then be saved over the
            // original and its backup. Known fields present in a supported version must carry their declared shape.
            foreach(var name in new[]{"grantedSources","knownRecipeIds","craftedSpellIds","codex"})
                if(document[name] is JToken list && list.Type!=JTokenType.Null && list.Type!=JTokenType.Array)throw new FormatException("진행도 필드 형식 오류: "+name);
            foreach(var name in new[]{"inventory","explorationCharges","bossCharges"})
                if(document[name] is JToken obj && obj.Type!=JTokenType.Null && obj.Type!=JTokenType.Object)throw new FormatException("진행도 필드 형식 오류: "+name);
            if(document["bossStagesCleared"] is JToken stages && stages.Type!=JTokenType.Integer)throw new FormatException("진행도 필드 형식 오류: bossStagesCleared");
            var data=JsonUtility.FromJson<PlayerProgressData>(json);
            new PlayerProgress(data,levels,health,perLevel);
            migrated=version.Value<long>()<PlayerProgressData.CurrentVersion;
            return data;
        }
        PlayerProgressData Read()
        {
            CanWrite=false;mainValid=false;
            try
            {
                if(File.Exists(Path))
                {
                    string json=File.ReadAllText(Path);
                    try{var value=Parse(json,out bool migrated);CanWrite=mainValid=true;HasUnsaved=migrated;LastError=null;mainArchived=backupArchived=false;return value;}
                    catch(NotSupportedException){throw;}
                    catch(ArgumentException){ArchiveMain();}
                    catch(FormatException){ArchiveMain();}
                }
                if(File.Exists(Path+".bak"))
                {
                    string json=File.ReadAllText(Path+".bak");
                    try{var value=Parse(json,out _);CanWrite=true;HasUnsaved=true;mainArchived=backupArchived=false;return value;}
                    catch(NotSupportedException){throw;}
                    catch(ArgumentException){ArchiveBackup();}
                    catch(FormatException){ArchiveBackup();}
                }
                CanWrite=true;HasUnsaved=File.Exists(Path);return null;
            }
            catch(Exception e){LastError=e.Message;return null;}
        }
        void ArchiveMain(){if(mainArchived)return;File.Copy(Path,Path+".corrupt-"+Guid.NewGuid().ToString("N"));mainArchived=true;}
        void ArchiveBackup(){if(backupArchived)return;File.Copy(Path+".bak",Path+".bak.corrupt-"+Guid.NewGuid().ToString("N"));backupArchived=true;}
        /// <summary>Drops result-screen entries whose IDs start with any of the prefixes (the screens that showed them are gone).</summary>
        public void ForgetResults(params string[] prefixes)
        {
            var stale=new List<string>();
            foreach(var id in Results.Keys)foreach(var prefix in prefixes)if(id.StartsWith(prefix,StringComparison.Ordinal)){stale.Add(id);break;}
            foreach(var id in stale)Results.Remove(id);
        }
        public ExperienceGrant Apply(ProgressEvent e)
        {
            var result=Player.Apply(e);if(!result.Changed)return result;
            Results[e.Id]=result;pending.Add(e);HasUnsaved=true;
            if(CanWrite)Save();return result;
        }
        public bool Retry()
        {
            if(!CanWrite)
            {
                var disk=Read();if(!CanWrite)return false;
                var merged=new PlayerProgress(disk,levels,health,perLevel);
                // A result screen that is still open keeps the text it showed; only IDs never shown get the merged outcome.
                foreach(var e in pending){var result=merged.Apply(e,true);if(!Results.ContainsKey(e.Id))Results[e.Id]=result;}
                Player=merged;HasUnsaved=true;
            }
            return !HasUnsaved || Save();
        }
        public CraftStatus CraftAvailability(CraftRecipe recipe)
            => !CanWrite||HasUnsaved?CraftStatus.StorageUnavailable:recipe.Check(Player.Data);

        PlayerProgress Candidate()=>new PlayerProgress(JsonUtility.FromJson<PlayerProgressData>(JsonUtility.ToJson(Player.Data)),levels,health,perLevel);
        bool Commit(PlayerProgress candidate)
        {
            if(!Write(candidate.Data))return false;
            Player=candidate;return true;
        }
        public EquipStatus TryEquip(string slotId,string itemId)
        {
            if(!CanWrite||HasUnsaved)return EquipStatus.StorageUnavailable;
            var candidate=Candidate();
            var result=Equipment.Apply(candidate.Data.inventory,slotId,itemId);
            if(result!=EquipStatus.Completed)return result;
            return Commit(candidate)?EquipStatus.Completed:EquipStatus.SaveFailed;
        }

        public CraftStatus TryCraft(CraftRecipe recipe,string operationId)
        {
            if(string.IsNullOrWhiteSpace(operationId))throw new ArgumentException("Craft operation ID required");
            if(Player.Data.grantedSources.Contains("craft:"+operationId))return CraftStatus.Duplicate;
            var available=CraftAvailability(recipe);if(available!=CraftStatus.Ready)return available;
            var candidate=Candidate();
            var result=recipe.Apply(candidate.Data,operationId);
            if(result!=CraftStatus.Completed)return result;
            // Publish only after the full cost and result snapshot has reached disk.
            // Failed crafts are not pending rewards and must never be silently replayed by Retry().
            return Commit(candidate)?CraftStatus.Completed:CraftStatus.SaveFailed;
        }

        bool Save()
        {
            if(!CanWrite)return false;
            if(!Write(Player.Data)){HasUnsaved=true;return false;}
            HasUnsaved=false;pending.Clear();return true;
        }

        bool Write(PlayerProgressData data)
        {
            if(!CanWrite)return false;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                File.WriteAllText(Path+".tmp",JsonUtility.ToJson(data,true));
                if(File.Exists(Path)){if(mainValid)File.Copy(Path,Path+".bak",true);File.Replace(Path+".tmp",Path,null);}
                else File.Move(Path+".tmp",Path);
                mainValid=true;LastError=null;return true;
            }
            catch(Exception e){LastError=e.Message;return false;}
        }
    }
}
