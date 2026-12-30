using Lighthouse.Scene.SceneCamera;
using VContainer;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Default implementation of ISceneTransitionContextFactory.
    /// Assembles a SceneTransitionContext from the provided transition data and manager references.
    /// </summary>
    public class DefaultSceneTransitionContextFactory : ISceneTransitionContextFactory
    {
        [Inject]
        public DefaultSceneTransitionContextFactory()
        {
        }

        public ISceneTransitionContext Create(
            TransitionDataBase transitionData,
            TransitionDirectionType transitionDirectionType,
            TransitionType transitionType,
            SceneTransitionDiff sceneTransitionDiff,
            SceneHistoryEntryId currentHistoryEntryId,
            SceneHistoryEntryId nextHistoryEntryId,
            IMainSceneManager mainSceneManager,
            IModuleSceneManager moduleSceneManager,
            ISceneCameraManager sceneCameraManager)
        {
            return new SceneTransitionContext(
                transitionData,
                transitionDirectionType,
                transitionType,
                sceneTransitionDiff,
                currentHistoryEntryId,
                nextHistoryEntryId,
                mainSceneManager,
                moduleSceneManager,
                sceneCameraManager);
        }
    }
}
