using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using UnityEngine;
using UnityEngine.Scripting;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Implements IModuleSceneManager, tracking loaded module scenes in a list and applying Diff-based load/unload.
    /// </summary>
    [Preserve]
    public class ModuleSceneManager : IModuleSceneManager
    {
        Func<IDisposable> enqueueParentLifetimeScope;

        readonly List<ModuleSceneBase> loadedSceneModules = new();

        void IModuleSceneManager.SetEnqueueParentLifetimeScope(Func<IDisposable> enqueueParentLifetimeScope)
        {
            this.enqueueParentLifetimeScope = enqueueParentLifetimeScope;
        }

        ISceneCamera[] IModuleSceneManager.GetSceneCameraList(ModuleSceneId[] requestSceneModuleIds)
        {
            return loadedSceneModules
                .Where(s => requestSceneModuleIds.Contains(s.ModuleSceneId))
                .SelectMany(x => x.GetSceneCameraList() ?? Array.Empty<ISceneCamera>())
                .ToArray();
        }

        void IModuleSceneManager.ResetAnimation(ISceneTransitionContext context)
        {
            var targetAnimations = loadedSceneModules
                .Where(x => context.SceneTransitionDiff.NextSceneGroup.SceneModuleIds.Contains(x.ModuleSceneId))
                .ToArray();

            foreach (var targetAnimation in targetAnimations)
            {
                targetAnimation.ResetInAnimation(context);
            }
        }

        async UniTask IModuleSceneManager.PlayInAnimation(ISceneTransitionContext context)
        {
            var target = loadedSceneModules
                .Where(x => context.SceneTransitionDiff.NextSceneGroup.SceneModuleIds.Contains(x.ModuleSceneId))
                .Select(x => x.PlayInAnimation(context))
                .ToArray();

            await UniTask.WhenAll(target);
        }

        async UniTask IModuleSceneManager.PlayOutAnimation(ISceneTransitionContext context)
        {
            if (context.SceneTransitionDiff.CurrentSceneGroup == null)
            {
                return;
            }

            var target = loadedSceneModules
                .Where(x => context.SceneTransitionDiff.CurrentSceneGroup.SceneModuleIds.Contains(x.ModuleSceneId))
                .Select(x => x.PlayOutAnimation(context))
                .ToArray();

            await UniTask.WhenAll(target);
        }

        async UniTask IModuleSceneManager.Load(ISceneTransitionContext context)
        {
            if (!context.SceneTransitionDiff.LoadSceneModuleIds.Any())
            {
                return;
            }

            using (SceneLoadGuard.EnqueueParentLifetimeScope(enqueueParentLifetimeScope, nameof(ModuleSceneManager)))
            {
                var sceneIds = context.SceneTransitionDiff.LoadSceneModuleIds;
                var scenes = await SceneLoadGuard.LoadScenes<ModuleSceneBase>(sceneIds.Select(x => x.Name), nameof(ModuleSceneManager));

                foreach (var (sceneId, scene) in sceneIds.Zip(scenes, (sceneId, scene) => (sceneId, scene)))
                {
                    SceneLoadGuard.ThrowIfDifferentId(sceneId, scene.ModuleSceneId, scene, nameof(ModuleSceneManager));
                    loadedSceneModules.Add(scene);
                }
            }
        }

        async UniTask IModuleSceneManager.Unload(ISceneTransitionContext context)
        {
            if (!context.SceneTransitionDiff.UnloadSceneModuleIds.Any())
            {
                return;
            }

            var unloadSceneModules = loadedSceneModules.Where(x => context.SceneTransitionDiff.UnloadSceneModuleIds.Contains(x.ModuleSceneId)).ToArray();
            await UniTask.WhenAll(unloadSceneModules.Select(s => s.Unload()));

            await UniTask.WhenAll(unloadSceneModules.Select(s => UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(s.ModuleSceneId.Name).ToUniTask()));

            foreach (var unloadSceneModule in unloadSceneModules)
            {
                loadedSceneModules.Remove(unloadSceneModule);
            }
        }

        async UniTask IModuleSceneManager.Enter(ISceneTransitionContext context, CancellationToken cancellationToken)
        {
            var target = loadedSceneModules
                .Where(x => context.SceneTransitionDiff.NextSceneGroup.SceneModuleIds.Contains(x.ModuleSceneId))
                .Select(x => x.Enter(context, cancellationToken))
                .ToArray();

            await UniTask.WhenAll(target);
        }

        async UniTask IModuleSceneManager.Leave(ISceneTransitionContext context, CancellationToken cancellationToken)
        {
            if (context.SceneTransitionDiff.CurrentSceneGroup == null)
            {
                return;
            }

            var target = loadedSceneModules
                .Where(x => context.SceneTransitionDiff.CurrentSceneGroup.SceneModuleIds.Contains(x.ModuleSceneId))
                .Select(x => x.Leave(context, cancellationToken))
                .ToArray();

            await UniTask.WhenAll(target);
        }

        void IModuleSceneManager.InitializeCanvas(ISceneTransitionContext context)
        {
            foreach (var sceneModule in loadedSceneModules)
            {
                if (context.SceneTransitionDiff.LoadSceneModuleIds.Contains(sceneModule.ModuleSceneId) && sceneModule is ICanvasSceneBase canvasSceneModule)
                {
                    canvasSceneModule.InitializeCanvas(context.SceneCameraManager.UICamera);
                }
            }
        }

        void IModuleSceneManager.OnSceneTransitionFinished(ISceneTransitionContext context)
        {
            foreach (var sceneModule in loadedSceneModules)
            {
                if (context.SceneTransitionDiff.NextSceneGroup.SceneModuleIds.Contains(sceneModule.ModuleSceneId))
                {
                    sceneModule.OnSceneTransitionFinished(context.SceneTransitionDiff);
                }
            }
        }

        IReadOnlyList<ModuleSceneBase> IModuleSceneManager.GetLoadedScenes()
        {
            return loadedSceneModules.ToArray();
        }

        UniTask IModuleSceneManager.PreReboot()
        {
            loadedSceneModules.Clear();
            return UniTask.CompletedTask;
        }
    }
}
