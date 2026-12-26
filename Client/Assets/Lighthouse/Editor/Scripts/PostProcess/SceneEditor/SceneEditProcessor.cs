using System.Linq;
using Lighthouse.Editor.Menu;
using Lighthouse.Editor.ScriptableObject;
using Lighthouse.EditorTool;
using Lighthouse.Scene.SceneBase;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lighthouse.Editor.PostProcess.SceneEditor
{
    /// <summary>
    /// This creates a temporary GameObject for use while editing in the Unity Editor.
    /// It must not exist in Play Mode, where the app has its own camera, EventSystem and AudioListener.
    /// </summary>
    [InitializeOnLoad]
    public static class SceneEditProcessor
    {
        internal static SceneEditSettings Settings { get; private set; }

        static SceneEditProcessor()
        {
            if (Application.isBatchMode || BuildPipeline.isBuildingPlayer)
            {
                return;
            }

            // Not at once: when a project is opened for the first time, for example after a clone, its settings are not imported yet.
            // Default settings would replace them.
            EditorApplication.delayCall += () => Setup(LighthouseEditor.GetOrCreateSettings<SceneEditSettings>());
        }

        // Tests call this with their own settings, also in batch mode.
        internal static void Setup(SceneEditSettings settings)
        {
            Settings = settings;

            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.sceneClosed -= OnSceneClosed;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            if (settings == null || !settings.EnableSceneEditProcess)
            {
                return;
            }

            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorSceneManager.sceneClosed += OnSceneClosed;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.delayCall += UpdateEditorOnlyObject;
        }

        static void OnSceneOpened(UnityEngine.SceneManagement.Scene scene, OpenSceneMode mode)
        {
            UpdateEditorOnlyObject();
        }

        // Other scenes can still be open.
        static void OnSceneClosed(UnityEngine.SceneManagement.Scene scene)
        {
            UpdateEditorOnlyObject();
        }

        // All changes count: after ExitingEditMode, an entry that is cancelled ends with ExitingPlayMode, not with EnteredEditMode.
        static void OnPlayModeStateChanged(PlayModeStateChange mode)
        {
            UpdateEditorOnlyObject();
        }

        static void UpdateEditorOnlyObject()
        {
            UpdateEditorOnlyObject(EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode);
        }

        // Tests call this instead of entering Play Mode. A cancelled entry would leave Application.exitCancellationToken
        // cancelled until the next one, and other tests need that token.
        internal static void UpdateEditorOnlyObject(bool isPlayMode)
        {
            DestroyEditorOnlyObject();
            if (!isPlayMode)
            {
                InitEditorOnlyObject();
            }
        }

        static void InitEditorOnlyObject()
        {
            if (Settings == null || !Settings.EnableSceneEditProcess || Settings.CanvasSceneEditorOnlyObject == null)
            {
                return;
            }

            var canvasSceneBaseList = GetCanvasSceneBaseList();
            if (!canvasSceneBaseList.Any())
            {
                return;
            }

            var editorOnlyObject = Object.Instantiate(Settings.CanvasSceneEditorOnlyObject);
            editorOnlyObject.name = Settings.EditorOnlyObjectName;

            SetHideFlags(editorOnlyObject.transform, HideFlags.DontSave);

            foreach (var editorOnlyComponent in editorOnlyObject.GetComponents<IEditorOnlyObjectCanvasScene>())
            {
                editorOnlyComponent.Apply(canvasSceneBaseList);
            }
        }

        // An object with HideFlags.DontSave stays when its scene is closed or Play Mode starts. Then it belongs to no scene,
        // so the roots of the loaded scenes are not enough. Objects in Prefab Mode are in a preview scene.
        static void DestroyEditorOnlyObject()
        {
            var editorOnlyObjectList = Resources.FindObjectsOfTypeAll<MonoBehaviour>()
                .Where(x => x is IEditorOnlyObjectCanvasScene && x.transform.parent == null)
                .Where(x => !EditorUtility.IsPersistent(x) && !EditorSceneManager.IsPreviewSceneObject(x))
                .Select(x => x.gameObject)
                .Distinct()
                .ToArray();
            foreach (var editorOnlyObject in editorOnlyObjectList)
            {
                foreach (var editorOnlyComponent in editorOnlyObject.GetComponents<IEditorOnlyObjectCanvasScene>())
                {
                    editorOnlyComponent.Revoke();
                }

                Object.DestroyImmediate(editorOnlyObject);
            }
        }

        static ICanvasSceneBase[] GetCanvasSceneBaseList()
        {
            return Enumerable.Range(0, SceneManager.sceneCount)
                .Select(SceneManager.GetSceneAt)
                .Where(scene => scene.IsValid() && scene.isLoaded)
                .SelectMany(scene => scene.GetRootGameObjects())
                .SelectMany(x => x.GetComponents<ICanvasSceneBase>())
                .ToArray();
        }

        static void SetHideFlags(Transform obj, HideFlags flags)
        {
            obj.gameObject.hideFlags = flags;
            foreach (var child in obj.Cast<Transform>())
            {
                SetHideFlags(child, flags);
            }
        }
    }
}
