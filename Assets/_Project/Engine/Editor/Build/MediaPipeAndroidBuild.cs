#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEditor.Build;

namespace ArHunt.Editor
{
    /// <summary>MediaPipe's Android native libraries require the NDK C++ runtime in the player.</summary>
    public sealed class MediaPipeAndroidBuild : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            // This project's Android player and the pinned MediaPipe AAR target arm64.
            if (UnityEditor.PlayerSettings.Android.targetArchitectures != UnityEditor.AndroidArchitecture.ARM64)
                throw new BuildFailedException("MediaPipe integration currently requires Android ARM64.");
            string prebuilt = Path.Combine(AndroidExternalToolsSettings.ndkRootPath, "toolchains", "llvm", "prebuilt");
            string runtime = null;
            if (Directory.Exists(prebuilt))
                foreach (var host in Directory.GetDirectories(prebuilt))
                {
                    var candidate = Path.Combine(
                        host,
                        "sysroot",
                        "usr",
                        "lib",
                        "aarch64-linux-android",
                        "libc++_shared.so"
                    );
                    if (File.Exists(candidate))
                    {
                        runtime = candidate;
                        break;
                    }
                }
            if (runtime == null)
                throw new BuildFailedException("MediaPipe requires libc++_shared.so from the configured Android NDK.");
            string destination = Path.Combine(path, "src", "main", "jniLibs", "arm64-v8a");
            Directory.CreateDirectory(destination);
            File.Copy(runtime, Path.Combine(destination, "libc++_shared.so"), true);
        }
    }
}
#endif
