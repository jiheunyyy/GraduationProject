using System;
using System.Collections.Generic;
using System.Linq;

namespace ArHunt.Core
{
    /// <summary>
    /// How many charges (AP, BP) a hunter holds and how many seconds bring one back. A game states them in its
    /// catalog; Default is what a model made without one uses.
    /// </summary>
    public readonly struct ChargeRules
    {
        public readonly int Maximum,
            RefillSeconds;

        public ChargeRules(int maximum, int refillSeconds)
        {
            if (maximum < 1 || refillSeconds < 1)
                throw new ArgumentException("Invalid charge rules");
            Maximum = maximum;
            RefillSeconds = refillSeconds;
        }

        public static readonly ChargeRules Default = new ChargeRules(5, 600);
    }

    [Serializable]
    public sealed class ActionCharges
    {
        public int current = ChargeRules.Default.Maximum;
        public long lastRefillUtc;

        public void Refresh(long now, ChargeRules rules)
        {
            current = Math.Max(0, Math.Min(rules.Maximum, current));
            if (lastRefillUtc <= 0 || now < lastRefillUtc || current == rules.Maximum)
            {
                lastRefillUtc = now;
                return;
            }
            long steps = (now - lastRefillUtc) / rules.RefillSeconds;
            if (steps <= 0)
                return;
            current = (int)Math.Min(rules.Maximum, current + steps);
            lastRefillUtc = current == rules.Maximum ? now : lastRefillUtc + steps * rules.RefillSeconds;
        }

        public bool TrySpend(long now, ChargeRules rules)
        {
            Refresh(now, rules);
            if (current == 0)
                return false;
            current--;
            return true;
        }

        public long SecondsToNextCharge(long now, ChargeRules rules)
        {
            Refresh(now, rules);
            return current == rules.Maximum ? 0 : Math.Max(0, rules.RefillSeconds - (now - lastRefillUtc));
        }
    }
}
