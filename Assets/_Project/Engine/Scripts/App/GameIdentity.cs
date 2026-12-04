using System;
using System.IO;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    /// <summary>Product identity only. Gameplay rules remain in each game's settings asset.</summary>
    [CreateAssetMenu(menuName = "AR Hunt/Game Identity")]
    public sealed class GameIdentity : ScriptableObject
    {
        /// <summary>
        /// Storage folder and preference prefix of a scene with no identity asset: a scratch scene, not a game.
        /// Each game names its own in its identity asset.
        /// </summary>
        public const string DefaultName = "ArHunt";
        public static string DefaultStorageDirectory => Path.Combine(Application.persistentDataPath, DefaultName);

        public string title;
        public string englishTitle;
        public string storageFolder;
        public string preferencePrefix;
        public string androidIdentifier;

        [Tooltip("스토어에 등록한 개인정보처리방침 주소. 앱 안에서도 이 주소로 가는 길을 보여 줍니다. 비워 두면 보여 주지 않습니다.")]
        public string privacyPolicyUrl;
        public string StorageDirectory => Path.Combine(Application.persistentDataPath, storageFolder);

        /// <summary>Where a scene's game keeps its files; a scene with no identity asset keeps the default folder.</summary>
        public static string StorageOf(GameIdentity identity) =>
            identity ? identity.StorageDirectory : DefaultStorageDirectory;

        /// <summary>The name a scene's game saves a preference under; a scene with no identity asset keeps the default prefix.</summary>
        public static string KeyOf(GameIdentity identity, string name) =>
            (identity ? identity.preferencePrefix : DefaultName) + "." + name;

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

    /// <summary>
    /// A product front end the shared verifications can drive: they set its saved progress and its guide aside for
    /// the length of a case, and put the session back on its usual hunt target afterwards.
    /// </summary>
    public interface IVerifiableFrontEnd
    {
        /// <summary>While set, the session runs without the player's saved progress.</summary>
        bool VerificationMode { get; set; }

        /// <summary>The guide stands in front of what a verification drives, so a case turns it off.</summary>
        bool GuidesEnabled { get; set; }

        /// <summary>The hunt target the session returns to after a case that selected another.</summary>
        MonsterDefinition FallbackMonster { get; }
    }
}
