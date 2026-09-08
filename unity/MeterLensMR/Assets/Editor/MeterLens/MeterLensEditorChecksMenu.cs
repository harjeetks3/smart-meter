// Menu entry that runs the play-mode interaction checks for the MeterLens slice.
// Enters Play Mode in MeterLensScene, spawns the check runner, and writes Logs/meterlens_editor_checks.txt.

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MeterLens.EditorTools
{
    public static class MeterLensEditorChecksMenu
    {
        private const string Flag = "MeterLens.RunChecksOnEnterPlay";

        [MenuItem("MeterLens/3. Run Editor Interaction Checks (Play Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Spawn();
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.path != MeterLensSceneBuilder.ScenePath)
            {
                if (active.isDirty)
                {
                    Debug.LogError($"[MeterLens] Scene '{active.name}' has unsaved changes; save or discard before running checks.");
                    return;
                }
                EditorSceneManager.OpenScene(MeterLensSceneBuilder.ScenePath, OpenSceneMode.Single);
            }

            SessionState.SetBool(Flag, true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false))
                {
                    SessionState.SetBool(Flag, false);
                    Spawn();
                }
            };
        }

        private static void Spawn()
        {
            if (Object.FindAnyObjectByType<MeterLens.Diagnostics.MeterLensEditorChecks>() != null) return;
            new GameObject("MeterLensEditorChecks").AddComponent<MeterLens.Diagnostics.MeterLensEditorChecks>();
        }
    }
}
