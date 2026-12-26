using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene.SceneCamera;
using UnityEngine;

namespace Lighthouse.Scene.SceneBase
{
    /// <summary>
    /// Abstract base MonoBehaviour that defines the scene lifecycle.
    /// Manages the Enter/Leave flow including OnSetup (called once on first enter),
    /// OnEnter, OnLeave, and in/out animation hooks.
    /// A hook may end on another thread. The callers go on on the main thread.
    /// </summary>
    public abstract class SceneBase : MonoBehaviour
    {
        bool initialized;
        bool isUnloaded;

        /// <summary>The last OnEnter has completed, and the scene has not been left since.</summary>
        internal bool IsEntered { get; private set; }

        /// <summary>OnEnter has been called, also when it has failed, and the scene has not been left since.</summary>
        internal bool NeedsLeave { get; private set; }

        public virtual ISceneCamera[] GetSceneCameraList()
        {
            return Array.Empty<ISceneCamera>();
        }

        public virtual UniTask OnLoad()
        {
            // This method may be called immediately after the scene assets are loaded, before the Inject process runs.
            // If Injection is required, consider using OnSetup instead.
            gameObject.SetActive(false);
            return UniTask.CompletedTask;
        }

        public virtual UniTask OnUnload()
        {
            return UniTask.CompletedTask;
        }

        public async UniTask Enter(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            if (!initialized)
            {
                initialized = true;
                await OnSetup();
                await UniTask.SwitchToMainThread();

                // Another scene of the same transition may have failed in the meantime.
                cancelToken.ThrowIfCancellationRequested();
            }

            IsEntered = false;
            NeedsLeave = true;
            isUnloaded = false;
            await OnEnter(context, cancelToken);
            await UniTask.SwitchToMainThread();
            IsEntered = true;
        }

        public async UniTask Leave(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            if (IsLeftBy(context))
            {
                IsEntered = false;
                NeedsLeave = false;
            }

            await OnLeave(context, cancelToken);
            await UniTask.SwitchToMainThread();
        }

        /// <summary>
        /// Calls OnUnload, but not again when the unload has failed after it and is tried once more, or is followed by a reboot.
        /// </summary>
        internal async UniTask Unload()
        {
            if (isUnloaded)
            {
                return;
            }

            isUnloaded = true;
            await OnUnload();
            await UniTask.SwitchToMainThread();
        }

        public virtual void ResetInAnimation(ISceneTransitionContext context)
        {
        }

        public async UniTask PlayInAnimation(ISceneTransitionContext context)
        {
            // NOTE: InAnimation events are independent because they are expected to wait in WhenAll().
            OnBeginInAnimation(context);
            await InAnimation(context);
            await UniTask.SwitchToMainThread();
            OnCompleteInAnimation(context);
        }

        public async UniTask PlayOutAnimation(ISceneTransitionContext context)
        {
            // NOTE: OutAnimation events are independent because they are expected to wait in WhenAll().
            OnBeginOutAnimation(context);
            await OutAnimation(context);
            await UniTask.SwitchToMainThread();
            OnCompleteOutAnimation(context);
        }

        public virtual void OnSceneTransitionFinished(SceneTransitionDiff sceneTransitionDiff)
        {
        }

        // OnLeave is also called for a module scene that stays for the next main scene.
        private protected virtual bool IsLeftBy(ISceneTransitionContext context)
        {
            return true;
        }

        protected virtual UniTask OnSetup()
        {
            // NOTE: If your setup requires TransitionData then that's not the right idea.
            return UniTask.CompletedTask;
        }

        protected virtual UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            // For a scene that calls this earlier than Enter, like the one of the screen stacks.
            NeedsLeave = true;
            return UniTask.CompletedTask;
        }

        protected virtual UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            return UniTask.CompletedTask;
        }

        protected virtual void OnBeginInAnimation(ISceneTransitionContext context)
        {
        }

        protected virtual UniTask InAnimation(ISceneTransitionContext context)
        {
            return UniTask.CompletedTask;
        }

        protected virtual void OnCompleteInAnimation(ISceneTransitionContext context)
        {
        }

        protected virtual void OnBeginOutAnimation(ISceneTransitionContext context)
        {
        }

        protected virtual UniTask OutAnimation(ISceneTransitionContext context)
        {
            return UniTask.CompletedTask;
        }

        protected virtual void OnCompleteOutAnimation(ISceneTransitionContext context)
        {
        }
    }
}
