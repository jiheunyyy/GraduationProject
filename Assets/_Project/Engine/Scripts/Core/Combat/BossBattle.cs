using System;
using System.Collections.Generic;

namespace ArHunt.Core
{
    public enum BattlePhase
    {
        PlayerTurn,
        PlayerAttack,
        BossTell,
        BossResult,
        Won,
        Lost,
    }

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

    public enum SpellAcquisition
    {
        Level,
        RecipeCraft,
    }

    public sealed class AttackSpell
    {
        public readonly string Id,
            Name;
        public readonly IReadOnlyList<HandSign> Sequence;
        public readonly int Damage;
        public SpellAcquisition Acquisition { get; }
        public int UnlockLevel { get; } = 1;
        public string ElementId { get; }

        public AttackSpell(
            string id,
            string name,
            int damage,
            SpellPresentation presentation,
            SpellAcquisition acquisition,
            int unlockLevel,
            string elementId,
            params HandSign[] sequence
        )
            : this(id, name, damage, presentation, sequence)
        {
            Acquisition = acquisition;
            UnlockLevel = unlockLevel;
            ElementId = elementId;
        }

        public SpellPresentation Presentation { get; }

        public AttackSpell(
            string id,
            string name,
            int damage,
            SpellPresentation presentation,
            params HandSign[] sequence
        )
            : this(id, name, damage, sequence)
        {
            Presentation = presentation.Copy();
        }

        public AttackSpell(string id, string name, int damage, params HandSign[] sequence)
        {
            Id = id;
            Name = name;
            Sequence = Array.AsReadOnly((HandSign[])sequence.Clone());
            Damage = damage;
        }

        public bool Matches(IReadOnlyList<HandSign> combo)
        {
            if (combo == null || combo.Count != Sequence.Count)
                return false;
            for (int i = 0; i < Sequence.Count; i++)
                if (combo[i] != Sequence[i])
                    return false;
            return true;
        }
    }

    public sealed class AttackSpellCatalog
    {
        const HandSign S = HandSign.Scissors,
            R = HandSign.Rock,
            P = HandSign.Paper;
        public IReadOnlyList<AttackSpell> All { get; }

        public AttackSpellCatalog(IEnumerable<AttackSpell> spells)
        {
            if (spells == null)
                throw new ArgumentNullException(nameof(spells));
            All = new List<AttackSpell>(spells).AsReadOnly();
        }

        public AttackSpell Find(IReadOnlyList<HandSign> combo)
        {
            if (combo == null || combo.Count == 0)
                return null;
            foreach (var s in All)
                if (s.Matches(combo))
                    return s;
            return null;
        }

        // "주먹" everywhere: the one-pose spell is 펀치 and the test guide says 주먹. 바위 is only the enum's English name.
        public static string SignName(HandSign sign) =>
            sign == S ? "가위"
            : sign == R ? "주먹"
            : sign == P ? "보"
            : "없음";

        public static string PartName(BossPart part) =>
            part switch
            {
                BossPart.Head => "머리",
                BossPart.Body => "몸통",
                BossPart.Hand => "손",
                BossPart.Foot => "발",
                _ => "빗나감",
            };

        public static string DirectionName(DodgeDirection d) =>
            d == DodgeDirection.Left ? "왼쪽"
            : d == DodgeDirection.Right ? "오른쪽"
            : "가운데";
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
        public bool Counterattacks => rules.counterattacks;
        public int MaximumBossHealth => rules.bossHealth;
        public int MaximumPlayerHealth => rules.playerHealth;
        public float DamageReductionPercent => rules.damageReductionPercent;
        public int LastReceivedDamage { get; private set; }

        /// <summary>The boss's last strike went to a side the player was not facing.</summary>
        public bool LastDodged { get; private set; }
        public double SpellElementMultiplier => elements.Outgoing(Spell?.ElementId);
        public double IncomingElementMultiplier => elements.Incoming(CurrentAttack?.elementId);
        public double LastAttackElementMultiplier { get; private set; } = 1;
        public float DodgeAngle =>
            CurrentAttack?.dodgeAngle
            ?? (rules.counterattacks ? rules.attacks[0].dodgeAngle : MonsterAttackRule.DefaultDodgeAngle);
        public string AttackName => CurrentAttack?.name ?? (rules.counterattacks ? rules.attacks[0].name : "");
        public int LastDamage { get; private set; }
        public BossPart LastHitPart { get; private set; } = BossPart.Miss;
        public string Message { get; private set; } = "손동작을 보여 주세요";
        public string LastSpell { get; private set; }
        public AttackSpell Spell => spells.Find(combo);
        public bool CanAttack => Phase == BattlePhase.PlayerTurn && Spell != null;
        public bool Finished => Phase == BattlePhase.Won || Phase == BattlePhase.Lost;

