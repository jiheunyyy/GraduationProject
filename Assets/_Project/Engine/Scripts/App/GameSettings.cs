using System;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// Everything a game is tuned with, in one asset. The class is written across files by subject, and each file
    /// holds its fields beside what is built from them: the rules never see this class, only the rule object their
    /// subject's file makes (<see cref="HoleRule"/>, <see cref="CreateRoundRules"/>, <see cref="BiomeRules"/> ...).
    /// This file has what the game is made of and the checks run once at startup. The others are
    /// GameSettingsBoard (the floor grid and where burrows go), GameSettingsDepth (real objects and the hand in the
    /// camera's depth), GameSettingsDesktop (the PC stand-in), GameSettingsFeedback (light, sound and vibration),
    /// GameSettingsLayers (biomes and touch objects), GameSettingsRound (one round's rules), GameSettingsScan (the
    /// floor scan and its colours) and GameSettingsTarget (the hunted monster).
    /// </summary>
    [CreateAssetMenu(menuName = "AR Hunt/Game Settings")]
    public sealed partial class GameSettings : ScriptableObject
    {
        [Header("화면 문구")]
        [Tooltip("이 게임의 화면에 나오는 문구입니다. 코드는 여기 적힌 문구만 보여 줍니다.")]
        public UiText text;

        [Header("보스전 시스템 테스트")]
        public MonsterDefinition testBoss;
        public PlayerBattleSettings playerBattle = new PlayerBattleSettings();
        public AttackSpellDatabase attackSpells;
        public ItemLoadout itemLoadout;
        public QuestDatabase questDatabase;
        public HandRecognitionSettings handRecognition;

        [Header("퀘스트·점수 (확장 5단계)")]
        public bool questsEnabled = true;

        [Header("실행 / 디버그")]
        public bool skipOpening;

        [Range(15, 60)]
        public int mobileFrameRate = 30;

        [Min(.05f)]
        public float debugRefreshSeconds = .25f;
        public bool debugInitiallyVisible;

        /// <summary>Data assets the opening screen, hunt and battles need. Checked once at startup so a missing
        /// reference fails before play instead of at the first capture or boss button.</summary>
        public void ValidateDataAssets()
        {
            if (!huntTarget)
                throw new InvalidOperationException("GameSettings: assign a Hunt Target.");
            if (!testBoss)
                throw new InvalidOperationException("GameSettings: assign a Test Boss.");
            if (!attackSpells)
                throw new InvalidOperationException("GameSettings: assign an Attack Spell Database.");
            if (!itemLoadout)
                throw new InvalidOperationException("GameSettings: assign an Item Loadout.");
            if (!handRecognition)
                throw new InvalidOperationException("GameSettings: assign the Hand Recognition settings.");
            if (!text)
                throw new InvalidOperationException("GameSettings: assign a UI Text.");
            if (questsEnabled && !questDatabase)
                throw new InvalidOperationException("GameSettings: assign a Quest Database.");
            var errors = attackSpells.ValidationErrors(playerBattle.maximumCombo);
            if (errors.Count > 0)
                throw new InvalidOperationException(
                    attackSpells.name
                        + ":"
                        + System.Environment.NewLine
                        + string.Join(System.Environment.NewLine, errors)
                );
        }

        public void ValidateFoundation()
        {
            if (
                recommendedScanArea < minimumArea
                || float.IsNaN(recommendedScanArea)
                || float.IsInfinity(recommendedScanArea)
                || maximumScanArea > 0 && maximumScanArea < recommendedScanArea
                || float.IsNaN(maximumScanArea)
                || float.IsInfinity(maximumScanArea)
                || cellSize < 0.01f
                || float.IsNaN(cellSize)
                || float.IsInfinity(cellSize)
                || desktopFloorSize.x < cellSize * 2
                || desktopFloorSize.y < cellSize * 2
                || float.IsNaN(desktopFloorSize.x)
                || float.IsNaN(desktopFloorSize.y)
                || float.IsInfinity(desktopFloorSize.x)
                || float.IsInfinity(desktopFloorSize.y)
                || normalSpeed <= 0
                || desktopEyeHeight <= 0
                || audioFarDistance <= audioNearDistance
            )
                throw new InvalidOperationException(
                    "GameSettings: check cell size, floor size, speed, eye height and audio distances."
                );
            // The switch hold must be shorter than the shortest biome traverse, even at the tired speed, or a patch could pass unheard.
            if (
                biomesEnabled
                && soundSwitchHoldSeconds >= biomeMinimumTraverseSeconds / Mathf.Max(1, exhaustedSpeedMultiplier)
            )
                throw new InvalidOperationException(
                    "GameSettings: soundSwitchHoldSeconds must be below biomeMinimumTraverseSeconds / exhaustedSpeedMultiplier."
                );
            // Stage 5: a biome may slow the mole to a crawl or speed it up, but never stop it or make a patch unhearable.
            if (biomeDefinitions != null)
                foreach (var b in biomeDefinitions)
                    if (
                        b
                        && (
                            b.speedMultiplier < BiomeDefinition.SlowestSpeed
                            || b.speedMultiplier > BiomeDefinition.FastestSpeed
                            || float.IsNaN(b.speedMultiplier)
                        )
                    )
                        throw new InvalidOperationException(
                            $"GameSettings: biome '{b.Id}' speedMultiplier must be within {BiomeDefinition.SlowestSpeed}~{BiomeDefinition.FastestSpeed}."
                        );
        }
    }
}
