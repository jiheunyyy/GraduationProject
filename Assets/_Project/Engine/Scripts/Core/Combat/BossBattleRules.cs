using System;
using System.Collections.Generic;

namespace ArHunt.Core
{
    public enum BossPart
    {
        Miss,
        Head,
        Body,
        Hand,
        Foot,
    }

    public enum DodgeDirection
    {
        Left,
        Centre,
        Right,
    }

    public enum MonsterAttackKind
    {
        CameraDirection,
    }

    [Serializable]
    public sealed class MonsterPartRule
    {
        public BossPart part;
        public float multiplier = 1;
        public bool interruptsAttack;
    }

    [Serializable]
    public sealed class MonsterAttackRule
    {
        /// <summary>How far, in degrees, the player must turn to dodge when no attack says otherwise.</summary>
        public const float DefaultDodgeAngle = 15;

        // Optional for existing content; new authored patterns use a stable ID for presentation links.
        public string id;

        // Empty inherits the monster's element; explicit IDs are validated by the game's catalog.
        public string elementId;
        public string name = "참참참";
        public MonsterAttackKind kind = MonsterAttackKind.CameraDirection;
        public int damage = 25;
        public float weight = 1,
            tellSeconds = 1.8f,
            resultSeconds = 1.1f,
            dodgeAngle = DefaultDodgeAngle;
        public float leftWeight = 1,
            centreWeight = 1,
            rightWeight = 1;
    }

    // Runtime configuration, assembled from monster and player assets; not an Inspector authoring surface.
    [Serializable]
    public sealed class BossBattleRules
    {
        public const float MinimumAttackSeconds = .05f,
            MinimumTellSeconds = .1f,
            MinimumResultSeconds = .05f;

        public static bool ValidDuration(float value, float minimum) =>
            !float.IsNaN(value) && !float.IsInfinity(value) && value >= minimum;

        public BossBattleRules() { }

        /// <summary>
        /// A copy to change in its initializer: the values are set where the rules are made and read-only after
        /// that, so a battle's rules cannot change under it.
        /// </summary>
        public BossBattleRules(BossBattleRules other)
        {
            Counterattacks = other.Counterattacks;
            BossHealth = other.BossHealth;
            PlayerHealth = other.PlayerHealth;
            DamageReductionPercent = other.DamageReductionPercent;
            AttackBonusPercent = other.AttackBonusPercent;
            ElementAttackBonusPercent = other.ElementAttackBonusPercent;
            ElementAttackBonusId = other.ElementAttackBonusId;
            Elements = other.Elements;
            MaximumCombo = other.MaximumCombo;
            Parts = other.Parts;
            Attacks = other.Attacks;
            AttackSeconds = other.AttackSeconds;
            ResultSeconds = other.ResultSeconds;
            InterruptRestTurns = other.InterruptRestTurns;
        }

        public bool Counterattacks { get; init; }
        public int BossHealth { get; init; }
        public int PlayerHealth { get; init; }
        public float DamageReductionPercent { get; init; }

        /// <summary>
        /// What the player's weapon adds to spell damage, in percent: AttackBonusPercent to every spell, and
        /// ElementAttackBonusPercent on top of it to spells of ElementAttackBonusId only.
        /// </summary>
        public float AttackBonusPercent { get; init; }
        public float ElementAttackBonusPercent { get; init; }
        public string ElementAttackBonusId { get; init; }
        public BattleElements Elements { get; init; } = BattleElements.Neutral;
        public int MaximumCombo { get; init; }
        public IReadOnlyList<MonsterPartRule> Parts { get; init; }
        public IReadOnlyList<MonsterAttackRule> Attacks { get; init; }
        public float AttackSeconds { get; init; }
        public float ResultSeconds { get; init; }

        /// <summary>Turns a boss holds out after its attack was stopped: hits that would stop it again do not (0: none).</summary>
        public int InterruptRestTurns { get; init; }
    }
}
