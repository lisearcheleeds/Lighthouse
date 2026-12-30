using System.Linq;
using Lighthouse.Editor.Menu;
using Lighthouse.Editor.ScriptableObject;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lighthouse.Editor.PostProcess.PlayModeStart
{
    /// <summary>
    /// The only writer of EditorSceneManager.playModeStartScene.
    /// Starting Play Mode from an arbitrary open scene builds that scene's scopes before the product starts,
    /// so Play Mode is redirected to PlayModeStartSceneSettings.StartScene.
    /// While the feature is disabled, a start scene set by the project or another tool is left as it is.
    /// Does not know the Test Framework types; the test run state comes from PlayModeTestRunGuard.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayModeStartSceneProcessor
    {
        // Path of the start scene written here. Kept across domain reloads like playModeStartScene itself, so that
        // disabling the feature takes back this scene only.
        internal const string WrittenStartSceneKey = "Lighthouse.PlayModeStartSceneProcessor.WrittenStartScene";

        static PlayModeStartSceneProcessor()
        {
            // Same as SceneEditProcessor.
            if (Application.isBatchMode || BuildPipeline.isBuildingPlayer)
            {
                return;
            }

            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChangedInEditMode;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChangedInEditMode;
            PlayModeTestRunGuard.Changed -= OnTestRunChanged;
            PlayModeTestRunGuard.Changed += OnTestRunChanged;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

            // Deferred so that the settings asset is loaded or created after the AssetDatabase is ready.
            EditorApplication.delayCall += ApplyOutsidePlayMode;
        }

        static void OnActiveSceneChangedInEditMode(UnityEngine.SceneManagement.Scene oldScene, UnityEngine.SceneManagement.Scene newScene)
        {
            ApplyOutsidePlayMode();
        }

        static void OnTestRunChanged()
        {
            ApplyOutsidePlayMode();
        }

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            // ExitingEditMode re-reads the settings right before Play, so no separate path watches the settings fields.
            // This handler writes the start scene even though isPlayingOrWillChangePlaymode is already true.
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                Apply(true);
            }
        }

        static void ApplyOutsidePlayMode()
        {
            Apply(!EditorApplication.isPlayingOrWillChangePlaymode);
        }

        static void Apply(bool canWriteStartScene)
        {
            var settings = LighthouseEditor.GetOrCreateSettings<PlayModeStartSceneSettings>();
            if (settings != null)
            {
                Apply(settings, PlayModeTestRunGuard.IsTestRunActive, canWriteStartScene);
            }
        }

        // null may be written at any time: it never takes over the start of Play Mode, so the result does not depend on
        // whether the guard or this processor handles ExitingEditMode first.
        // The start scene is written only outside Play Mode or on ExitingEditMode. Writing it while playing or while
        // entering Play Mode (including the load after a domain reload) could take over a PlayMode test run.
        internal static void Apply(PlayModeStartSceneSettings settings, bool isTestRunActive, bool canWriteStartScene)
        {
            if (!settings.EnablePlayModeStartScene)
            {
                TakeBackStartScene();
                return;
            }

            var startScene = isTestRunActive ? null : ResolveStartScene(settings);
            if (startScene == null)
            {
                EditorSceneManager.playModeStartScene = null;
                SessionState.EraseString(WrittenStartSceneKey);
                return;
            }

            if (canWriteStartScene)
            {
                EditorSceneManager.playModeStartScene = startScene;
                SessionState.SetString(WrittenStartSceneKey, AssetDatabase.GetAssetPath(startScene));
            }
        }

        static void TakeBackStartScene()
        {
            var writtenPath = SessionState.GetString(WrittenStartSceneKey, string.Empty);
            if (writtenPath.Length == 0)
            {
                return;
            }

            SessionState.EraseString(WrittenStartSceneKey);
            if (AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == writtenPath)
            {
                EditorSceneManager.playModeStartScene = null;
            }
        }

        static SceneAsset ResolveStartScene(PlayModeStartSceneSettings settings)
        {
            var activeScenePath = EditorSceneManager.GetActiveScene().path;
            if (settings.ExcludedScenes.Any(scene => scene != null && AssetDatabase.GetAssetPath(scene) == activeScenePath))
            {
                return null;
            }

            if (settings.StartScene == null)
            {
                LHLogger.LogError($"[PlayModeStartSceneProcessor] {nameof(PlayModeStartSceneSettings)} is enabled but its start scene is not set.");
                return null;
            }

            return settings.StartScene;
        }
    }
}
