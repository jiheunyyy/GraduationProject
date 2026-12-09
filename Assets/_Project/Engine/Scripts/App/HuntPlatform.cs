using UnityEngine.XR.ARFoundation;

namespace ArHunt
{
    /// <summary>
    /// The device a session runs on: what it can do, and the steps only it takes. A PC (the editor) plays on a
    /// made-up floor with a mouse and a keyboard; the phone scans a real floor through its AR camera. The rest of the
    /// engine asks for a capability by name and does not ask which device this is.
    /// </summary>
    public abstract class HuntPlatform
    {
        protected readonly HuntSession app;

        protected HuntPlatform(HuntSession app) => this.app = app;

        /// <summary>The player's device as both platforms offer it (see IInputAdapter).</summary>
        public abstract IInputAdapter Viewer { get; }

        /// <summary>The floor is scanned and confirmed before a round. Without it the floor is made up and a round can start at once.</summary>
        public abstract bool ScansFloor { get; }

        /// <summary>An AR camera looks at the room: a session to run, tracking that can be lost, camera frames, depth, anchors and hand signs.</summary>
        public abstract bool HasArCamera { get; }

        /// <summary>The camera's picture can be read for hand signs. The picture's mapping is written for Android alone.</summary>
        public abstract bool ReadsCameraImage { get; }

        /// <summary>A microphone listens for the player's word while the game asks for it.</summary>
        public abstract bool HearsVoice { get; }

        /// <summary>A mouse and a keyboard: a pointer to release, a key that starts, a click that places.</summary>
        public abstract bool HasPointer { get; }

        /// <summary>Held in the hand: the system can take the focus away without pausing the app, and the frame budget is watched.</summary>
        public abstract bool Handheld { get; }

        /// <summary>The AR camera's manager, or null where there is no AR camera.</summary>
        public abstract ARCameraManager ArCamera { get; }

        /// <summary>Whether the room is tracked now. Always so where nothing has to be tracked.</summary>
        public abstract bool WorldTracked { get; }

        /// <summary>Turns this platform's rig on and the other's off.</summary>
        public abstract void Select();

        /// <summary>Sets the screen up once the session's parts exist.</summary>
        public abstract void ConfigureScreen();

        /// <summary>Reads this frame's input and tells the round where the player stands.</summary>
        public abstract void Poll();
    }
}
