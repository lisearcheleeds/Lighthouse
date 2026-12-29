using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Lighthouse.Editor.ScriptableObject
{
    /// <summary>
    /// Settings for how the Editor enters Play Mode.
    /// Applied by PlayModeStartSceneProcessor and PlayModeCompileGuard. Holds values only; what to do with them is decided there.
    /// Both are disabled by default so that importing the package does not change how Play Mode starts.
    /// </summary>
    public class PlayModeStartSceneSettings : UnityEngine.ScriptableObject
    {
        [SerializeField] bool enablePlayModeStartScene;

        [SerializeField] SceneAsset startScene;

        // Scenes that are meant to be played on their own (benchmarks, sandboxes).
        // While one of these is the active scene, Play Mode starts from it instead of the start scene.
        [SerializeField] SceneAsset[] excludedScenes = System.Array.Empty<SceneAsset>();

        // Has an effect only while the domain reload on entering Play Mode is disabled.
        [SerializeField] bool enablePlayModeCompileGuard;

        public bool EnablePlayModeStartScene => enablePlayModeStartScene;

        public SceneAsset StartScene => startScene;

        public IReadOnlyList<SceneAsset> ExcludedScenes => excludedScenes;

        public bool EnablePlayModeCompileGuard => enablePlayModeCompileGuard;
    }
}
