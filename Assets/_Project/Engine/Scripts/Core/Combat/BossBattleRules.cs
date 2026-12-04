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

        public bool counterattacks;
        public int bossHealth,
            playerHealth;
        public float damageReductionPercent;

        /// <summary>
        /// What the player's weapon adds to spell damage, in percent: attackBonusPercent to every spell, and
        /// elementAttackBonusPercent on top of it to spells of elementAttackBonusId only.
        /// </summary>
        public float attackBonusPercent,
            elementAttackBonusPercent;
        public string elementAttackBonusId;
        public BattleElements elements = BattleElements.Neutral;
        public int maximumCombo;
        public MonsterPartRule[] parts;
        public MonsterAttackRule[] attacks;
        public float attackSeconds,
            resultSeconds;

        /// <summary>Turns a boss holds out after its attack was stopped: hits that would stop it again do not (0: none).</summary>
        public int interruptRestTurns;
    }
}
