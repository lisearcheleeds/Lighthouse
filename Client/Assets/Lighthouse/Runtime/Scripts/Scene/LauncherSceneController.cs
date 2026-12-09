using System;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;
using VContainer;

namespace Lighthouse.Scene
{
    // Keep only the settings reference; Unity remains the owner of loaded-scene state.
    public sealed class LauncherSceneController : ILauncherSceneController
    {
        readonly LauncherSceneSettings launcherSceneSettings;

        // Missing settings must fail at construction; an unset name must fail before checking scene presence.
        [Inject]
        public LauncherSceneController(LauncherSceneSettings launcherSceneSettings)
        {
            this.launcherSceneSettings = launcherSceneSettings ?? throw new ArgumentNullException(nameof(launcherSceneSettings));
        }

        public async UniTask UnloadLauncherSceneAsync()
        {
            var sceneName = GetLauncherSceneName();
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return;
            }

            var operation = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
            if (operation == null)
            {
                throw new InvalidOperationException($"Could not start unloading launcher scene '{sceneName}'.");
            }

            await operation.ToUniTask();
        }

        // Await Unity completion and propagate failures; cleanup, PreReboot and entry navigation stay with the caller.
        public async UniTask ReloadLauncherSceneAsync()
        {
            var sceneName = GetLauncherSceneName();
            var operation = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                throw new InvalidOperationException($"Could not start reloading launcher scene '{sceneName}'.");
            }

            await operation.ToUniTask();
        }

        string GetLauncherSceneName()
        {
            var sceneName = launcherSceneSettings.LauncherSceneName;
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                throw new InvalidOperationException("LauncherSceneSettings.LauncherSceneName must be set.");
            }

            return sceneName;
        }
    }
}
