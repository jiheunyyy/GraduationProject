using System;
using System.Collections.Generic;

namespace ArHunt.Core
{
    /// <summary>What a battle has to tell the player. The screen words it (UiText.battle) from the battle's own numbers.</summary>
    public enum BattleNotice
    {
        ShowSign,
        ComboFull,
        SameSign,
        Aim,
        UnknownSpell,
        ComboCleared,

        /// <summary>The player's attack landed or missed: LastSpell, LastHitPart, LastDamage, Interrupted.</summary>
        Attacked,
        NewCombo,
        AttackStopped,

        /// <summary>The boss is winding up: AttackName.</summary>
        BossAttacking,

        /// <summary>The boss's attack resolved: BossDirection, LastDodged, LastReceivedDamage.</summary>
        BossAttacked,
        MyTurn,
    }

    public enum BattlePhase
    {
        PlayerTurn,
        PlayerAttack,
        BossTell,
        BossResult,
        Won,
        Lost,
    }

    /// <summary>Pure turn system. Time advances only when the caller has valid tracking and focus.</summary>
    public sealed class BossBattle
    {
        readonly BossBattleRules rules;
        readonly AttackSpellCatalog spells;
        readonly Random random;
        readonly BattleElements elements;
        readonly List<HandSign> combo = new List<HandSign>();
        public IReadOnlyList<HandSign> Combo { get; }
        public BattlePhase Phase { get; private set; } = BattlePhase.PlayerTurn;
        public int BossHealth { get; private set; }
        public int PlayerHealth { get; private set; }
        public int Turn { get; private set; } = 1;
        public float Remaining { get; private set; }
        public DodgeDirection BossDirection { get; private set; }
        public bool Interrupted { get; private set; }

        /// <summary>The last hit landed on a part that stops the attack, but the boss was braced and attacks anyway.</summary>
        public bool InterruptRefused { get; private set; }

        /// <summary>A boss whose attack was just stopped braces itself: until this turn is over no hit stops it.</summary>
        public bool Braced => Turn <= bracedThroughTurn;
        int bracedThroughTurn;
        public MonsterAttackRule CurrentAttack { get; private set; }
        public bool Counterattacks => rules.Counterattacks;
        public int MaximumBossHealth => rules.BossHealth;
        public int MaximumPlayerHealth => rules.PlayerHealth;
        public float DamageReductionPercent => rules.DamageReductionPercent;
        public int LastReceivedDamage { get; private set; }

        /// <summary>The boss's last strike went to a side the player was not facing.</summary>
        public bool LastDodged { get; private set; }
        public double SpellElementMultiplier => elements.Outgoing(Spell?.ElementId);
        public double IncomingElementMultiplier => elements.Incoming(CurrentAttack?.elementId);
        public double LastAttackElementMultiplier { get; private set; } = 1;
        public float DodgeAngle =>
            CurrentAttack?.dodgeAngle
            ?? (rules.Counterattacks ? rules.Attacks[0].dodgeAngle : MonsterAttackRule.DefaultDodgeAngle);
        public string AttackName => CurrentAttack?.name ?? (rules.Counterattacks ? rules.Attacks[0].name : "");
        public int LastDamage { get; private set; }
        public BossPart LastHitPart { get; private set; } = BossPart.Miss;

        /// <summary>What the battle has to tell the player now. The screen words it (UiText.battle).</summary>
        public BattleNotice Notice { get; private set; } = BattleNotice.ShowSign;
        public string LastSpell { get; private set; }
        public AttackSpell Spell => spells.Find(combo);
        public bool CanAttack => Phase == BattlePhase.PlayerTurn && Spell != null;
        public bool Finished => Phase == BattlePhase.Won || Phase == BattlePhase.Lost;

        /// <summary>The weapon's share of a spell's damage as a multiplier (1: no weapon, or one that does not apply to this spell).</summary>
        public double AttackBonus(string spellElementId) =>
            1
            + (
                Math.Max(0, rules.AttackBonusPercent)
                + (
                    !string.IsNullOrEmpty(rules.ElementAttackBonusId) && rules.ElementAttackBonusId == spellElementId
                        ? Math.Max(0, rules.ElementAttackBonusPercent)
                        : 0
                )
            ) / 100d;

        public int PreviewDamage =>
            BattleElements.Damage(Spell?.Damage ?? 0, SpellElementMultiplier * AttackBonus(Spell?.ElementId));
        public string SpellName => Spell?.Name ?? "미정";

        public BossBattle(BossBattleRules configuration, int seed, AttackSpellCatalog catalog)
        {
            spells = catalog ?? throw new ArgumentNullException(nameof(catalog));
            rules = configuration ?? throw new ArgumentNullException(nameof(configuration));
            random = new Random(seed);
            elements = rules.Elements ?? BattleElements.Neutral;
            if (
                !float.IsFinite(rules.DamageReductionPercent)
                || rules.DamageReductionPercent < 0
                || rules.DamageReductionPercent > 100
            )
                throw new ArgumentException("Invalid player damage reduction");
            if (
                rules.Parts == null
                || rules.Parts.Count == 0
                || rules.Counterattacks && (rules.Attacks == null || rules.Attacks.Count == 0)
            )
                throw new ArgumentException("Monster rules are required.");
            BossHealth = Math.Max(1, rules.BossHealth);
            PlayerHealth = Math.Max(1, rules.PlayerHealth);
            Combo = combo.AsReadOnly();
        }

