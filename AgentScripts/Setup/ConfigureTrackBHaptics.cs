using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using MoleHunt.TrackB;

public static class ConfigureTrackBHaptics
{
    public static object Apply()
    {
        //게임 실행중 확인
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play first.");
        var original = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(MoleHunt.Editor.DemoBuildMenu.TrackB);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(MoleHunt.Editor.DemoBuildMenu.TrackB, OpenSceneMode.Additive);
        if (scene.isDirty) throw new Exception("Save the current Track B edits first.");
        try
        {
            //ARsoundDemo 컴포넌트를 찾아 demo에 담는다
            var demo = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ARSoundDemo>(true)).Single();
            Undo.RecordObject(demo, "Enable distance vibration");
            demo.useVibration = true;
            demo.vibrationStrength = 0.85f;
            EditorUtility.SetDirty(demo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            //진동을 켜고 최대 강도로 설정
            return new { scene = scene.path, demo.useVibration, demo.vibrationStrength, followsFinalAudio = true };
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
    }
}
