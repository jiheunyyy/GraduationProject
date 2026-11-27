#if UNITY_ANDROID
using UnityEngine;

namespace ArHunt
{
    /// <summary>
    /// The one place that reaches into the Android runtime for the things every Android feature starts with: the
    /// running activity, a system service, the API level. Voice, haptics, performance and the settings pages ask
    /// here instead of each spelling out the Unity player bootstrap.
    /// </summary>
    public static class AndroidPlatform
    {
        /// <summary>The running activity. The caller disposes it.</summary>
        public static AndroidJavaObject Activity()
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        /// <summary>
        /// A system service by its Context name ("power", "vibrator_manager"); null when the device has none.
        /// The caller disposes it.
        /// </summary>
        public static AndroidJavaObject SystemService(string name)
        {
            using (var activity = Activity())
                return activity.Call<AndroidJavaObject>("getSystemService", name);
        }

        /// <summary>The device's Android API level (Build.VERSION.SDK_INT).</summary>
        public static int ApiLevel
        {
            get
            {
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                    return version.GetStatic<int>("SDK_INT");
            }
        }
    }
}
#endif
