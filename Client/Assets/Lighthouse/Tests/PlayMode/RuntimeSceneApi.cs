using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// Lets SceneManager.LoadSceneAsync load scenes that are built by code, so that tests can use the real scene managers
    /// without scene files or changes to the build settings. Scenes that are not registered behave as usual.
    /// </summary>
    public sealed class RuntimeSceneApi : SceneManagerAPI, IDisposable
    {
        readonly Dictionary<string, Action<GameObject>> builders = new();
        readonly SceneManagerAPI previousApi;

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

        // The roots of the registered scenes that are loaded now.
        public IReadOnlyList<GameObject> GetRoots()
        {
            return Enumerable.Range(0, SceneManager.sceneCount)
                .Select(SceneManager.GetSceneAt)
                .Where(scene => scene.isLoaded && builders.ContainsKey(scene.name))
                .Select(scene => scene.GetRootGameObjects().Single())
                .ToArray();
        }

        protected override AsyncOperation LoadSceneAsyncByNameOrIndex(string sceneName, int sceneBuildIndex, LoadSceneParameters parameters, bool mustCompleteNextFrame)
        {
            if (sceneName == null || !builders.TryGetValue(sceneName, out var addComponents))
            {
                return base.LoadSceneAsyncByNameOrIndex(sceneName, sceneBuildIndex, parameters, mustCompleteNextFrame);
            }

            var root = new GameObject(sceneName);
            root.SetActive(false);
            addComponents(root);
            SceneManager.MoveGameObjectToScene(root, SceneManager.CreateScene(sceneName));
            root.SetActive(true);

            // The scene is ready. Callers only need some operation that they can wait for. This one finds nothing.
            return Resources.LoadAsync(sceneName);
        }
    }
}
