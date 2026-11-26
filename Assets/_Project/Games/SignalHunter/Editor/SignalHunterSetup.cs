using System;
using System.Collections.Generic;
using System.Linq;
using ArHunt;
using ArHunt.Editor;
using MoleHunt.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SignalHunter.Editor
{
    public static class SignalHunterSetup
    {
        public const string Root = "Assets/_Project/Games/SignalHunter";
        public const string ScenePath = Root + "/Scenes/SignalHunter_Main.unity";
        public const string SettingsPath = Root + "/Settings/GameSettings.asset";
        public const string IdentityPath = Root + "/Settings/SignalHunterIdentity.asset";

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        [MenuItem("Signal Hunter/Create Separate Game (Once)")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play first.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
                throw new InvalidOperationException("Signal Hunter already exists; setup never overwrites its data.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the current scenes before setup.");
            Folder(Root + "/Scenes");
            Folder(Root + "/Settings");
            const string sourceRoot = "Assets/_Project/Games/MoleHunt/Settings/",
                sourceSettings = sourceRoot + "GameSettings.asset";
            var map = new Dictionary<UnityEngine.Object, UnityEngine.Object>();
            // Clone the complete balance-data graph, retaining shared models, textures, shaders and sounds.
            foreach (var path in AssetDatabase.GetDependencies(sourceSettings, true))
            {
                var source = AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
                if (!source || !path.StartsWith(sourceRoot))
                    continue;
                // Each clone takes the same place under this game's Settings as its source has under the mole game's.
                string target =
                    path == sourceSettings ? SettingsPath : Root + "/Settings/" + path.Substring(sourceRoot.Length);
                Folder(System.IO.Path.GetDirectoryName(target).Replace('\\', '/'));
                if (AssetDatabase.LoadMainAssetAtPath(target))
                    throw new InvalidOperationException("Target exists: " + target);
                if (!AssetDatabase.CopyAsset(path, target))
                    throw new InvalidOperationException("Cannot copy: " + path);
                map.Add(source, AssetDatabase.LoadMainAssetAtPath(target));
            }
            foreach (var clone in map.Values)
                Remap(clone, map);
            var identity = ScriptableObject.CreateInstance<GameIdentity>();
            identity.title = "들어라! AR 시그널 헌터";
            identity.englishTitle = "Listen Up! AR Signal Hunter";
            identity.storageFolder = "SignalHunter";
            identity.preferencePrefix = "SignalHunter";
            identity.androidIdentifier = "com.graduationproject.signalhunter";
            identity.Validate();
            AssetDatabase.CreateAsset(identity, IdentityPath);
            AssetDatabase.SaveAssets();
            try
            {
                if (!AssetDatabase.CopyAsset(MoleHuntSceneSetup.ScenePath, ScenePath))
                    throw new InvalidOperationException("Scene copy failed.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                foreach (var root in scene.GetRootGameObjects())
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                    if (component)
                        Remap(component, map);
                var app = UnityEngine.Object.FindAnyObjectByType<HuntSession>();
                if (!app)
                    throw new InvalidOperationException("Session host not found.");
                app.settings = AssetDatabase.LoadAssetAtPath<GameSettings>(SettingsPath);
                app.gameIdentity = identity;
                var front = app.gameObject.AddComponent<SignalHunterApp>();
                front.session = app;
                front.identity = identity;
                app.gameObject.name = "Signal Hunter session";
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Scene save failed.");
            }
            finally
            {
                EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }

        static void Remap(UnityEngine.Object target, Dictionary<UnityEngine.Object, UnityEngine.Object> map)
        {
            var data = new SerializedObject(target);
            var property = data.GetIterator();
            while (property.Next(true))
                if (
                    property.propertyType == SerializedPropertyType.ObjectReference
                    && property.objectReferenceValue
                    && map.TryGetValue(property.objectReferenceValue, out var replacement)
                )
                    property.objectReferenceValue = replacement;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        [MenuItem("Signal Hunter/Open Game")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play first.");
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
