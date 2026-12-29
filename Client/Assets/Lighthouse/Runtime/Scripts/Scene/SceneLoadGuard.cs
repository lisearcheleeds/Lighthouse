using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lighthouse.Scene
{
    /// <summary>
    /// The part of loading that MainSceneManager and ModuleSceneManager share.
    /// Everything that fails here is a mistake in the project setup, so the messages name what is missing and how to add it.
    /// </summary>
    static class SceneLoadGuard
    {
        public static IDisposable EnqueueParentLifetimeScope(Func<IDisposable> enqueueParentLifetimeScope, string managerName)
        {
            if (enqueueParentLifetimeScope == null)
            {
                throw new InvalidOperationException(
                    $"[{managerName}] The parent LifetimeScope of the scenes is not set. " +
                    $"Call I{managerName}.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(yourLifetimeScope)) before the first transition.");
            }

            return enqueueParentLifetimeScope.Invoke();
        }

        // Unity activates each scene as soon as it is loaded. OnLoad hides it in the same frame, before the rendering,
        // and does not wait for the other scenes.
        public static async UniTask<TSceneBase[]> LoadScenes<TSceneBase>(IEnumerable<string> sceneNames, string managerName)
            where TSceneBase : SceneBase.SceneBase
        {
            var operations = new List<UniTask>();
            var loads = sceneNames.Select(LoadScene).ToArray();

            // Also when one of them fails: the LifetimeScopes of the others still need their parent.
            await UniTask.WhenAll(operations);
            return await UniTask.WhenAll(loads);

            async UniTask<TSceneBase> LoadScene(string sceneName)
            {
                operations.Add(LoadSceneAsync(sceneName, managerName).ToUniTask());
                await UniTask.WaitUntil(() =>
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByName(sceneName);
                    return scene.IsValid() && scene.isLoaded;
                });

                var sceneBase = FindSceneBase<TSceneBase>(sceneName, managerName);
                await sceneBase.OnLoad();
                await UniTask.SwitchToMainThread();
                return sceneBase;
            }
        }

        static AsyncOperation LoadSceneAsync(string sceneName, string managerName)
        {
            var operation = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);

            // Unity returns null instead of throwing when the scene is not part of the build.
            if (operation == null)
            {
                throw new InvalidOperationException(
                    $"[{managerName}] The scene '{sceneName}' could not be loaded. " +
                    "Add it to the scene list of the build and enable it there. The name of the scene file must be the name of the scene id.");
            }

            return operation;
        }

        static TSceneBase FindSceneBase<TSceneBase>(string sceneName, string managerName) where TSceneBase : Component
        {
            var sceneBase = UnityEngine.SceneManagement.SceneManager
                .GetSceneByName(sceneName)
                .GetRootGameObjects()
                .Select(x => x.GetComponent<TSceneBase>())
                .FirstOrDefault(x => x != null);

            if (sceneBase == null)
            {
                throw new InvalidOperationException(
                    $"[{managerName}] The scene '{sceneName}' has no {typeof(TSceneBase).Name} on a root GameObject. " +
                    $"Attach a class that inherits {typeof(TSceneBase).Name} to a GameObject at the root of the scene.");
            }

            return sceneBase;
        }

        // Scenes are looked up by the id of their component. With another id, the scene would stay loaded but never be entered.
        public static void ThrowIfDifferentId<TSceneId>(TSceneId requestedId, TSceneId actualId, Component sceneBase, string managerName)
            where TSceneId : class, IEquatable<TSceneId>
        {
            if (!requestedId.Equals(actualId))
            {
                throw new InvalidOperationException(
                    $"[{managerName}] The scene of the id '{requestedId}' was loaded, but {typeof(TSceneId).Name} of {sceneBase.GetType().Name} in that scene returns '{actualId}'. " +
                    "Return the id of the scene that contains the component.");
            }
        }
    }
}
