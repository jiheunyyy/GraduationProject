using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// A product front end that draws the settings popup itself, wherever it is opened (its menu, a hunt, a battle);
    /// without one the shared settings card is used. Opening, closing and pausing stay with FlowHud.
    /// </summary>
    public interface ISettingsFrontEnd
    {
        void OnSettingsOpened();

        /// <summary>Called inside a GUI pass (CozyGui units) while FlowHud.SettingsOpen.</summary>
        void DrawSettings(float width, float height);
    }
}
