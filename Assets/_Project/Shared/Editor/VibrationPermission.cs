using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;

namespace MoleHunt.Editor
{
    /// <summary>Merge Android's normal vibration permission into the generated manifest.</summary>
    public sealed class VibrationPermission : IPostGenerateGradleAndroidProject
    {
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
            if (manifest.Elements("uses-permission").Any(p =>
                (string)p.Attribute(android + "name") == "android.permission.VIBRATE")) return;
            manifest.AddFirst(new XElement("uses-permission",
                new XAttribute(android + "name", "android.permission.VIBRATE")));
            document.Save(path);
        }
    }
}
