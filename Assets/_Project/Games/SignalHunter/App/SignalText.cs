using System;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// Every sentence this game's own screens show, as data: the catalog names the asset. The screens decide when
    /// a line is shown and fill in its numbers ({0}, {1}: each field says what they are); what the line says is
    /// written in the asset and nowhere in code. The hunt screens the engine draws read the engine's UiText.
    /// </summary>
    [CreateAssetMenu(menuName = "Signal Hunter/Text")]
    public sealed class SignalText : ScriptableObject
    {
        [Header("공통")]
        public Common common = new Common();

        [Header("보상과 충전")]
        public Progress progress = new Progress();

        [Header("인벤토리")]
        public Inventory inventory = new Inventory();

        [Header("도감")]
        public Codex codex = new Codex();

        [Header("제작대")]
        public Crafting crafting = new Crafting();

        [Header("전투")]
        public Battle battle = new Battle();

        [Header("결과")]
        public Result result = new Result();

        [Header("장비와 아이템")]
        public Equipment equipment = new Equipment();

        [Header("홈")]
        public Home home = new Home();

        [Header("상세 창")]
        public Detail detail = new Detail();

        [Header("바닥")]
        public Floors floors = new Floors();

        [Header("레벨 업과 제작 완료")]
        public LevelUp levelUp = new LevelUp();

        [Header("설정")]
        public Settings settings = new Settings();

        [Header("권한")]
        public Permissions permissions = new Permissions();

        /// <summary>Words more than one screen uses.</summary>
        [Serializable]
        public sealed class Common
        {
            public string cancel;
            public string close;
            public string retry;
            public string quitConfirm;
            public string storageWaiting;
            public string experience;
            public string gold;
            public string levelUp;
            public string noElement;
            public string cleared;

            [Tooltip("{0}은 토벌 단계의 번호입니다.")]
            public string stage;
        }

        /// <summary>Reward lines and the notes about saving and charges.</summary>
        [Serializable]
        public sealed class Progress
        {
            public string storageBusy;
            public string alreadyGranted;

            [Tooltip("{0}은 받은 경험치입니다.")]
            public string experience;

            [Tooltip("{0}은 오르기 전 레벨, {1}은 오른 뒤 레벨입니다.")]
            public string levelUp;

            [Tooltip("{0}은 받은 골드입니다.")]
            public string gold;

            [Tooltip("{0}은 제작법의 이름입니다.")]
            public string recipeGained;

            [Tooltip("{0}은 AP나 BP, {1}은 남은 분, {2}는 남은 초입니다.")]
            public string chargeShort;
        }

        /// <summary>The inventory page.</summary>
        [Serializable]
        public sealed class Inventory
        {
            public string noMaterials;

            [Tooltip("인벤토리의 탭 이름입니다. 재료, 아이템, 장비 순서입니다.")]
            public string[] tabs;
        }

        /// <summary>The codex page.</summary>
        [Serializable]
        public sealed class Codex
        {
            [Tooltip("{0}은 발견한 수, {1}은 전체 수입니다.")]
            public string found;

            [Tooltip("{0}은 배운 마법 수, {1}은 전체 수입니다.")]
            public string learned;

            [Tooltip("{0}은 마법을 배우는 레벨입니다.")]
            public string atLevel;

            public string byCrafting;

            [Tooltip("{0}은 토벌 단계의 번호입니다.")]
            public string recipeFromStage;

            [Tooltip("{0}은 몬스터의 이름입니다.")]
            public string recipeFromMonster;

            public string recipeFromMonsters;

            [Tooltip("도감의 탭 이름입니다. 몬스터, 보스, 마법 순서입니다.")]
            public string[] tabs;
        }

        /// <summary>The workbench: its tabs, what a recipe needs and how crafting went.</summary>
        [Serializable]
        public sealed class Crafting
        {
            [Tooltip("{0}은 가진 골드, {1}은 필요한 골드입니다.")]
            public string goldCost;

            public string lacking;

            [Tooltip("제작대의 탭 이름입니다. 아이템, 장비, 마법 순서입니다.")]
            public string[] tabs;

            public string crafted;
            public string craft;
            public string duplicate;
            public string unknownRecipe;
            public string alreadyLearned;
            public string noMaterials;
            public string noGold;
            public string ownedLimit;
            public string saveFailed;
            public string canCraft;
            public string chooseRecipe;

            [TextArea(2, 3)]
            public string choose;

            public string noRecipes;

            [Tooltip("{0}은 마법의 이름입니다.")]
            public string learnForever;
        }

        /// <summary>The battle screen.</summary>
        [Serializable]
        public sealed class Battle
        {
            public string caught;
            public string captureIntro;
            public string bossIntro;
            public string finding;

            [Tooltip("{0}은 턴 수입니다.")]
            public string turn;

            [Tooltip("{0}은 누구의 체력인지, {1}은 남은 체력, {2}는 최대 체력입니다.")]
            public string health;

            public string monster;
            public string boss;
            public string me;
            public string handPaused;
            public string again;
            public string cast;
            public string showSign;
            public string dodge;
            public string dodgeHint;
            public string makeSpell;
            public string noSpell;
            public string combineSigns;

            [Tooltip("{0}은 피해량입니다.")]
            public string damage;

            public string missed;

            [Tooltip("{0}은 마법 이름, {1}은 맞힌 부위입니다.")]
            public string hitOn;
            public string blockedNext;
            public string notBlocked;
            public string effective;
            public string weak;

            [Tooltip("{0}은 상대의 이름입니다.")]
            public string attackOf;

            public string blockSucceeded;

            [Tooltip("{0}은 상대의 이름, {1}은 공격하는 방향입니다.")]
            public string directedAttackOf;

            public string dodged;
        }

        /// <summary>The results of a battle and of an exploration.</summary>
        [Serializable]
        public sealed class Result
        {
            public string alreadyGranted;

            [Tooltip("{0}은 제작법으로 만드는 것의 이름입니다.")]
            public string recipe;

            public string newlyLearned;
            public string cleared;
            public string defeated;
            public string rewards;
            public string noRewards;
            public string fellToBoss;
            public string endBoss;
            public string exploreWon;
            public string exploreLost;
            public string exploreRewards;
            public string monsterFled;
            public string lostBattle;
            public string endExplore;
            public string capture;
            public string notAchieved;
            public string monsterDefeated;
            public string experienceGained;
            public string captureTime;
        }

        /// <summary>Equipping gear and choosing the items to carry.</summary>
        [Serializable]
        public sealed class Equipment
        {
            public string equipped;
            public string unequipped;
            public string noChange;

            [Tooltip("{0}은 가져갈 수 있는 아이템 종류 수입니다.")]
            public string full;

            public string saveFailed;
            public string cannotEquip;
            public string gearNotOwned;
            public string itemNotOwned;
            public string itemsLocked;
            public string noItems;
            public string carrying;
            public string ownedItems;
            public string carry;
            public string gearLocked;
            public string wearing;
            public string health;
            public string damageTaken;
            public string ownedGear;
            public string worn;

            [Tooltip("{0}은 속성의 이름입니다.")]
            public string elementDamage;

            public string allSpellDamage;
            public string spellDamage;
            public string noSlot;
            public string maxHealth;
            public string unequip;
        }

        /// <summary>The title, the home page and its menus.</summary>
        [Serializable]
        public sealed class Home
        {
            public string tapToStart;
            public string quit;
            public string hunt;

            [Tooltip("아래 메뉴의 이름입니다. 홈, 인벤토리, 도감, 제작대 순서입니다.")]
            public string[] bar;

            public string inventory;
            public string codex;
            public string crafting;
            public string boss;

            [Tooltip("{0}은 먼저 끝내야 하는 토벌 단계의 번호입니다.")]
            public string unlockAfter;

            public string challenge;
            public string maxLevel;

            [Tooltip("{0}은 이번 레벨에서 모은 경험치, {1}은 다음 레벨까지 필요한 경험치입니다.")]
            public string experience;

            public string saving;
            public string whereTo;
            public string explore;
        }

        /// <summary>The detail popups of items, monsters, bosses and spells.</summary>
        [Serializable]
        public sealed class Detail
        {
            [Tooltip("{0}은 가진 개수입니다.")]
            public string owned;

            public string slotsFull;

            [Tooltip("{0}은 몬스터가 좋아하는 바닥의 이름들입니다.")]
            public string floors;

            public string seen;
            public string captured;
            public string defeated;
            public string drops;
            public string open;

            [Tooltip("{0}은 마법의 기본 피해입니다.")]
            public string baseDamageOf;

            public string baseDamage;
            public string signs;

            [Tooltip("{0}은 마법을 배우는 레벨입니다.")]
            public string learnAtLevel;

            [TextArea(2, 3)]
            public string haveRecipe;

            public string learnByCrafting;
        }

        /// <summary>The floors by name, and what a hunt's floor means for it.</summary>
        [Serializable]
        public sealed class Floors
        {
            public string water;
            public string wood;
            public string grass;
            public string sand;
            public string stone;
            public string earth;

            [Tooltip("{0}은 바닥 이름, {1}은 그 바닥이 차지하는 비율(%)입니다.")]
            public string dominant;

            [Tooltip("{0}은 그 바닥에서 잘 나오는 몬스터 이름들입니다.")]
            public string favoured;

            public string Name(FloorMaterial material) =>
                material switch
                {
                    FloorMaterial.Water => water,
                    FloorMaterial.Wood => wood,
                    FloorMaterial.Grass => grass,
                    FloorMaterial.Sand => sand,
                    FloorMaterial.Stone => stone,
                    _ => earth,
                };
        }

        /// <summary>The cards for a level up and for something crafted.</summary>
        [Serializable]
        public sealed class LevelUp
        {
            public string tapToClose;
            public string unlocked;
            public string gained;
            public string spellLearned;
            public string crafted;
            public string element;
            public string ownedCount;

            [Tooltip("{0}은 가진 개수입니다.")]
            public string count;
        }

        /// <summary>The settings popup.</summary>
        [Serializable]
        public sealed class Settings
        {
            [Tooltip("설정의 탭 이름입니다. 일반, 출처 순서입니다.")]
            public string[] tabs;

            public string title;
            public string sound;
            public string haptics;
            public string manualSigns;
            public string privacy;
            public string giveUp;
            public string quit;

            [TextArea(2, 3)]
            public string giveUpBattle;

            [TextArea(2, 3)]
            public string giveUpHunt;

            public string on;
            public string off;
        }

        /// <summary>The camera permission notice.</summary>
        [Serializable]
        public sealed class Permissions
        {
            [TextArea(2, 3)]
            public string settingsFailed;

            public string title;

            [TextArea(2, 3)]
            public string explain;

            public string openSettings;
        }
    }
}
