using System;
using System.IO;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Product identity only. Gameplay rules remain in each game's settings asset.</summary>
    [CreateAssetMenu(menuName = "Signal Hunter/Game Identity")]
    public sealed class GameIdentity : ScriptableObject
    {
        public string title;
        public string englishTitle;
        public string storageFolder;
        public string preferencePrefix;
        public string androidIdentifier;
        public string StorageDirectory => Path.Combine(Application.persistentDataPath, storageFolder);

        public void Validate()
        {
            if (
                string.IsNullOrWhiteSpace(title)
                || string.IsNullOrWhiteSpace(storageFolder)
                || storageFolder == "."
                || storageFolder == ".."
                || storageFolder.IndexOfAny(new[] { '/', '\\', ':' }) >= 0
                || string.IsNullOrWhiteSpace(preferencePrefix)
                || string.IsNullOrWhiteSpace(androidIdentifier)
            )
                throw new InvalidOperationException(
                    "Game identity requires a title, local storage folder, preference prefix and Android identifier."
                );
        }
    }

    /// <summary>Optional product front end. The shared flow still owns scan preparation and gameplay HUD.</summary>
    public interface IGameFrontEnd
    {
        void DrawHome(float width, float height);
    }
}
