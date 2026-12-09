using ArHunt;
using UnityEngine;

namespace SignalHunter
{
    /// <summary>
    /// The player's choice (settings) to give the hand signs with buttons instead of the camera. Remembered on the
    /// device. The settings popup changes it and the battle screen reads it.
    /// </summary>
    public sealed class ManualSignSetting
    {
        readonly HuntSession session;
        bool? on;

        public ManualSignSetting(HuntSession session) => this.session = session;

        string Key => GameIdentity.KeyOf(session.gameIdentity, "ManualSigns");

        public bool On
        {
            get
            {
                on ??= PlayerPrefs.GetInt(Key, 0) == 1;
                return on.Value;
            }
            set
            {
                if (On == value)
                    return;
                on = value;
                // Discard an in-flight pose from the previous input mode without hiding the hand mask.
                if (session.HandForeground)
                    session.HandForeground.ResetGestureInput();
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
