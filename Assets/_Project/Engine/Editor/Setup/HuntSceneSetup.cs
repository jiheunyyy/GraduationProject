using System;
using System.Linq;
using ArHunt;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ArHunt.Editor
{
    public static class HuntSceneSetup
    {
        const string EngineRoot = "Assets/_Project/Engine";
        const string ArPrefab = EngineRoot + "/ARRig/Prefabs/XR Origin (AR Rig).prefab";

        public static object Create(string root, string scenePath, string settingsPath, string title, Action<HuntSession> configure = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save your open scene before creating a scene.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath))
                throw new InvalidOperationException(
                    "Scene already exists: " + scenePath
                );
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArPrefab);
            if (!prefab)
                throw new InvalidOperationException("AR rig prefab is missing.");
            EnsureFolder(root + "/Scenes");
            EnsureFolder(root + "/Settings");
            EnsureFolder(EngineRoot + "/Materials");
            var settings = AssetDatabase.LoadAssetAtPath<GameSettings>(settingsPath);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<GameSettings>();
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            var original = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var app = new GameObject(title + " session").AddComponent<HuntSession>();
                app.settings = settings;
                app.boardRoot = new GameObject("Board frame - one unit equals one metre").transform;
                var view = app.boardRoot.gameObject.AddComponent<BoardView>();
                app.boardView = view;
                view.floorMaterial = Material("Floor", new Color(.14f, .19f, .19f));
                view.observedMaterial = Material("Observed", new Color(.15f, .39f, .32f));
                view.walkableMaterial = Material("MovementOnly", new Color(.12f, .24f, .37f));
                view.outsideMaterial = Material("Excluded", new Color(.14f, .15f, .18f));
                view.signalMaterial = Material("Signal", new Color(.28f, 1, .76f));
                view.requestMaterial = Material("InputRequest", new Color(1, .66f, .25f));
                var audio = new GameObject("Underground movement audio");
                audio.transform.SetParent(app.boardRoot, false);
                app.audioOutput = audio.AddComponent<AudioOutput>();

                app.desktopRig = new GameObject("Desktop rig");
                var camera = new GameObject("PC camera", typeof(Camera), typeof(AudioListener));
                camera.transform.SetParent(app.desktopRig.transform, false);
                camera.tag = "MainCamera";
                var pcCamera = camera.GetComponent<Camera>();
                pcCamera.nearClipPlane = .03f;
                pcCamera.farClipPlane = 100;
                pcCamera.fieldOfView = 65;
                pcCamera.clearFlags = CameraClearFlags.SolidColor;
                pcCamera.backgroundColor = new Color(.035f, .055f, .065f);
                camera.transform.position = new Vector3(0, settings.desktopEyeHeight, -1.9f);
                camera.transform.rotation = Quaternion.Euler(30, 0, 0);
                app.desktopInput = app.desktopRig.AddComponent<DesktopInputAdapter>();
                app.desktopInput.playerCamera = pcCamera;

                app.arRig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                app.arRig.name = "AR rig - camera and tracking only";
                foreach (var behaviour in app.arRig.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    var type = behaviour.GetType();
                    if ((type.Namespace ?? "").Contains("Interaction.Toolkit") && type.Name != "InputActionManager")
                    {
                        behaviour.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(behaviour);
                    }
                }
                var origin = app.arRig.GetComponent<XROrigin>();
                origin.transform.localScale = Vector3.one;
                var planes = app.arRig.GetComponent<ARPlaneManager>();
                planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
                PrefabUtility.RecordPrefabInstancePropertyModifications(planes);
                var anchors = app.arRig.GetComponent<ARAnchorManager>() ?? app.arRig.AddComponent<ARAnchorManager>();
                app.arInput = app.arRig.AddComponent<ArInputAdapter>();
                app.arInput.playerCamera = origin.Camera;
                app.arInput.raycasts = app.arRig.GetComponent<ARRaycastManager>();
                app.arInput.anchors = anchors;
                app.arInput.boardRoot = app.boardRoot;
                if (!origin.Camera.GetComponent<AudioListener>())
                    origin.Camera.gameObject.AddComponent<AudioListener>();
                app.arSession = new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));
                app.arRig.SetActive(false);
                app.arSession.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(app.arRig);
                app.hud = app.gameObject.AddComponent<HuntHud>();
                app.hud.bootstrap = app;
                configure?.Invoke(app);
                if (!EditorSceneManager.SaveScene(scene, scenePath))
                    throw new InvalidOperationException("Scene save failed.");
                AssetDatabase.SaveAssetIfDirty(settings);
            }
            catch
            {
                EditorSceneManager.CloseScene(scene, true);
                if (original.IsValid() && original.isLoaded)
                    SceneManager.SetActiveScene(original);
                throw;
            }
            // Open only the new game to avoid duplicate listeners.
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return new
            {
                scene = scenePath,
                settings = settingsPath,
                sharedCore = "ArHunt.Core",
            };
        }

        static Material Material(string name, Color color)
        {
            string path = EngineRoot + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material)
                return material;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader)
                throw new InvalidOperationException("URP Unlit shader is missing.");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            int split = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }
    }
}
