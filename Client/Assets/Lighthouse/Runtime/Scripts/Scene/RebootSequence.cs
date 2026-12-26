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
                await Call(scene, nameof(scene.SaveSceneState), scene.SaveSceneState, cancelToken, cancelToken);
            }
        }

        /// <summary>
        /// Calls OnLeave of the scenes that were entered and not left yet, and OnUnload of all scenes, in the order of an Exclusive transition.
        /// All calls share the time limit. When it is over, the calls that are left are made without waiting for their end.
        /// </summary>
        public static async UniTask Leave(
            IReadOnlyList<MainSceneBase> mainScenes,
            IReadOnlyList<ModuleSceneBase> moduleScenes,
            ISceneTransitionContext context,
            TimeSpan timeLimit,
            CancellationToken cancelToken)
        {
            using var waitCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancelToken);
            using var timer = waitCancellationTokenSource.CancelAfterSlim(timeLimit, DelayType.Realtime);
            var waitCancelToken = waitCancellationTokenSource.Token;

            await CallAll(mainScenes.Where(x => x.NeedsLeave), "OnLeave", (scene, token) => scene.Leave(context, token));
            await CallAll(moduleScenes.Where(x => x.NeedsLeave), "OnLeave", (scene, token) => scene.Leave(context, token));
            await CallAll(mainScenes, "OnUnload", (scene, _) => scene.Unload());
            await CallAll(moduleScenes, "OnUnload", (scene, _) => scene.Unload());

            UniTask CallAll(IEnumerable<SceneBase.SceneBase> scenes, string hookName, Func<SceneBase.SceneBase, CancellationToken, UniTask> hook)
            {
                return UniTask.WhenAll(scenes.Select(scene => Call(scene, hookName, token => hook(scene, token), waitCancelToken, cancelToken)));
            }
        }

        static async UniTask Call(
            SceneBase.SceneBase scene,
            string hookName,
            Func<CancellationToken, UniTask> hook,
            CancellationToken waitCancelToken,
            CancellationToken cancelToken)
        {
            cancelToken.ThrowIfCancellationRequested();
            if (scene == null)
            {
                // Gone already, for example because the product has loaded another scene in Single mode.
                return;
            }

            try
            {
                var call = hook(waitCancelToken);
                await (call.Status.IsCompleted() ? call : call.AttachExternalCancellation(waitCancelToken));
            }
            catch (Exception) when (cancelToken.IsCancellationRequested)
            {
                // The application ends, and the scenes with it.
                throw new OperationCanceledException(cancelToken);
            }
            catch (OperationCanceledException) when (waitCancelToken.IsCancellationRequested)
            {
                LHLogger.LogError($"[RebootSequence] {scene.GetType().Name}.{hookName} did not end in time. The reboot goes on without waiting for it.");
            }
            catch (Exception e)
            {
                LHLogger.LogError($"[RebootSequence] {scene.GetType().Name}.{hookName} failed. The reboot goes on.\n{e}");
            }
            finally
            {
                await UniTask.SwitchToMainThread();
            }
        }
    }
}
