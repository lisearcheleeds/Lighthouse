using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Lighthouse.Editor.ScriptableObject
{
    /// <summary>
    /// Settings for the scene the Editor enters Play Mode from.
    /// Applied by PlayModeStartSceneProcessor. Holds values only; which scene to use is decided by the processor.
    /// Disabled by default so that importing the package does not change how Play Mode starts.
    /// </summary>
    public class PlayModeStartSceneSettings : UnityEngine.ScriptableObject
    {
        [SerializeField] bool enablePlayModeStartScene;

        [SerializeField] SceneAsset startScene;

        // Scenes that are meant to be played on their own (benchmarks, sandboxes).
        // While one of these is the active scene, Play Mode starts from it instead of the start scene.
        [SerializeField] SceneAsset[] excludedScenes = System.Array.Empty<SceneAsset>();

        public bool EnablePlayModeStartScene => enablePlayModeStartScene;

        public SceneAsset StartScene => startScene;

        public IReadOnlyList<SceneAsset> ExcludedScenes => excludedScenes;
    }
}