        public bool Add(HandSign sign)
        {
            if (Phase != BattlePhase.PlayerTurn || sign == HandSign.None || (int)sign < 1 || (int)sign > 3)
                return false;
            if (combo.Count >= Math.Max(1, rules.MaximumCombo))
            {
                Notice = BattleNotice.ComboFull;
                return false;
            }
            if (combo.Count > 0 && combo[combo.Count - 1] == sign)
            {
                Notice = BattleNotice.SameSign;
                return false;
            }
            combo.Add(sign);
            Notice = CanAttack ? BattleNotice.Aim : BattleNotice.UnknownSpell;
            return true;
        }

        public void ClearCombo()
        {
            if (Phase == BattlePhase.PlayerTurn)
            {
                combo.Clear();
                Notice = BattleNotice.ComboCleared;
            }
        }

        MonsterPartRule Part(BossPart part)
        {
            if (rules.Parts != null)
                foreach (var rule in rules.Parts)
                    if (rule.part == part)
                        return rule;
            return null;
        }

        public float Multiplier(BossPart part) => Part(part)?.multiplier ?? 0;

        public bool Attack(BossPart part)
        {
            if (!CanAttack)
                return false;
            LastHitPart = part;
            LastSpell = SpellName;
            LastAttackElementMultiplier = SpellElementMultiplier;
            LastDamage =
                part == BossPart.Miss
                    ? 0
                    : BattleElements.Damage(
                        Spell.Damage,
                        (double)Multiplier(part) * LastAttackElementMultiplier * AttackBonus(Spell.ElementId)
                    );
            BossHealth = Math.Max(0, BossHealth - LastDamage);
            bool stops = rules.Counterattacks && (Part(part)?.interruptsAttack ?? false);
            Interrupted = stops && !Braced;
            InterruptRefused = stops && Braced;
            if (Interrupted)
                bracedThroughTurn = Turn + Math.Max(0, rules.InterruptRestTurns);
            Notice = BattleNotice.Attacked;
            combo.Clear();
            Phase = BossHealth == 0 ? BattlePhase.Won : BattlePhase.PlayerAttack;
            Remaining = Math.Max(BossBattleRules.MinimumAttackSeconds, rules.AttackSeconds);
            return true;
        }

        public void Tick(float delta, DodgeDirection playerDirection)
        {
            if (
                float.IsNaN(delta)
                || float.IsInfinity(delta)
                || delta <= 0
                || Finished
                || Phase == BattlePhase.PlayerTurn
            )
                return;
            Remaining = Math.Max(0, Remaining - delta);
            if (Remaining > 0)
                return;
            // At most one transition per tick: every tell receives its full reaction window, even after a stall.
            if (Phase == BattlePhase.PlayerAttack)
            {
                if (!rules.Counterattacks)
                {
                    Turn++;
                    Interrupted = false;
                    Phase = BattlePhase.PlayerTurn;
                    Notice = BattleNotice.NewCombo;
                }
                else if (Interrupted)
                {
                    Phase = BattlePhase.BossResult;
                    Remaining = Math.Max(BossBattleRules.MinimumResultSeconds, rules.ResultSeconds);
                    Notice = BattleNotice.AttackStopped;
                }
                else
                {
                    CurrentAttack = SelectAttack();
                    Phase = BattlePhase.BossTell;
                    double pick =
                        random.NextDouble()
                        * ((double)CurrentAttack.leftWeight + CurrentAttack.centreWeight + CurrentAttack.rightWeight);
                    BossDirection =
                        pick < CurrentAttack.leftWeight ? DodgeDirection.Left
                        : pick < (double)CurrentAttack.leftWeight + CurrentAttack.centreWeight ? DodgeDirection.Centre
                        : DodgeDirection.Right;
                    Remaining = Math.Max(BossBattleRules.MinimumTellSeconds, CurrentAttack.tellSeconds);
                    Notice = BattleNotice.BossAttacking;
                }
            }
            else if (Phase == BattlePhase.BossTell)
            {
                bool hit = playerDirection == BossDirection;
                LastReceivedDamage = hit
                    ? BattleElements.Damage(
                        CurrentAttack.damage,
                        IncomingElementMultiplier * (1 - rules.DamageReductionPercent / 100d)
                    )
                    : 0;
                if (hit)
                    PlayerHealth = Math.Max(0, PlayerHealth - LastReceivedDamage);
                LastDodged = !hit;
                Notice = BattleNotice.BossAttacked;
                Phase = PlayerHealth == 0 ? BattlePhase.Lost : BattlePhase.BossResult;
                Remaining = Math.Max(BossBattleRules.MinimumResultSeconds, CurrentAttack.resultSeconds);
            }
            else if (Phase == BattlePhase.BossResult)
            {
                Turn++;
                Interrupted = false;
                Phase = BattlePhase.PlayerTurn;
                Notice = BattleNotice.MyTurn;
            }
        }

        MonsterAttackRule SelectAttack()
        {
            double total = 0;
            foreach (var a in rules.Attacks)
                total += a.weight;
            double pick = random.NextDouble() * total;
            foreach (var a in rules.Attacks)
            {
                pick -= a.weight;
                if (pick < 0)
                    return a;
            }
            return rules.Attacks[rules.Attacks.Count - 1];
        }

        public static DodgeDirection Direction(float yawDelta, float threshold)
        {
            threshold = Math.Max(1, threshold);
            return yawDelta < -threshold ? DodgeDirection.Left
                : yawDelta > threshold ? DodgeDirection.Right
                : DodgeDirection.Centre;
        }
    }
}
