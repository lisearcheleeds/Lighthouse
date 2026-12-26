using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// Lets SceneManager.LoadSceneAsync load scenes that are built by code, so that tests can use the real scene managers
    /// without scene files or changes to the build settings. Scenes that are not registered behave as usual.
    /// </summary>
    sealed class RuntimeSceneApi : SceneManagerAPI, IDisposable
    {
        readonly Dictionary<string, Type> rootComponents = new();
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

        // The scene gets one root GameObject. It has the component, or no component when the type is null.
        public void Register(string sceneName, Type rootComponent)
        {
            rootComponents.Add(sceneName, rootComponent);
        }

        protected override AsyncOperation LoadSceneAsyncByNameOrIndex(string sceneName, int sceneBuildIndex, LoadSceneParameters parameters, bool mustCompleteNextFrame)
        {
            if (sceneName == null || !rootComponents.TryGetValue(sceneName, out var rootComponent))
            {
                return base.LoadSceneAsyncByNameOrIndex(sceneName, sceneBuildIndex, parameters, mustCompleteNextFrame);
            }

            var root = new GameObject(sceneName);
            if (rootComponent != null)
            {
                root.AddComponent(rootComponent);
            }

            SceneManager.MoveGameObjectToScene(root, SceneManager.CreateScene(sceneName));

            // The scene is ready. Callers only need some operation that they can wait for.
            return Resources.UnloadUnusedAssets();
        }
    }
}
