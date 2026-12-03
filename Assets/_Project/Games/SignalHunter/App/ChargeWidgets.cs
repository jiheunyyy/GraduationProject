using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// How AP and BP are drawn, the same on the menu and on a result card: the orbs as they stand now, and the price
    /// inside a button that spends one.
    /// </summary>
    internal static class ChargeWidgets
    {
        /// <summary>The height of a line of orbs.</summary>
        internal const float Line = 40;

        /// <summary>AP or BP as orbs; where there is room, also the minutes until the next one comes back.</summary>
        internal static void Draw(
            ProgressStore progress,
            Rect rect,
            string caption,
            string orb,
            ActionCharges charges,
            bool boxed = true,
            Color? ink = null
        )
        {
            // The countdown to the next orb, minutes and seconds, while one is missing.
            long seconds = progress.SecondsToNextCharge(charges, SignalHunterApp.Now);
            SignalSkin.Charges(
                rect,
                caption,
                orb,
                charges.current,
                progress.ChargeMaximum,
                seconds > 0 ? $"{seconds / 60:00}:{seconds % 60:00}" : null,
                boxed,
                ink
            );
        }

        /// <summary>What an action takes, inside its button: one orb and the count.</summary>
        internal static void Cost(Rect row, string orb, Color ink)
        {
            const float size = SignalSkin.OrbSize;
            float x = row.center.x - (size + 5 + 12) * .5f;
            SignalSkin.DrawIcon(new Rect(x, row.center.y - size * .5f, size, size), SignalSkin.Icon(orb), false, true);
            CozyGui.Title(
                new Rect(x + size + 5, row.y - 2, 24, row.height + 4),
                "1",
                18,
                ink,
                TextAnchor.MiddleLeft,
                true
            );
        }
    }
}
