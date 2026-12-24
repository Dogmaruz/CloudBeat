using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RadioArchipelago.Editor
{
    /// <summary>Explicit project housekeeping. Never runs at import or in a player.</summary>
    public static class ProjectCleanupJobs
    {
        [MenuItem("Radio Archipelago/Project/Open current island")]
        public static void OpenCurrent()
        {
            RequireCleanEditor();
            if (EditorSceneManager.GetActiveScene().path != IslandAbyssJobs.ScenePath)
                EditorSceneManager.OpenScene(IslandAbyssJobs.ScenePath);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(IslandAbyssJobs.ScenePath);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        [MenuItem("Radio Archipelago/Project/Check public scene")]
        public static void RunChecks()
        {
            RequireCleanEditor();
            var active = EditorSceneManager.GetActiveScene();
            var enabled = EditorBuildSettings.scenes.Where(s => s.enabled).ToArray();
            if (enabled.Length != 1 || enabled[0].path != IslandAbyssJobs.ScenePath ||
                active.path != IslandAbyssJobs.ScenePath)
                throw new InvalidOperationException("The current scene must match the public Cloud Beat entry.");
            foreach (var root in active.GetRootGameObjects())
                foreach (var item in root.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) != 0)
                        throw new InvalidOperationException("Missing script on "+item.name);
            Debug.Log("CLOUD_BEAT_SCENE PASS "+active.path);
        }

        private static void RequireCleanEditor()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Finish Play Mode, compilation and unsaved scene edits before housekeeping.");
        }
    }
}
