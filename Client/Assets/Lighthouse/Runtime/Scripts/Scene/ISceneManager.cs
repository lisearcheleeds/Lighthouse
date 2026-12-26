using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Top-level facade for scene navigation. Exposes TransitionScene, BackScene, and PreReboot.
    /// IsTransition indicates whether a transition is currently in progress.
    /// CurrentMainSceneId is the main scene of the last completed transition (null before the first one and after PreReboot).
    /// PreReboot clears scene state before a reboot and throws while a transition is running.
    /// Products normally reboot through IApplicationLauncher.Reboot instead of calling PreReboot directly.
    /// </summary>
    public interface ISceneManager
    {
        bool IsTransition { get; }

        MainSceneId CurrentMainSceneId { get; }

        /// <summary>
        /// Transitions to the next main scene and adds it to the history.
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
        /// Throws OperationCanceledException when cancelled, like TransitionScene.
        /// On cancellation, IsTransition returns to false and CurrentMainSceneId stays the scene on screen,
        /// but the left entries and the Back target have already left the history. ISceneHistory observers are told about them
        /// with the next completed transition or by PreReboot, not on cancellation itself.
        /// When already cancelled before it starts, throws without changing the history.
        /// </summary>
        UniTask BackScene(TransitionType transitionType = TransitionType.Auto);

        UniTask PreReboot();
    }
}