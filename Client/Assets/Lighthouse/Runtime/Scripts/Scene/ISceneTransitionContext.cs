using Lighthouse.Scene.SceneCamera;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Shared context passed through all phases and steps of a scene transition.
    /// Exposes TransitionData, SceneTransitionDiff, and the manager interfaces needed by each step.
    /// CurrentHistoryEntryId is the history entry being left (null on the first transition).
    /// NextHistoryEntryId is the history entry being entered: a new id on Forward, the target's existing id on Back.
    /// It is null for the OnLeave before a reboot.
    /// </summary>
    public interface ISceneTransitionContext
    {
        TransitionDataBase TransitionData { get; }
        TransitionDirectionType TransitionDirectionType { get; }
        TransitionType TransitionType { get; }
        SceneTransitionDiff SceneTransitionDiff { get; }
        SceneHistoryEntryId CurrentHistoryEntryId { get; }
        SceneHistoryEntryId NextHistoryEntryId { get; }

        IMainSceneManager MainSceneManager { get; }
        IModuleSceneManager ModuleSceneManager { get; }
        ISceneCameraManager SceneCameraManager { get; }
    }
}
