using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Manages the lifecycle of main scenes: loading, unloading, enter/leave, animations, and canvas initialization.
    /// Called by transition steps via ISceneTransitionContext; not intended for direct use from game code.
    /// </summary>
    public interface IMainSceneManager
    {
        void SetEnqueueParentLifetimeScope(Func<IDisposable> enqueueParentLifetimeScope);

        UniTask Load(ISceneTransitionContext context);
        UniTask Unload(ISceneTransitionContext context);

        UniTask Enter(ISceneTransitionContext context, CancellationToken cancelToken);
        UniTask Leave(ISceneTransitionContext context, CancellationToken cancelToken);

        void ResetInAnimation(ISceneTransitionContext context);
        UniTask PlayInAnimation(ISceneTransitionContext context);
        UniTask PlayOutAnimation(ISceneTransitionContext context);

        UniTask SaveSceneState(ISceneTransitionContext context, CancellationToken cancelToken);

        ISceneCamera[] GetSceneCameraList(SceneTransitionDiff sceneTransitionDiff);
        void InitializeCanvas(ISceneTransitionContext context);

        void OnSceneTransitionFinished(ISceneTransitionContext context);

        /// <summary>
        /// The main scenes that are loaded now, entered or not. A reboot saves and leaves them.
        /// The default is for a class of the product that implements this interface itself. It ends its scenes in PreReboot.
        /// </summary>
        internal IReadOnlyList<MainSceneBase> GetLoadedScenes()
        {
            return Array.Empty<MainSceneBase>();
        }

        /// <summary>
        /// Forgets the loaded scenes. The Launcher scene replaces them after that.
        /// </summary>
        UniTask PreReboot();
    }
}
