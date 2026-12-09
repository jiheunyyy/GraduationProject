using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>A product front end that draws the end of a hunt itself; without one the shared result card is used.</summary>
    public interface IHuntResultFrontEnd
    {
        /// <summary>Called inside the HUD's GUI pass (CozyGui units), once the catch or the escape has played out.</summary>
        void DrawHuntResult(Core.HuntRound round, float width, float height);
    }
}
