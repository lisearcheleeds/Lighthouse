using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// Lets SceneManager.LoadSceneAsync load scenes that are built by code, so that tests can use the real scene managers
    /// without scene files or changes to the build settings. Scenes that are not registered behave as usual.
    /// </summary>
    public sealed class RuntimeSceneApi : SceneManagerAPI, IDisposable
    {
        readonly Dictionary<string, Action<GameObject>> builders = new();
        readonly List<UnityScene> scenes = new();
        readonly SceneManagerAPI previousApi;

        string launcherSceneName;
        UnityScene launcherScene;

        public RuntimeSceneApi()
        {
            previousApi = overrideAPI;
            overrideAPI = this;
        }

        public void Dispose()
        {
            overrideAPI = previousApi;
        }

        // The scene gets one root GameObject. The action adds the components, and they wake up in their scene.
        // A later registration replaces the one before.
        public void Register(string sceneName, Action<GameObject> addComponents)
        {
            builders[sceneName] = addComponents;
        }

        // Puts the scene at build index 0 as well.
        public void RegisterLauncher(string sceneName, Action<GameObject> addComponents)
        {
            Register(sceneName, addComponents);
            launcherSceneName = sceneName;
        }

        // The roots of the registered scenes that are loaded now.
        public IReadOnlyList<GameObject> GetRoots()
        {
            return scenes
                .Where(scene => scene.isLoaded)
                .Select(scene => scene.GetRootGameObjects().Single())
                .ToArray();
        }

        protected override UnityScene GetSceneByBuildIndex(int buildIndex)
        {
            return IsLauncher(buildIndex) ? launcherScene : base.GetSceneByBuildIndex(buildIndex);
        }

        protected override AsyncOperation LoadSceneAsyncByNameOrIndex(string sceneName, int sceneBuildIndex, LoadSceneParameters parameters, bool mustCompleteNextFrame)
        {
            var runtimeSceneName = sceneName == null && IsLauncher(sceneBuildIndex) ? launcherSceneName : sceneName;
            if (runtimeSceneName == null || !builders.TryGetValue(runtimeSceneName, out var addComponents))
            {
                return base.LoadSceneAsyncByNameOrIndex(sceneName, sceneBuildIndex, parameters, mustCompleteNextFrame);
            }

            var replacedScenes = parameters.loadSceneMode == LoadSceneMode.Single
                ? GetRoots().Select(replacedRoot => replacedRoot.scene).ToArray()
                : Array.Empty<UnityScene>();

            // After a reboot that has failed, the next one replaces the Launcher scene by itself. CreateScene cannot use the name twice.
            var isReplacingItself = replacedScenes.Any(replacedScene => replacedScene.name == runtimeSceneName);
            var scene = SceneManager.CreateScene(isReplacingItself ? $"{runtimeSceneName} (new)" : runtimeSceneName);
            scenes.Add(scene);
            if (runtimeSceneName == launcherSceneName)
            {
                launcherScene = scene;
            }

            var root = new GameObject(runtimeSceneName);
            root.SetActive(false);
            addComponents(root);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.SetActive(true);

            // The scene is ready. Callers only need some operation that they can wait for. This one finds nothing.
            AsyncOperation operation = Resources.LoadAsync(runtimeSceneName);
            foreach (var replacedScene in replacedScenes)
            {
                operation = SceneManager.UnloadSceneAsync(replacedScene);
            }

            return operation;
        }

        bool IsLauncher(int buildIndex)
        {
            return launcherSceneName != null && buildIndex == 0;
        }
    }
}
