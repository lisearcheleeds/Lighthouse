using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using UnityEngine;
using VContainer;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Implements IMainSceneManager, loading main scenes additively and tracking them in a dictionary keyed by MainSceneId.
    /// </summary>
    public class MainSceneManager : IMainSceneManager
    {
        readonly Dictionary<MainSceneId, MainSceneBase> loadedScenes = new();

        Func<IDisposable> enqueueParentLifetimeScope;

        [Inject]
        public MainSceneManager()
        {
        }

        void IMainSceneManager.SetEnqueueParentLifetimeScope(Func<IDisposable> enqueueParentLifetimeScope)
        {
            this.enqueueParentLifetimeScope = enqueueParentLifetimeScope;
        }

        ISceneCamera[] IMainSceneManager.GetSceneCameraList(SceneTransitionDiff sceneTransitionDiff)
        {
            if (loadedScenes.ContainsKey(sceneTransitionDiff.NextMainSceneId))
            {
                return loadedScenes[sceneTransitionDiff.NextMainSceneId].GetSceneCameraList();
            }

            return Array.Empty<ISceneCamera>();
        }

        void IMainSceneManager.InitializeCanvas(ISceneTransitionContext context)
        {
            if (!loadedScenes.TryGetValue(context.SceneTransitionDiff.NextMainSceneId, out var scene))
            {
                return;
            }

            if (scene is ICanvasSceneBase canvasSceneBase)
            {
                canvasSceneBase.InitializeCanvas(context.SceneCameraManager.UICamera);
            }
        }

        async UniTask IMainSceneManager.Enter(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            if (!loadedScenes.TryGetValue(context.SceneTransitionDiff.NextMainSceneId, out var scene))
            {
                return;
            }

            await scene.Enter(context, cancelToken);
        }

        async UniTask IMainSceneManager.Leave(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            if (context.SceneTransitionDiff.CurrentMainSceneId == null
                || !loadedScenes.TryGetValue(context.SceneTransitionDiff.CurrentMainSceneId, out var scene))
            {
                return;
            }

            await scene.Leave(context, cancelToken);
        }

        void IMainSceneManager.ResetInAnimation(ISceneTransitionContext context)
        {
            if (!loadedScenes.TryGetValue(context.SceneTransitionDiff.NextMainSceneId, out var scene))
            {
                return;
            }

            scene.ResetInAnimation(context);
        }

        async UniTask IMainSceneManager.PlayInAnimation(ISceneTransitionContext context)
        {
            if (!loadedScenes.TryGetValue(context.SceneTransitionDiff.NextMainSceneId, out var scene))
            {
                return;
            }

            await scene.PlayInAnimation(context);
        }

        async UniTask IMainSceneManager.PlayOutAnimation(ISceneTransitionContext context)
        {
            if (context.SceneTransitionDiff.CurrentMainSceneId == null
                || !loadedScenes.TryGetValue(context.SceneTransitionDiff.CurrentMainSceneId, out var scene))
            {
                return;
            }

            await scene.PlayOutAnimation(context);
        }

        async UniTask IMainSceneManager.SaveSceneState(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            if (context.SceneTransitionDiff.CurrentMainSceneId == null
                || !loadedScenes.TryGetValue(context.SceneTransitionDiff.CurrentMainSceneId, out var scene))
            {
                return;
            }

            await scene.SaveSceneState(cancelToken);
        }

        async UniTask IMainSceneManager.Load(ISceneTransitionContext context)
        {
            if (context.SceneTransitionDiff.IsInnerGroupTransition)
            {
                return;
            }

            using (SceneLoader.EnqueueParentLifetimeScope(enqueueParentLifetimeScope, nameof(MainSceneManager)))
            {
                var sceneIds = context.SceneTransitionDiff.LoadMainSceneIds;
                var scenes = await SceneLoader.LoadScenes<MainSceneBase>(sceneIds.Select(x => x.Name), nameof(MainSceneManager));

                foreach (var (sceneId, scene) in sceneIds.Zip(scenes, (sceneId, scene) => (sceneId, scene)))
                {
                    SceneLoader.ThrowIfDifferentId(sceneId, scene.MainSceneId, scene, nameof(MainSceneManager));
                    loadedScenes.Add(sceneId, scene);
                }
            }
        }

        async UniTask IMainSceneManager.Unload(ISceneTransitionContext context)
        {
            if (context.SceneTransitionDiff.IsInnerGroupTransition)
            {
                return;
            }

            var unloadTargetMainScenes = loadedScenes
                .Where(loadedScene => context.SceneTransitionDiff.UnloadMainSceneIds.Contains(loadedScene.Key))
                .ToArray();

            // Before OnUnload, so that a reboot does not call it again when the unload fails.
            foreach (var unloadTargetMainScene in unloadTargetMainScenes)
            {
                loadedScenes.Remove(unloadTargetMainScene.Key);
            }

            await UniTask.WhenAll(unloadTargetMainScenes.Select(s => s.Value.OnUnload()));

            await UniTask.WhenAll(unloadTargetMainScenes.Select(s => UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(s.Key.Name).ToUniTask()));
        }

        void IMainSceneManager.OnSceneTransitionFinished(ISceneTransitionContext context)
        {
            if (!loadedScenes.TryGetValue(context.SceneTransitionDiff.NextMainSceneId, out var scene))
            {
                return;
            }

            scene.OnSceneTransitionFinished(context.SceneTransitionDiff);
        }

        IReadOnlyList<MainSceneBase> IMainSceneManager.GetLoadedScenes()
        {
            return loadedScenes.Values.ToArray();
        }

        async UniTask IMainSceneManager.PreReboot()
        {
            // SceneManager has saved and left them already, so this does nothing then.
            // Behind a wrapper of the product, SceneManager cannot reach the scenes, and this is what saves them.
            await RebootSequence.Save(loadedScenes.Values.ToArray(), CancellationToken.None);
            loadedScenes.Clear();
        }
    }
}
