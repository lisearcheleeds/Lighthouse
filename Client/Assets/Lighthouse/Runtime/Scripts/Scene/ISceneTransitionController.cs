using System.Threading;
using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Executes the ordered phase sequence for a scene transition.
    /// Responsible for input blocking and CanTransitionIntercept validation during execution.
    /// </summary>
    public interface ISceneTransitionController
    {
        UniTask StartTransitionSequence(
            TransitionDataBase transitionData,
            SceneTransitionDiff sceneTransitionDiff,
            SceneHistoryEntryId currentHistoryEntryId,
            SceneHistoryEntryId nextHistoryEntryId,
            TransitionDirectionType transitionDirectionType,
            TransitionType transitionType,
            CancellationToken cancelToken);

        /// <summary>
        /// Creates the context for the OnLeave calls of a reboot. When it is null, SceneManager uses a SceneTransitionContext.
        /// </summary>
        ISceneTransitionContext CreateRebootContext(SceneTransitionDiff sceneTransitionDiff, SceneHistoryEntryId currentHistoryEntryId)
        {
            return null;
        }

        /// <summary>
        /// Blocks the input until UnblockInput is called. For a reboot, where the input stays blocked between the transitions.
        /// </summary>
        void BlockInput()
        {
        }

        void UnblockInput()
        {
        }
    }
}
