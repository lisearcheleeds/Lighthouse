using System;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Treats the scene at build index 0 as the Launcher scene, as required by the setup guide.
    /// </summary>
    internal sealed class BuildIndexLauncherSceneLoader : ILauncherSceneLoader
    {
        const int LauncherSceneBuildIndex = 0;

        public async UniTask LoadLauncherSceneSingle()
        {
            var operation = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(LauncherSceneBuildIndex, LoadSceneMode.Single);
            if (operation == null)
            {
                throw new InvalidOperationException(
                    $"[ApplicationLauncher] Could not load the Launcher scene (build index {LauncherSceneBuildIndex}). " +
                    "Add the Launcher scene to Build Profiles / Build Settings at index 0.");
            }

            await operation.ToUniTask();
        }

        public async UniTask UnloadLauncherScene()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByBuildIndex(LauncherSceneBuildIndex);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                // Not loaded (e.g. Play Mode entered from another scene in the Editor). Nothing to do.
                return;
            }

            if (UnityEngine.SceneManagement.SceneManager.loadedSceneCount <= 1)
            {
                throw new InvalidOperationException(
                    "[ApplicationLauncher] The Launcher scene is the only loaded scene, so it cannot be unloaded. " +
                    "The entry transition did not load any scene (check CanTransition of the entry transition data).");
            }

            var operation = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
            if (operation == null)
            {
                throw new InvalidOperationException("[ApplicationLauncher] Could not unload the Launcher scene.");
            }

            await operation.ToUniTask();
        }
    }
}
