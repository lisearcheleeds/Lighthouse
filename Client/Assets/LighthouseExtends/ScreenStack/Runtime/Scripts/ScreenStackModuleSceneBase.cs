using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using VContainer;

namespace LighthouseExtends.ScreenStack
{
    /// <summary>
    /// The module scene that shows the screen stacks. Every scene history entry has a stack of its own:
    /// a forward transition saves the stack of the scene being left, a back transition closes it and restores the one of the scene being entered.
    /// </summary>
    public abstract class ScreenStackModuleSceneBase : CanvasModuleSceneBase
    {
        IScreenStackManager screenStackManager;
        bool isManagerSetup;

        // Prepares the stack for the scene being entered. Runs once per transition: when that scene opens something in its OnEnter,
        // or else when this scene is entered (Exclusive) or animated (Cross).
        AsyncLazy stackPreparation;
        ISceneTransitionContext preparedContext;

        [Inject]
        public void Construct(IScreenStackManager screenStackManager)
        {
            this.screenStackManager = screenStackManager;
        }

        // Called after the load phase, before the next main scene is entered, and once more after OnEnter.
        public override void ResetInAnimation(ISceneTransitionContext context)
        {
            base.ResetInAnimation(context);

            var preparation = GetStackPreparation(context);
            screenStackManager.RunBeforeNextCommand(() => _ = preparation.Task);
        }

        protected override UniTask OnSetup()
        {
            SetupManager();
            return UniTask.CompletedTask;
        }

        protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            await base.OnEnter(context, cancelToken);

            if (context.TransitionType == TransitionType.Exclusive)
            {
                await GetStackPreparation(context);
            }
        }

        protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            if (context.SceneTransitionDiff.NextMainSceneId == null)
            {
                await screenStackManager.Shutdown();
            }
            else if (context.TransitionType == TransitionType.Exclusive)
            {
                await CloseStackOfCurrentScene(context);
            }
            else if (context.SceneTransitionDiff.DeactivateSceneModuleIds.Contains(ModuleSceneId))
            {
                // The next scene has opened something here in its OnEnter, although it does not keep this scene.
                await screenStackManager.ClearCurrentAll();
            }

            await base.OnLeave(context, cancelToken);
        }

        protected override async UniTask InAnimation(ISceneTransitionContext context)
        {
            if (context.TransitionType == TransitionType.Cross)
            {
                await GetStackPreparation(context);
            }
        }

        protected override async UniTask OutAnimation(ISceneTransitionContext context)
        {
            if (context.TransitionType == TransitionType.Cross)
            {
                await GetStackPreparation(context);
            }
        }

        AsyncLazy GetStackPreparation(ISceneTransitionContext context)
        {
            if (!ReferenceEquals(preparedContext, context))
            {
                preparedContext = context;
                stackPreparation = UniTask.Lazy(() => PrepareStack(context));
            }

            return stackPreparation;
        }

        async UniTask PrepareStack(ISceneTransitionContext context)
        {
            // All commands have to be in the queue before the first wait, because the command of the next scene comes right behind them.
            var sceneTransitionDiff = context.SceneTransitionDiff;
            var closing = UniTask.CompletedTask;
            var entering = UniTask.CompletedTask;
            if (sceneTransitionDiff.ActivateSceneModuleIds.Contains(ModuleSceneId))
            {
                // This scene is new, so there is nothing to close. It is still switched off when the main scene opens something in its OnEnter.
                SetupManager();
                entering = base.OnEnter(context, CancellationToken.None);
            }
            else if (context.TransitionType == TransitionType.Cross)
            {
                closing = CloseStackOfCurrentScene(context);
            }

            var isShownNext = !sceneTransitionDiff.DeactivateSceneModuleIds.Contains(ModuleSceneId);
            var restoring = context.TransitionDirectionType == TransitionDirectionType.Back && isShownNext
                ? screenStackManager.Resume(context.NextHistoryEntryId, context.TransitionType == TransitionType.Cross)
                : UniTask.CompletedTask;

            await UniTask.WhenAll(closing, entering, restoring);
        }

        UniTask CloseStackOfCurrentScene(ISceneTransitionContext context)
        {
            // The history entry being left is gone after a back transition, so there is nothing to save.
            return context.TransitionDirectionType == TransitionDirectionType.Forward
                ? screenStackManager.Suspend(context.CurrentHistoryEntryId)
                : screenStackManager.ClearCurrentAll();
        }

        // Only once, because Setup also takes the input block of the background away.
        void SetupManager()
        {
            if (!isManagerSetup)
            {
                isManagerSetup = true;
                screenStackManager.Setup();
            }
        }
    }
}
