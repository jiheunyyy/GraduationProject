using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// What the session reads from the player's device, whichever platform supplies it: the PC rig or the phone in
    /// AR. Where the player stands and looks, whether that can be relied on, and the buttons under their thumb.
    /// How each platform finds its floor and places the board stays with its own adapter.
    /// </summary>
    public interface IInputAdapter
    {
        PlayerPose Pose { get; }

        /// <summary>The camera the player sees through.</summary>
        Camera Camera { get; }

        /// <summary>Whether the pose can be relied on now: always on a PC, while the board's anchor is tracked in AR.</summary>
        bool Tracking { get; }

        /// <summary>The source this device's button inputs are recorded under.</summary>
        HuntInputSource ButtonSource { get; }

        /// <summary>Sends a button input from where the player stands. False when the device could not place it.</summary>
        bool Submit(HuntInputKind kind, BoardFrame frame, IHuntInputSink sink);
    }
}
