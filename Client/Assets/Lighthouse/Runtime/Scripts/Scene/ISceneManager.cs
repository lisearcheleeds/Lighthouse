using System;
using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Top-level facade for scene navigation. Exposes TransitionScene, BackScene, and PreReboot.
    /// IsTransition indicates whether a transition is currently in progress.
    /// CurrentMainSceneId is the main scene of the last completed transition (null before the first one and after PreReboot).
    /// Products reboot through IApplicationLauncher.Reboot, which calls BeginReboot and PreReboot.
    /// </summary>
    public interface ISceneManager
    {
        bool IsTransition { get; }

        MainSceneId CurrentMainSceneId { get; }

        /// <summary>
        /// Transitions to the next main scene and adds it to the history.
        /// Throws LHSceneTransitionRefusedException, and changes nothing, during another transition or a reboot, for the current main scene,
        /// and when backMainSceneId is not in the history.
        /// Throws OperationCanceledException when the transition is cancelled: when the owning scope is disposed,
        /// when the application (or Play mode in the Editor) ends, or when a step is cancelled.
        /// A cancellation is not logged as an error. IsTransition returns to false, and CurrentMainSceneId and the history
        /// stay as they were after the last completed transition.
        /// When already cancelled before it starts, throws without changing the history.
        /// </summary>
        UniTask TransitionScene(
            TransitionDataBase nextTransitionData,
            TransitionType transitionType = TransitionType.Auto,
            MainSceneId backMainSceneId = null);

        /// <summary>
        /// Returns to the nearest scene in the history that can be returned to. Does nothing when there is none.
        /// Throws LHSceneTransitionRefusedException, and changes nothing, during another transition or a reboot.
        /// Throws OperationCanceledException when cancelled, like TransitionScene.
        /// On cancellation, IsTransition returns to false and CurrentMainSceneId stays the scene on screen,
        /// but the left entries and the Back target have already left the history. ISceneHistory observers are told about them
        /// with the next completed transition or by PreReboot, not on cancellation itself.
        /// When already cancelled before it starts, throws without changing the history.
        /// </summary>
        UniTask BackScene(TransitionType transitionType = TransitionType.Auto);

        /// <summary>
        /// Refuses new transitions and blocks the input until the returned handle is disposed. A transition that is running goes on.
        /// </summary>
        IDisposable BeginReboot()
        {
            return null;
        }

        /// <summary>
        /// Ends the scenes, so that a reboot can replace them: saves the scene on screen, calls OnLeave and OnUnload of the loaded scenes,
        /// and clears the history. What a scene throws is logged and does not stop the reboot.
        /// Throws InvalidOperationException while a transition is running.
        /// </summary>
        UniTask PreReboot();

        /// <summary>
        /// Like PreReboot, and calls beforeLeave after the scene on screen has been saved, while it is still there.
        /// When beforeLeave throws, nothing has been left yet, and the scene on screen goes on.
        /// Without an implementation, beforeLeave is called before PreReboot, and so before the scene is saved.
        /// </summary>
        UniTask PreReboot(Func<UniTask> beforeLeave)
        {
            return beforeLeave().ContinueWith(PreReboot);
        }
    }
}
