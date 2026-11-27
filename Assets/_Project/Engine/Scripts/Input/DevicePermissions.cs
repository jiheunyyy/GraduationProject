using System.Collections.Generic;
using System.Threading;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace ArHunt
{
    /// <summary>
    /// The device permissions the game needs - the camera for AR, the microphone for the voice word - and the way
    /// into the system settings, where a permission refused for good is given back. Anywhere but on an Android
    /// device everything counts as granted.
    /// </summary>
    public static class DevicePermissions
    {
        public enum Answer
        {
            None,
            Granted,
            Refused,
        }

        const string AppDetailsSettings = "android.settings.APPLICATION_DETAILS_SETTINGS",
            VoiceInputSettings = "android.settings.VOICE_INPUT_SETTINGS";

        // The system may answer on another thread, so the answer waits here until the game takes it.
        static int cameraAnswer;

        public static bool CameraGranted
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
                return true;
#endif
            }
        }

        /// <summary>
        /// Asks once for everything still missing (when the game is first entered). Nothing waits for the answers:
        /// each permission is checked again where it is needed.
        /// </summary>
        public static void RequestMissing()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            var missing = new List<string>();
            foreach (string permission in new[] { Permission.Camera, Permission.Microphone })
                if (!Permission.HasUserAuthorizedPermission(permission))
                    missing.Add(permission);
            if (missing.Count > 0)
                Permission.RequestUserPermissions(missing.ToArray());
#endif
        }

        /// <summary>Asks for the camera; the answer arrives through TakeCameraAnswer.</summary>
        public static void RequestCamera()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Interlocked.Exchange(ref cameraAnswer, (int)Answer.None);
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => Interlocked.Exchange(ref cameraAnswer, (int)Answer.Granted);
            callbacks.PermissionDenied += _ => Interlocked.Exchange(ref cameraAnswer, (int)Answer.Refused);
            Permission.RequestUserPermission(Permission.Camera, callbacks);
#else
            Interlocked.Exchange(ref cameraAnswer, (int)Answer.Granted);
#endif
        }

        /// <summary>The answer to the last RequestCamera, once: taking it clears it.</summary>
        public static Answer TakeCameraAnswer() => (Answer)Interlocked.Exchange(ref cameraAnswer, (int)Answer.None);

        /// <summary>Opens this app's page in the system settings (its permissions are there). False when it could not be opened.</summary>
        public static bool OpenAppSettings() => OpenSettings(AppDetailsSettings, true);

        /// <summary>Opens the system's voice input settings. False when they could not be opened.</summary>
        public static bool OpenVoiceInputSettings() => OpenSettings(VoiceInputSettings, false);

        static bool OpenSettings(string action, bool ofThisApp)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = new AndroidJavaObject("android.content.Intent", action))
                {
                    if (ofThisApp)
                        using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                        using (
                            var uri = uriClass.CallStatic<AndroidJavaObject>(
                                "parse",
                                "package:" + Application.identifier
                            )
                        )
                            intent.Call<AndroidJavaObject>("setData", uri).Dispose();
                    activity.Call("startActivity", intent);
                }
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Permissions] settings: " + e.Message);
                return false;
            }
#else
            return true;
#endif
        }
    }
}
