using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MoleHunt.Prototype.Core;
using SignalHunter;
using UnityEditor;
using UnityEngine;

public static class VerifySignalProgress
{
    public static Task<object> Runtime()=>MoleHunt.Prototype.Editor.VerificationScope.RunAsync(async scope=>
    {
        var app=scope.App;var product=app.GetComponent<SignalHunterApp>();if(!product)throw new Exception("Open Signal Hunter scene");
        int checks=0;void Check(bool value,string label){if(!value)throw new Exception(label);checks++;}
        var property=typeof(SignalHunterApp).GetProperty("Progress");var previous=product.Progress;
        string dir=System.IO.Path.Combine("Temp","ProgressRuntime",Guid.NewGuid().ToString("N"));
        var isolated=new ProgressStore(dir,product.catalog.levelThresholds);
        property.SetValue(product,isolated);product.VerificationMode=false;
        try
        {
            Check(!product.BeginStage(2),"Stage 2 initially locked");
            var choose=app.SelectMonster;
            try
            {
                app.SelectMonster=(grid,seed)=>product.catalog.monsters[1].monster;
                app.BeginScanning();app.Restart();var target=app.ActiveHuntMonster;
                app.Restart();Check(app.ActiveHuntMonster!=target&&app.ActiveHuntMonster.id==target.id,"Same ID gets a fresh bound snapshot");
            }
            finally{app.SelectMonster=choose;}
            app.BeginScanning();app.Restart();Check(app.StartRound(),"Hunt starts");
            string round=app.Round.RoundId,monster=app.ActiveHuntMonster.id;
            Check(isolated.Player.Data.explorationCharges.current==4,"Exploration charged once");
            Check(isolated.Player.Data.codex.Find(x=>x.monsterId==monster)?.seen==1,"Seen through real start");
            typeof(HuntRound).GetMethod("Finish",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(app.Round,new object[]{true});
            await Task.Delay(200);Check(app.Boss.Active&&app.Boss.Captured,"Captured combat");
            Check(isolated.Player.Data.codex.Find(x=>x.monsterId==monster).captured==1,"Captured event");
            for(int i=0;i<100&&!app.Boss.Battle.Finished;i++){app.Boss.Battle.Add(HandSign.Rock);app.Boss.Battle.Attack(BossPart.Head);app.Boss.Battle.Tick(10,DodgeDirection.Centre);}
            await Task.Delay(150);Check(app.Boss.LastResult!=null,"Completion published");
            Check(isolated.Player.Data.codex.Find(x=>x.monsterId==monster).defeated==1,"Defeated event");
            Check(isolated.Player.Data.totalExperience>=30,"Actual monster XP");
            app.Boss.Exit(false);app.ReturnToOpening();Check(product.BeginStage(1),"Stage 1 entry");
            Check(isolated.Player.Data.bossCharges.current==4,"Boss charged once");
            app.Boss.Exit();Check(isolated.Player.Data.bossStagesCleared==0,"Abandon does not unlock");
            Check(product.BeginStage(1),"Reenter stage 1");
            for(int i=0;i<400&&!app.Boss.Battle.Finished;i++)
            {
                var battle=app.Boss.Battle;
                if(battle.Phase==BattlePhase.PlayerTurn){battle.Add(HandSign.Rock);battle.Attack(BossPart.Head);}
                battle.Tick(10,battle.BossDirection==DodgeDirection.Left?DodgeDirection.Right:DodgeDirection.Left);
            }
            await Task.Delay(200);
            Check(app.Boss.Battle.Phase==BattlePhase.Won&&isolated.Player.Data.bossStagesCleared==1,"Victory unlocks next stage");
            Check(app.Boss.LastResult.bossStage==1&&app.Boss.LastResult.experience==150,"Stage and reward snapshot");
            string bossId=app.Boss.Encounter.Id;
            Check(isolated.Results["battle:"+bossId].Experience==150,"Stage XP granted");
            app.Boss.Exit();Check(product.BeginStage(2),"Stage 2 now enters");
            int charge=isolated.Player.Data.bossCharges.current;
            app.Boss.Retry();Check(isolated.Player.Data.bossCharges.current==charge-1&&app.Boss.Encounter.BossStage==2,"Retry spends once and retains stage");
            app.Boss.Exit();
            using(var locked=new FileStream(isolated.Path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                property.SetValue(product,new ProgressStore(dir,product.catalog.levelThresholds));
                Check(!product.Progress.CanWrite,"Runtime read is locked");
            }
            typeof(SignalHunterApp).GetField("retryAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(product,0f);
            typeof(SignalHunterApp).GetMethod("TickProgress",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(product,null);
            Check(product.Progress.CanWrite&&product.Progress.Player.Level==isolated.Player.Level&&product.Progress.Player.Data.bossStagesCleared==1,"Actual app tick recovers without reward");
            property.SetValue(product,isolated);
            string recoveredRound,seenAt;
            using(var locked=new FileStream(isolated.Path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                property.SetValue(product,new ProgressStore(dir,product.catalog.levelThresholds));
                app.BeginScanning();app.Restart();Check(app.StartRound(),"Hunt starts during read failure");
                recoveredRound=app.Round.RoundId;
                seenAt=product.Progress.Player.Data.codex.Find(x=>x.monsterId==app.ActiveHuntMonster.id).firstSeenUtc;
            }
            typeof(SignalHunterApp).GetField("retryAt",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(product,0f);
            typeof(SignalHunterApp).GetMethod("TickProgress",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(product,null);
            Check(product.Progress.Player.Data.totalExperience==isolated.Player.Data.totalExperience&&product.Progress.Player.Data.explorationCharges.current==3,"Pending charge merges with existing progress");
            Check(product.Progress.Player.Data.grantedSources.Count(x=>x=="seen:"+recoveredRound)==1,"Pending seen merges once");
            Check(product.Progress.Player.Data.codex.Find(x=>x.monsterId==app.ActiveHuntMonster.id).firstSeenUtc.CompareTo(seenAt)<=0,"First seen preserved on recovery");
            isolated=product.Progress;
            var again=new ProgressStore(dir,product.catalog.levelThresholds);Check(again.Player.Data.totalExperience==isolated.Player.Data.totalExperience,"Runtime persisted");
            return new{passed=checks};
        }
        finally
        {
            product.VerificationMode=true;if(app.Boss.Active)app.Boss.Exit();app.ReturnToOpening();property.SetValue(product,previous);
            if(Directory.Exists(dir))Directory.Delete(dir,true);
        }
    });
    public static object Core()
    {
        int n=0;void Check(bool v,string label){if(!v)throw new Exception(label);n++;}
        int[] thresholds={0,100,250};var p=new PlayerProgress(null,thresholds);
        var first=new ProgressEvent("one",ProgressEventKind.Experience,100,10000);
        Check(p.Apply(first).LeveledUp&&p.Level==2,"Level up");Check(!p.Apply(first).Changed&&p.Data.totalExperience==100,"Duplicate");
        Check(p.Apply(new ProgressEvent("zero",ProgressEventKind.Experience,0,10000)).Changed,"Zero XP identity");
        bool rejected=false;try{p.Apply(new ProgressEvent("bad",ProgressEventKind.Experience,-1,10000));}catch(ArgumentException){rejected=true;}Check(rejected,"Negative XP");
        p.Apply(new ProgressEvent("cap",ProgressEventKind.Experience,int.MaxValue,10000));Check(p.Data.totalExperience==int.MaxValue&&p.AtMaxLevel&&p.ExperienceToNextLevel==0,"Saturation");
        var c=new ActionCharges();Check(c.TrySpend(10000)&&c.current==4,"Spend");c.Refresh(13599);Check(c.current==4,"No early refill");c.Refresh(13600);Check(c.current==5,"Hourly refill");c.TrySpend(15000);c.Refresh(14000);Check(c.current==4&&c.lastRefillUtc==14000,"Backward clock");
        string dir=System.IO.Path.Combine("Temp","ProgressChecks",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            var store=new ProgressStore(dir,thresholds);store.Apply(first);
            store.Apply(first);Check(store.Results[first.Id].LeveledUp,"Duplicate preserves original result");
            var loaded=new ProgressStore(dir,thresholds);Check(loaded.Player.Level==2,"Reload");
            using(var locked=new FileStream(store.Path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                loaded=new ProgressStore(dir,thresholds);Check(!loaded.CanWrite,"Locked read");
                loaded.Apply(first);loaded.Apply(new ProgressEvent("two",ProgressEventKind.Experience,50,10001));Check(loaded.HasUnsaved,"Pending");
            }
            Check(loaded.Retry()&&loaded.Player.Data.totalExperience==150,"Recovery deduplicates");
            Check(new ProgressStore(dir,thresholds).Player.Data.totalExperience==150,"Recovery disk matches");
            using(var locked=new FileStream(store.Path,FileMode.Open,FileAccess.ReadWrite,FileShare.None))loaded=new ProgressStore(dir,thresholds);
            Check(loaded.Retry()&&loaded.Player.Level==2,"No reward recovery");
            File.WriteAllText(store.Path,"{\"formatVersion\":99,\"totalExperience\":900}");loaded=new ProgressStore(dir,thresholds);
            Check(!loaded.CanWrite&&!loaded.Retry()&&File.ReadAllText(store.Path).Contains("99"),"Future version preserved");
            File.WriteAllText(store.Path,"broken");loaded=new ProgressStore(dir,thresholds);Check(loaded.CanWrite&&Directory.GetFiles(dir,"*.corrupt-*").Length>0,"Corrupt archived");
        }
        finally{Directory.Delete(dir,true);}
        var catalog=AssetDatabase.LoadAssetAtPath<SignalHunterCatalog>(SignalHunter.Editor.SignalHunterContentSetup.Path+"/Catalog.asset");
        var settings=AssetDatabase.LoadAssetAtPath<MoleHunt.Prototype.PrototypeSettings>(SignalHunter.Editor.SignalHunterSetup.SettingsPath);
        catalog.Validate(settings);Check(catalog.monsters.Length==3&&catalog.bosses.Length==2,"Content graph");
        Check(catalog.monsters.All(m=>m.monster.prefab==m.monster.combatProfile.prefab),"Hunt and captured combat share each variant model");
        var craft=AssetDatabase.LoadAssetAtPath<MoleHunt.Prototype.AttackSpellDefinition>(SignalHunter.Editor.SignalHunterSetup.Root+"/Settings/Combat/Spells/Test/CraftSpell.asset");
        Check(craft&&!settings.attackSpells.spells.Contains(craft)&&!craft.Available(100,new string[0]),"Craft fixture is separate and locked");
        var snapshot=craft.CreateSnapshot();Check(snapshot.Acquisition==SpellAcquisition.RecipeCraft&&snapshot.Damage==craft.damage,"Snapshot preserves acquisition and base damage");
        var invalid=UnityEngine.Object.Instantiate(settings.attackSpells.spells[0]);
        var database=ScriptableObject.CreateInstance<MoleHunt.Prototype.AttackSpellDatabase>();
        try
        {
            invalid.damage=0;invalid.unlockLevel=99;database.spells=new[]{invalid};
            rejected=false;try{database.BuildCatalog(5,s=>s.Available(1,new string[0]));}catch(InvalidOperationException){rejected=true;}
            Check(rejected,"Locked malformed spell rejected before filtering");
        }
        finally{UnityEngine.Object.DestroyImmediate(database);UnityEngine.Object.DestroyImmediate(invalid);}
        var spell=ScriptableObject.CreateInstance<MoleHunt.Prototype.AttackSpellDefinition>();
        try{spell.id="craft";spell.acquisitionMode=SpellAcquisition.RecipeCraft;Check(!spell.Available(100,new string[0]),"Craft not unlocked by level");Check(spell.Available(1,new[]{"craft"}),"Craft ownership");}finally{UnityEngine.Object.DestroyImmediate(spell);}
        var oldData=JsonUtility.FromJson<PlayerProgressData>("{\"formatVersion\":1,\"totalExperience\":123,\"grantedSources\":[\"old\"]}");
        var migrated=new PlayerProgress(oldData,thresholds);Check(migrated.Data.formatVersion==2&&migrated.Data.totalExperience==123&&migrated.Data.grantedSources.Contains("old")&&migrated.Data.bossCharges.current==5,"V1 migration");
        var builder=new FloorGridBuilder(.1f,voteRule:new MaterialVoteRule(1,1,1,0,0));
        builder.Observe(new Vector3(.05f,0,.05f),Color.green,1,1,FloorMaterial.Grass);
        var grid=builder.Freeze(0);
        var candidates=new[]{new MonsterSpawnCandidate("grass",new[]{FloorMaterial.Grass},1),new MonsterSpawnCandidate("other",Array.Empty<FloorMaterial>(),1)};
        var selected=MonsterSelection.Select(grid,candidates,3,100);
        Check(selected!=null&&selected.Dominant==FloorMaterial.Grass&&selected.Share==1,"Dominant material and share");
        Check(selected.MonsterId==MonsterSelection.Select(grid,candidates,3,100).MonsterId,"Seed stable");
        int preferred=0,neutral=0;
        for(int i=0;i<10000;i++){if(MonsterSelection.Select(grid,candidates,3,i).MonsterId=="grass")preferred++;if(MonsterSelection.Select(grid,candidates,1,i).MonsterId=="grass")neutral++;}
        Check(Math.Abs(preferred/10000d-.75)<.02&&Math.Abs(neutral/10000d-.5)<.02,"Weighted distribution 3:1 and 1:1");
        Check(MonsterSelection.Select(null,candidates,3,0)==null,"Empty grid fallback");
        Check(MonsterSelection.Select(grid,new[]{new MonsterSpawnCandidate("zero",Array.Empty<FloorMaterial>(),0)},3,0)==null,"Zero weights fallback");
        builder.Observe(new Vector3(.15f,0,.05f),Color.blue,1,1,FloorMaterial.Water);
        Check(MonsterSelection.Select(builder.Freeze(0),candidates,3,0).Dominant==FloorMaterial.Water,"Tie uses enum order");
        return new{passed=n};
    }
}


