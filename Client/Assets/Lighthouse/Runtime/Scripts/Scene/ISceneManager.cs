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

        UniTask TransitionScene(
            TransitionDataBase nextTransitionData,
            TransitionType transitionType = TransitionType.Auto,
            MainSceneId backMainSceneId = null);

        UniTask BackScene(TransitionType transitionType = TransitionType.Auto);

        UniTask PreReboot();
    }
}