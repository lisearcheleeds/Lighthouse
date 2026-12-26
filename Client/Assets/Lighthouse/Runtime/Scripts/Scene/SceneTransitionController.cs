using System;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene.SceneCamera;
using Lighthouse.Scene.SceneTransitionPhase;
using UnityEngine;
using VContainer;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Implements ISceneTransitionController, iterating the phase sequence and running each phase's steps via WhenAll.
    /// Blocks input via IInputBlocker for the duration of the transition and enforces CanTransitionIntercept before starting.
    /// </summary>
    public sealed class SceneTransitionController : ISceneTransitionController
    {
        readonly IMainSceneManager mainSceneManager;
        readonly IModuleSceneManager moduleSceneManager;
        readonly ISceneCameraManager sceneCameraManager;
        readonly ISceneTransitionSequenceProvider sceneTransitionSequenceProvider;
        readonly ISceneTransitionContextFactory contextFactory;
        readonly IInputBlocker inputBlocker;

        public ISceneTransitionPhase CurrentTransitionPhase { get; private set; }

        [Inject]
        public SceneTransitionController(
            IMainSceneManager mainSceneManager,
            IModuleSceneManager moduleSceneManager,
            ISceneCameraManager sceneCameraManager,
            ISceneTransitionSequenceProvider sceneTransitionSequenceProvider,
            ISceneTransitionContextFactory contextFactory,
            IInputBlocker inputBlocker)
        {
            this.mainSceneManager = mainSceneManager;
            this.moduleSceneManager = moduleSceneManager;
            this.sceneCameraManager = sceneCameraManager;
            this.sceneTransitionSequenceProvider = sceneTransitionSequenceProvider;
            this.contextFactory = contextFactory;
            this.inputBlocker = inputBlocker;
        }

        async UniTask ISceneTransitionController.StartTransitionSequence(
            TransitionDataBase transitionData,
            SceneTransitionDiff sceneTransitionDiff,
            SceneHistoryEntryId currentHistoryEntryId,
            SceneHistoryEntryId nextHistoryEntryId,
            TransitionDirectionType transitionDirectionType,
            TransitionType transitionType,
            CancellationToken cancelToken)
        {
            if (!(CurrentTransitionPhase?.CanTransitionIntercept ?? true))
            {
                throw new InvalidOperationException($"[SceneTransitionWorker] Scene transition is not possible in the current phase. {CurrentTransitionPhase}");
            }

            // Before any side effect (context, input block, loading priority), so a cancelled request leaves nothing behind.
            cancelToken.ThrowIfCancellationRequested();

            CurrentTransitionPhase = null;

            if (transitionType == TransitionType.Auto)
            {
                if (sceneTransitionDiff.CurrentSceneGroup?.MainSceneIds.Contains(transitionData.MainSceneId) ?? false)
                {
                    transitionType = TransitionType.Cross;
                }
                else
                {
                    transitionType = TransitionType.Exclusive;
                }
            }

            var transitionSequence = transitionType switch
            {
                TransitionType.Cross => sceneTransitionSequenceProvider.CrossSequence,
                _ => sceneTransitionSequenceProvider.ExclusiveSequence,
            };

            var context = contextFactory.Create(transitionData, transitionDirectionType, transitionType, sceneTransitionDiff, currentHistoryEntryId, nextHistoryEntryId, mainSceneManager, moduleSceneManager, sceneCameraManager);

            // Also cancelled when the transition fails: what still runs next to the part that has failed must not go on
            // with a scene that a reboot closes in the meantime.
            var stepCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancelToken);
            var isCompleted = false;

            inputBlocker.Block<SceneTransitionController>();
            var prevPriority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = UnityEngine.ThreadPriority.High;

            try
            {
                foreach (var transitionPhase in transitionSequence)
                {
                    // Steps may complete without observing the token (e.g. scene loading at the end of Play mode).
                    // Checked between phases so that a cancelled transition does not move on to the next phase.
                    cancelToken.ThrowIfCancellationRequested();

                    CurrentTransitionPhase = transitionPhase;

                    var tasks = transitionPhase.Steps.Select(step => step.Run(context, stepCancellationTokenSource.Token));

                    await UniTask.WhenAll(tasks);
                    await UniTask.SwitchToMainThread();
                }

                // The last phase may also complete without observing the token. A cancelled transition is never reported as completed.
                cancelToken.ThrowIfCancellationRequested();
                isCompleted = true;
            }
            catch (LHSceneInterceptException) when (CurrentTransitionPhase?.CanTransitionIntercept == true)
            {
                throw;
            }
            catch (LHSceneInterceptException e)
            {
                throw new InvalidOperationException(
                    $"[SceneTransitionController] LHSceneInterceptException was thrown in phase '{CurrentTransitionPhase?.GetType().Name}' " +
                    $"where CanTransitionIntercept is false. " +
                    $"LHSceneInterceptException must only be thrown during interceptable phases (e.g. LoadNextSceneStatePhase).", e);
            }
            finally
            {
                // Without the phase, the next transition can start, whatever happens to the rest.
                CurrentTransitionPhase = null;

                // A step may have ended on another thread.
                await UniTask.SwitchToMainThread();
                Application.backgroundLoadingPriority = prevPriority;
                inputBlocker.UnBlock<SceneTransitionController>();

                // After a completed transition the token stays linked. Something that a scene has started may go on with it,
                // and has to be cancelled at the end of the application.
                if (!isCompleted)
                {
                    Cancel(stepCancellationTokenSource);
                }
            }
        }

        static void Cancel(CancellationTokenSource stepCancellationTokenSource)
        {
            try
            {
                stepCancellationTokenSource.Cancel();
            }
            catch (Exception e)
            {
                // From something that the product has registered to the token. The caller needs the exception that has ended the transition.
                LHLogger.LogError($"[SceneTransitionController] Exception in the cancellation of a scene transition.\n{e}");
            }

            stepCancellationTokenSource.Dispose();
        }

        ISceneTransitionContext ISceneTransitionController.CreateRebootContext(SceneTransitionDiff sceneTransitionDiff, SceneHistoryEntryId currentHistoryEntryId)
        {
            return contextFactory.Create(
                new RebootTransitionData(),
                TransitionDirectionType.Back,
                TransitionType.Exclusive,
                sceneTransitionDiff,
                currentHistoryEntryId,
                null,
                mainSceneManager,
                moduleSceneManager,
                sceneCameraManager);
        }

        // With another owner than the transition, which may still be running.
        void ISceneTransitionController.BlockInput()
        {
            inputBlocker.Block<ApplicationLauncher>();
        }

        void ISceneTransitionController.UnblockInput()
        {
            inputBlocker.UnBlock<ApplicationLauncher>();
        }
    }
}
