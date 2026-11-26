using UnityEngine;

namespace ArHunt
{
    /// <summary>Result list can grow; navigation remains inside the safe screen area.</summary>
    public readonly struct ResultPanelLayout
    {
        public readonly Rect Card,
            List;
        public readonly float RetryY,
            FooterY;

        public ResultPanelLayout(float width, float height, float safeTop, float safeBottom, float rowsHeight)
        {
            float wanted = 318 + rowsHeight + 24 + CozyGui.Action + 12 + CozyGui.Touch + 30;
            float available = Mathf.Max(0, height - safeTop - safeBottom);
            float actual = Mathf.Min(wanted, available);
            Card = new Rect(CozyGui.Margin, safeTop + (available - actual) * .5f, width - CozyGui.Margin * 2, actual);
            FooterY = Card.yMax - 30 - CozyGui.Touch;
            RetryY = FooterY - 12 - CozyGui.Action;
            List = new Rect(
                Card.x + CozyGui.Padding,
                Card.y + 318,
                Card.width - CozyGui.Padding * 2,
                Mathf.Max(0, RetryY - 24 - (Card.y + 318))
            );
        }
    }
}
