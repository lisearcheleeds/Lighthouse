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

        AsyncOperation lastLoad;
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

        // The registered roots of the scenes that are loaded now. A component may have added more roots to its scene.
        public IReadOnlyList<GameObject> GetRoots()
        {
            return scenes
                .Where(scene => scene.isLoaded)
                .Select(scene => scene.GetRootGameObjects().First())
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

            // Unity activates one scene per frame. What starts after UnloadUnusedAssets ends in a later frame than what started before it.
            if (lastLoad is { isDone: false })
            {
                Resources.UnloadUnusedAssets();
            }

            // Finds nothing. It ends like the loading of a scene: in a later frame, before Update.
            AsyncOperation operation = Resources.LoadAsync(runtimeSceneName);
            lastLoad = operation;
            if (parameters.loadSceneMode == LoadSceneMode.Additive)
            {
                operation.completed += _ => CreateScene(runtimeSceneName, runtimeSceneName, addComponents);
                return operation;
            }

            var replacedScenes = GetRoots().Select(replacedRoot => replacedRoot.scene).ToArray();

            // After a reboot that has failed, the next one replaces the Launcher scene by itself. CreateScene cannot use the name twice.
            var isReplacingItself = replacedScenes.Any(replacedScene => replacedScene.name == runtimeSceneName);
            CreateScene(isReplacingItself ? $"{runtimeSceneName} (new)" : runtimeSceneName, runtimeSceneName, addComponents);
            foreach (var replacedScene in replacedScenes)
            {
                operation = SceneManager.UnloadSceneAsync(replacedScene);
            }

            return operation;
        }

        void CreateScene(string sceneName, string rootName, Action<GameObject> addComponents)
        {
            var scene = SceneManager.CreateScene(sceneName);
            scenes.Add(scene);
            if (rootName == launcherSceneName)
            {
                launcherScene = scene;
            }

            var root = new GameObject(rootName);
            root.SetActive(false);
            addComponents(root);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.SetActive(true);
        }

        bool IsLauncher(int buildIndex)
        {
            return launcherSceneName != null && buildIndex == 0;
        }
    }
}
