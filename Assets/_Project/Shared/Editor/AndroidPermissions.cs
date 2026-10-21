using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;

namespace MoleHunt.Editor
{
    /// <summary>
    /// Merge the permissions the game needs into the generated Android manifest. Unity adds RECORD_AUDIO by itself
    /// only when code calls its Microphone API; the voice scare uses the system speech recogniser instead, so the
    /// permission must be declared here or the runtime request is refused without a dialog.
    /// </summary>
    public sealed class AndroidPermissions : IPostGenerateGradleAndroidProject
    {
        static readonly string[] Required = { "android.permission.VIBRATE", "android.permission.RECORD_AUDIO" };
        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            AddToManifest(Path.Combine(path, "src/main/AndroidManifest.xml"));
        }

        public static void AddToManifest(string path)
        {
            var document = XDocument.Load(path);
            XNamespace android = "http://schemas.android.com/apk/res/android";
            var manifest = document.Root;
            bool changed = false;
            foreach (var permission in Required)
            {
                if (manifest.Elements("uses-permission").Any(p => (string)p.Attribute(android + "name") == permission)) continue;
                manifest.AddFirst(new XElement("uses-permission", new XAttribute(android + "name", permission)));
                changed = true;
            }
            if (changed) document.Save(path);
        }
    }
}
