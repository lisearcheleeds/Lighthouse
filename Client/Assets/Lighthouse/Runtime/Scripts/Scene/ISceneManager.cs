using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Top-level facade for scene navigation. Exposes TransitionScene, BackScene, and PreReboot.
    /// IsTransition indicates whether a transition is currently in progress.
    /// CurrentMainSceneId is the main scene of the last completed transition (null before the first one and after PreReboot).
    /// Products reboot through IApplicationLauncher.Reboot.
    /// </summary>
    public interface ISceneManager
    {
        bool IsTransition { get; }

        MainSceneId CurrentMainSceneId { get; }

        /// <summary>
        /// Transitions to the next main scene and adds it to the history.
        /// Throws LHSceneTransitionRefusedException, and changes nothing, during another transition or a reboot, for the current main scene,
        /// and when backMainSceneId is not in the history.
        /// Throws OperationCanceledException when the application or the owning scope ends, or when a step is cancelled.
        /// CurrentMainSceneId and the history then stay as they were after the last completed transition.
        /// </summary>
        UniTask TransitionScene(
            TransitionDataBase nextTransitionData,
            TransitionType transitionType = TransitionType.Auto,
            MainSceneId backMainSceneId = null);

        /// <summary>
        /// Returns to the nearest scene in the history that can be returned to. Does nothing when there is none.
        /// Throws LHSceneTransitionRefusedException, and changes nothing, during another transition or a reboot.
        /// Throws OperationCanceledException when cancelled, like TransitionScene. The left entries and the target are then gone from the history.
        /// </summary>
        UniTask BackScene(TransitionType transitionType = TransitionType.Auto);

        /// <summary>
        /// Ends the scenes, so that a reboot can replace them: saves the scene on screen, calls OnLeave and OnUnload of the loaded scenes,
        /// and clears the history. What a scene throws is logged and does not stop the reboot.
        /// Throws InvalidOperationException while a transition is running.
        /// </summary>
        UniTask PreReboot();

        /// <summary>
        /// The part of a reboot that needs the scenes: waits for a running transition, ends the scenes like PreReboot, and replaces them.
        /// beforeLeave is called after the scene on screen has been saved, while it is still there. When it throws, that scene goes on.
        /// The default is for a class of the product that implements this interface itself.
        /// </summary>
        internal async UniTask Reboot(Func<UniTask> beforeLeave, Func<UniTask> replaceScenes, CancellationToken cancelToken)
        {
            await UniTask.WaitWhile(() => IsTransition, cancellationToken: cancelToken);
            await beforeLeave();
            await PreReboot();
            await replaceScenes();
        }
    }
}
