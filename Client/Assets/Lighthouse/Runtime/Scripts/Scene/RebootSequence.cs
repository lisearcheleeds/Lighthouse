using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene.SceneBase;

namespace Lighthouse.Scene
{
    /// <summary>
    /// What the loaded scenes do in a reboot, before the Launcher scene replaces them.
    /// A reboot often follows a failure. So no scene can stop it: a failure is logged, and the other scenes still get their calls.
    /// </summary>
    static class RebootSequence
    {
        /// <summary>
        /// Saves the scenes that are on screen. A scene whose OnEnter has failed is not saved, because its state may be incomplete.
        /// </summary>
        public static async UniTask Save(IReadOnlyList<MainSceneBase> mainScenes, CancellationToken cancelToken)
        {
            foreach (var scene in mainScenes.Where(x => x.IsEntered))
            {
                await Call(scene, nameof(scene.SaveSceneState), scene.SaveSceneState, cancelToken);
            }
        }

        /// <summary>
        /// Calls OnLeave of the scenes that were entered and not left yet, and OnUnload of all scenes, in the order of an Exclusive transition.
        /// </summary>
        public static async UniTask Leave(
            IReadOnlyList<MainSceneBase> mainScenes,
            IReadOnlyList<ModuleSceneBase> moduleScenes,
            ISceneTransitionContext context,
            CancellationToken cancelToken)
        {
            await CallAll(mainScenes.Where(x => x.NeedsLeave), "OnLeave", (scene, token) => scene.Leave(context, token));
            await CallAll(moduleScenes.Where(x => x.NeedsLeave), "OnLeave", (scene, token) => scene.Leave(context, token));
            await CallAll(mainScenes, "OnUnload", (scene, _) => scene.OnUnload());
            await CallAll(moduleScenes, "OnUnload", (scene, _) => scene.OnUnload());

            UniTask CallAll(IEnumerable<SceneBase.SceneBase> scenes, string hookName, Func<SceneBase.SceneBase, CancellationToken, UniTask> hook)
            {
                return UniTask.WhenAll(scenes.Select(scene => Call(scene, hookName, token => hook(scene, token), cancelToken)));
            }
        }

        static async UniTask Call(
            SceneBase.SceneBase scene,
            string hookName,
            Func<CancellationToken, UniTask> hook,
            CancellationToken cancelToken)
        {
            cancelToken.ThrowIfCancellationRequested();
            try
            {
                var call = hook(cancelToken);
                await (call.Status.IsCompleted() ? call : call.AttachExternalCancellation(cancelToken));
            }
            catch (Exception) when (cancelToken.IsCancellationRequested)
            {
                // The application ends, and the scenes with it.
                throw new OperationCanceledException(cancelToken);
            }
            catch (Exception e)
            {
                LHLogger.LogError($"[RebootSequence] {scene.GetType().Name}.{hookName} failed. The reboot goes on.\n{e}");
            }
        }
    }
}
