using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using MoleHunt.Prototype;
using MoleHunt.Prototype.Core;
namespace SignalHunter
{
    [Serializable]public sealed class MaterialDrop {public MaterialAsset material;public int minimum=1,maximum=1;public float chance=1;}
    [Serializable]public sealed class RecipeDrop {public RecipeDefinition recipe;public float chance=1;}
    [Serializable]public sealed class MonsterEntry
    {
        public MonsterDefinition monster;public ElementDefinition element;public FloorMaterial[] preferredFloors=Array.Empty<FloorMaterial>();public float weight=1;
        public MaterialDrop[] drops=Array.Empty<MaterialDrop>();public RecipeDrop[] recipeDrops=Array.Empty<RecipeDrop>();public string description;public int order;
    }
    [Serializable]public sealed class BossStage {public int stage;public MonsterDefinition boss;public string displayName;public int experienceReward;public MaterialDrop[] drops=Array.Empty<MaterialDrop>();public RecipeDrop[] recipeDrops=Array.Empty<RecipeDrop>();}
    [Serializable]public sealed class ElementRelation {public ElementDefinition attacker,defender;public bool strong=true;}
    [CreateAssetMenu(menuName="Signal Hunter/Catalog")]
    public sealed class SignalHunterCatalog:ScriptableObject
    {
        public int[] levelThresholds={0,100,250,450,700,1000};public int baseHealth=100,healthPerLevel=10;
        public bool chargesEnabled=true;public float preferredFloorBonus=3,strongMultiplier=1.5f,weakMultiplier=.5f;
        public ElementDefinition[] elements=Array.Empty<ElementDefinition>();public ElementRelation[] relations=Array.Empty<ElementRelation>();
        public MaterialAsset[] materials=Array.Empty<MaterialAsset>();public ItemDefinition[] items=Array.Empty<ItemDefinition>();public RecipeDefinition[] recipes=Array.Empty<RecipeDefinition>();
        public MonsterEntry[] monsters=Array.Empty<MonsterEntry>();public BossStage[] bosses=Array.Empty<BossStage>();
        static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n);
        public float Multiplier(ElementDefinition a,ElementDefinition b)
        {if(!a||!b)return 1;var r=relations.FirstOrDefault(x=>x.attacker==a&&x.defender==b);return r==null?1:r.strong?strongMultiplier:weakMultiplier;}
        public void Validate(PrototypeSettings settings)
        {
            new PlayerProgress(null,levelThresholds,baseHealth,healthPerLevel);
            void Need(bool ok,string text){if(!ok)throw new InvalidOperationException(text);}
            void Ids(IEnumerable<string> ids){var set=new HashSet<string>();foreach(var id in ids)Need(!string.IsNullOrWhiteSpace(id)&&set.Add(id),"Missing or duplicate catalog ID: "+id);}
            Need(Finite(preferredFloorBonus)&&preferredFloorBonus>0 && Finite(strongMultiplier)&&strongMultiplier>0 && Finite(weakMultiplier)&&weakMultiplier>0,"Invalid multipliers");
            Ids(elements.Select(x=>x?x.id:null));Ids(materials.Select(x=>x?x.id:null));Ids(items.Select(x=>x?x.id:null));Ids(recipes.Select(x=>x?x.id:null));Ids(monsters.Select(x=>x?.monster?x.monster.id:null));
            foreach(var e in elements)Need(!string.IsNullOrWhiteSpace(e.displayName),"Element name missing");
            var pairs=new HashSet<string>();foreach(var r in relations)Need(elements.Contains(r.attacker)&&elements.Contains(r.defender)&&pairs.Add(r.attacker.id+":"+r.defender.id),"Invalid element relation");
            foreach(var i in items)Need(Finite(i.damageReductionPercent)&&i.damageReductionPercent>=0&&i.damageReductionPercent<=100&&i.bonusHealth>=0,"Invalid equipment");
            foreach(var r in recipes)
            {
                Need((r.resultSpell!=null) != (r.resultItem!=null),"Recipe needs exactly one result");
                if(r.resultSpell)Need(settings.attackSpells.spells.Contains(r.resultSpell)&&r.resultSpell.acquisitionMode==SpellAcquisition.RecipeCraft,"Recipe spell must be craft-only");
                else Need(items.Contains(r.resultItem),"Unregistered result item");
                Need(r.ingredients.Length>0,"Recipe ingredients missing");
                var unique=new HashSet<MaterialAsset>();foreach(var i in r.ingredients)Need(i!=null&&materials.Contains(i.material)&&i.amount>0&&unique.Add(i.material),"Invalid ingredient");
            }
            void Drops(MaterialDrop[] drops,RecipeDrop[] recipeDrops)
            {
                var m=new HashSet<MaterialAsset>();foreach(var d in drops)Need(d!=null&&materials.Contains(d.material)&&m.Add(d.material)&&d.minimum>=1&&d.maximum>=d.minimum&&Finite(d.chance)&&d.chance>=0&&d.chance<=1,"Invalid material drop");
                var r=new HashSet<RecipeDefinition>();foreach(var d in recipeDrops)Need(d!=null&&recipes.Contains(d.recipe)&&r.Add(d.recipe)&&Finite(d.chance)&&d.chance>=0&&d.chance<=1,"Invalid recipe drop");
            }
            Need(monsters.Any(x=>x.monster==settings.huntTarget),"Fallback not registered");
            foreach(var m in monsters){Need(!m.monster.ValidationErrors().Any(),"Invalid monster profile");Need(m.monster.huntProfile&&m.monster.combatProfile&&Finite(m.weight)&&m.weight>=0&&m.preferredFloors.All(f=>Enum.IsDefined(typeof(FloorMaterial),f))&&m.preferredFloors.Distinct().Count()==m.preferredFloors.Length,"Invalid monster");Need(!m.element||elements.Contains(m.element),"Unknown element");Drops(m.drops,m.recipeDrops);}
            for(int i=0;i<bosses.Length;i++){var b=bosses[i];Need(b!=null&&b.stage==i+1&&b.boss&&b.boss.combatProfile&&!b.boss.ValidationErrors().Any()&&b.experienceReward>=0,"Invalid boss stage");Drops(b.drops,b.recipeDrops);}
            Need(bosses.Length>0,"Boss stages missing");
            foreach(var s in settings.attackSpells.spells)Need(string.IsNullOrEmpty(s.elementId)||elements.Any(e=>e.id==s.elementId),"Unknown spell element");
            foreach(var s in settings.attackSpells.spells)if(s.acquisitionMode==SpellAcquisition.RecipeCraft)Need(recipes.Count(x=>x.resultSpell==s)==1,"Craft spell needs one recipe");
            Need(settings.attackSpells.spells.Any(x=>x.acquisitionMode==SpellAcquisition.Level&&x.unlockLevel==1),"Starter spell missing");
        }
        public MonsterDefinition Select(FloorGrid grid,int seed,MonsterDefinition fallback)
        {
            var result=MonsterSelection.Select(grid,monsters.Select(m=>new MonsterSpawnCandidate(m.monster.id,m.preferredFloors,m.weight)).ToArray(),preferredFloorBonus,seed);
            return monsters.FirstOrDefault(m=>m.monster.id==result?.MonsterId)?.monster??fallback;
        }
    }
}

