using System;
using System.Collections.Generic;
using System.IO;
using MoleHunt.Prototype.Core;
using UnityEngine;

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
        public string LastError {get;private set;}
        bool mainValid;
        public ProgressStore(string directory,int[] thresholds,int baseHealth=100,int healthPerLevel=10)
        {
            Path=System.IO.Path.Combine(directory,"progress.json");levels=(int[])thresholds.Clone();health=baseHealth;perLevel=healthPerLevel;
            Player=new PlayerProgress(Read(),levels,health,perLevel);
        }
        PlayerProgressData Parse(string json)
        {
            if(string.IsNullOrWhiteSpace(json)||!json.Contains("totalExperience"))throw new FormatException("진행도 내용 없음");
            var data=JsonUtility.FromJson<PlayerProgressData>(json);
            if(data.formatVersion>2)throw new NotSupportedException("더 새로운 버전의 진행도입니다.");
            new PlayerProgress(data,levels,health,perLevel);return data;
        }
        PlayerProgressData Read()
        {
            CanWrite=false;mainValid=false;
            try
            {
                if(File.Exists(Path))
                {
                    string json=File.ReadAllText(Path);
                    try{var value=Parse(json);CanWrite=mainValid=true;LastError=null;return value;}
                    catch(NotSupportedException){throw;}
                    catch(ArgumentException){File.Copy(Path,Path+".corrupt-"+Guid.NewGuid().ToString("N"));}
                    catch(FormatException){File.Copy(Path,Path+".corrupt-"+Guid.NewGuid().ToString("N"));}
                }
                if(File.Exists(Path+".bak"))
                {
                    string json=File.ReadAllText(Path+".bak");
                    try{var value=Parse(json);CanWrite=true;HasUnsaved=true;return value;}
                    catch(NotSupportedException){throw;}
                    catch(ArgumentException){File.Copy(Path+".bak",Path+".bak.corrupt-"+Guid.NewGuid().ToString("N"));}
                    catch(FormatException){File.Copy(Path+".bak",Path+".bak.corrupt-"+Guid.NewGuid().ToString("N"));}
                }
                CanWrite=true;HasUnsaved=File.Exists(Path);return null;
            }
            catch(Exception e){LastError=e.Message;return null;}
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
                foreach(var e in pending)Results[e.Id]=merged.Apply(e,true);
                Player=merged;HasUnsaved=true;
            }
            return !HasUnsaved || Save();
        }
        bool Save()
        {
            if(!CanWrite)return false;
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
                File.WriteAllText(Path+".tmp",JsonUtility.ToJson(Player.Data,true));
                if(File.Exists(Path)){if(mainValid)File.Copy(Path,Path+".bak",true);File.Replace(Path+".tmp",Path,null);}
                else File.Move(Path+".tmp",Path);
                mainValid=true;HasUnsaved=false;LastError=null;pending.Clear();return true;
            }
            catch(Exception e){LastError=e.Message;HasUnsaved=true;return false;}
        }
    }
}
