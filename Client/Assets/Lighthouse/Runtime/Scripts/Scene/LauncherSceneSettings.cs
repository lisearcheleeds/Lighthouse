using UnityEngine;

namespace Lighthouse.Scene
{
    // Runtime configuration is separate from Editor Play Mode start-scene selection and has no product-specific default.
    [CreateAssetMenu(menuName = "Lighthouse/Launcher Scene Settings")]
    public sealed class LauncherSceneSettings : ScriptableObject
    {
        [SerializeField] string launcherSceneName;

        public string LauncherSceneName => launcherSceneName;
    }
}