        /// <summary>The weapon's share of a spell's damage as a multiplier (1: no weapon, or one that does not apply to this spell).</summary>
        public double AttackBonus(string spellElementId) =>
            1
            + (
                Math.Max(0, rules.attackBonusPercent)
                + (
                    !string.IsNullOrEmpty(rules.elementAttackBonusId) && rules.elementAttackBonusId == spellElementId
                        ? Math.Max(0, rules.elementAttackBonusPercent)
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
            elements = rules.elements ?? BattleElements.Neutral;
            if (
                !float.IsFinite(rules.damageReductionPercent)
                || rules.damageReductionPercent < 0
                || rules.damageReductionPercent > 100
            )
                throw new ArgumentException("Invalid player damage reduction");
            if (
                rules.parts == null
                || rules.parts.Length == 0
                || rules.counterattacks && (rules.attacks == null || rules.attacks.Length == 0)
            )
                throw new ArgumentException("Monster rules are required.");
            BossHealth = Math.Max(1, rules.bossHealth);
            PlayerHealth = Math.Max(1, rules.playerHealth);
            Combo = combo.AsReadOnly();
        }

        public bool Add(HandSign sign)
        {
            if (Phase != BattlePhase.PlayerTurn || sign == HandSign.None || (int)sign < 1 || (int)sign > 3)
                return false;
            if (combo.Count >= Math.Max(1, rules.maximumCombo))
            {
                Message = "입력 한도에 도달했어요";
                return false;
            }
            if (combo.Count > 0 && combo[combo.Count - 1] == sign)
            {
                Message = "직전과 다른 손동작을 보여 주세요";
                return false;
            }
            combo.Add(sign);
            Message = CanAttack ? "조준 후 공격하세요" : "아직 정하지 않은 기술이에요";
            return true;
        }

        public void ClearCombo()
        {
            if (Phase == BattlePhase.PlayerTurn)
            {
                combo.Clear();
                Message = "콤보를 다시 시작해요";
            }
        }

        MonsterPartRule Part(BossPart part) =>
            rules.parts == null ? null : Array.Find(rules.parts, p => p.part == part);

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
            bool stops = rules.counterattacks && (Part(part)?.interruptsAttack ?? false);
            Interrupted = stops && !Braced;
            InterruptRefused = stops && Braced;
            if (Interrupted)
                bracedThroughTurn = Turn + Math.Max(0, rules.interruptRestTurns);
            Message =
                part == BossPart.Miss
                    ? $"{LastSpell}, MISS"
                    : $"{LastSpell}, {AttackSpellCatalog.PartName(part)} {LastDamage} 피해";
            if (Interrupted)
                Message += ", 다음 공격 차단";
            else if (InterruptRefused)
                Message += ", 보스가 버텼어요";
            combo.Clear();
            Phase = BossHealth == 0 ? BattlePhase.Won : BattlePhase.PlayerAttack;
            Remaining = Math.Max(BossBattleRules.MinimumAttackSeconds, rules.attackSeconds);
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
                if (!rules.counterattacks)
                {
                    Turn++;
                    Interrupted = false;
                    Phase = BattlePhase.PlayerTurn;
                    Message = "새 콤보를 만들어 주세요";
                }
                else if (Interrupted)
                {
                    Phase = BattlePhase.BossResult;
                    Remaining = Math.Max(BossBattleRules.MinimumResultSeconds, rules.resultSeconds);
                    Message = "부위 타격 성공! 보스가 이번 공격을 못 해요";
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
                    Message = CurrentAttack.name;
                }
            }
            else if (Phase == BattlePhase.BossTell)
            {
                bool hit = playerDirection == BossDirection;
                LastReceivedDamage = hit
                    ? BattleElements.Damage(
                        CurrentAttack.damage,
                        IncomingElementMultiplier * (1 - rules.damageReductionPercent / 100d)
                    )
                    : 0;
                if (hit)
                    PlayerHealth = Math.Max(0, PlayerHealth - LastReceivedDamage);
                LastDodged = !hit;
                Message = hit
                    ? $"보스 {AttackSpellCatalog.DirectionName(BossDirection)} 공격, {LastReceivedDamage} 피해"
                    : $"보스 {AttackSpellCatalog.DirectionName(BossDirection)} 공격, 회피 성공!";
                Phase = PlayerHealth == 0 ? BattlePhase.Lost : BattlePhase.BossResult;
                Remaining = Math.Max(BossBattleRules.MinimumResultSeconds, CurrentAttack.resultSeconds);
            }
            else if (Phase == BattlePhase.BossResult)
            {
                Turn++;
                Interrupted = false;
                Phase = BattlePhase.PlayerTurn;
                Message = "내 턴! 새 콤보를 만들어 주세요";
            }
        }

        MonsterAttackRule SelectAttack()
        {
            double total = 0;
            foreach (var a in rules.attacks)
                total += a.weight;
            double pick = random.NextDouble() * total;
            foreach (var a in rules.attacks)
            {
                pick -= a.weight;
                if (pick < 0)
                    return a;
            }
            return rules.attacks[rules.attacks.Length - 1];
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
