using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneCamera;
using Lighthouse.Scene.SceneTransitionPhase;
using Lighthouse.Scene.SceneTransitionStep;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lighthouse.Tests.EditMode
{
    public class SceneTransitionControllerTest
    {
        static readonly MainSceneId IdA = new MainSceneId(1, "A");
        static readonly MainSceneId IdB = new MainSceneId(2, "B");

        static readonly SceneGroup GroupContainingBoth = new SceneGroup(
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { IdA, Array.Empty<ModuleSceneId>() },
                { IdB, Array.Empty<ModuleSceneId>() },
            });

        static readonly SceneGroup GroupA = new SceneGroup(
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { IdA, Array.Empty<ModuleSceneId>() },
            });

        static readonly SceneGroup GroupB = new SceneGroup(
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { IdB, Array.Empty<ModuleSceneId>() },
            });

        CapturingContextFactory contextFactory;
        SpyInputBlocker inputBlocker;
        ISceneTransitionController controller;

        [SetUp]
        public void SetUp()
        {
            contextFactory = new CapturingContextFactory();
            inputBlocker = new SpyInputBlocker();
            controller = new SceneTransitionController(
                new StubMainSceneManager(),
                new StubModuleSceneManager(),
                new StubSceneCameraManager(),
                new EmptySequenceProvider(),
                contextFactory,
                inputBlocker);
        }

        [UnityTest]
        public IEnumerator Auto_NextSceneInCurrentGroup_ResolvesToCross() => UniTask.ToCoroutine(async () =>
        {
            var diff = new SceneTransitionDiff(GroupContainingBoth, IdA, GroupContainingBoth, IdB);

            await controller.StartTransitionSequence(
                new TestTransitionData(IdB), diff, null, new SceneHistoryEntryId(1),
                TransitionDirectionType.Forward, TransitionType.Auto, CancellationToken.None);

            Assert.AreEqual(TransitionType.Cross, contextFactory.CapturedType);
        });

        [UnityTest]
        public IEnumerator Auto_NextSceneNotInCurrentGroup_ResolvesToExclusive() => UniTask.ToCoroutine(async () =>
        {
            var diff = new SceneTransitionDiff(GroupA, IdA, GroupB, IdB);

            await controller.StartTransitionSequence(
                new TestTransitionData(IdB), diff, null, new SceneHistoryEntryId(1),
                TransitionDirectionType.Forward, TransitionType.Auto, CancellationToken.None);

            Assert.AreEqual(TransitionType.Exclusive, contextFactory.CapturedType);
        });

        [UnityTest]
        public IEnumerator Auto_NullCurrentGroup_ResolvesToExclusive() => UniTask.ToCoroutine(async () =>
        {
            var diff = new SceneTransitionDiff(null, null, GroupB, IdB);

            await controller.StartTransitionSequence(
                new TestTransitionData(IdB), diff, null, new SceneHistoryEntryId(1),
                TransitionDirectionType.Forward, TransitionType.Auto, CancellationToken.None);

            Assert.AreEqual(TransitionType.Exclusive, contextFactory.CapturedType);
        });

        [UnityTest]
        public IEnumerator ExplicitCross_UsesCrossEvenWhenGroupsDiffer() => UniTask.ToCoroutine(async () =>
        {
            var diff = new SceneTransitionDiff(GroupA, IdA, GroupB, IdB);

            await controller.StartTransitionSequence(
                new TestTransitionData(IdB), diff, null, new SceneHistoryEntryId(1),
                TransitionDirectionType.Forward, TransitionType.Cross, CancellationToken.None);

            Assert.AreEqual(TransitionType.Cross, contextFactory.CapturedType);
        });

        [UnityTest]
        public IEnumerator ExplicitExclusive_UsesExclusiveEvenWhenSameGroup() => UniTask.ToCoroutine(async () =>
        {
            var diff = new SceneTransitionDiff(GroupContainingBoth, IdA, GroupContainingBoth, IdB);

            await controller.StartTransitionSequence(
                new TestTransitionData(IdB), diff, null, new SceneHistoryEntryId(1),
                TransitionDirectionType.Forward, TransitionType.Exclusive, CancellationToken.None);

            Assert.AreEqual(TransitionType.Exclusive, contextFactory.CapturedType);
        });

        [UnityTest]
        public IEnumerator InputIsBlockedDuringTransition_UnblockedAfterCompletionAndCancellation() => UniTask.ToCoroutine(async () =>
        {
            var diff = new SceneTransitionDiff(null, null, GroupB, IdB);
            using var cancellationTokenSource = new CancellationTokenSource();
            var firstStep = new RecordingStep();
            var secondStep = new RecordingStep();
            ISceneTransitionController phasedController = new SceneTransitionController(
                new StubMainSceneManager(),
                new StubModuleSceneManager(),
                new StubSceneCameraManager(),
                new PhasedSequenceProvider(new TestPhase(firstStep), new TestPhase(secondStep)),
                contextFactory,
                inputBlocker);

            await phasedController.StartTransitionSequence(
                new TestTransitionData(IdB), diff, null, new SceneHistoryEntryId(1),
                TransitionDirectionType.Forward, TransitionType.Exclusive, cancellationTokenSource.Token);

            Assert.AreEqual(1, firstStep.RunCount);
            Assert.AreEqual(1, secondStep.RunCount);
            Assert.IsTrue(inputBlocker.WasBlocked, "Block should have been called");
            Assert.IsTrue(inputBlocker.WasUnblocked, "UnBlock should have been called");
            Assert.AreEqual(0, inputBlocker.CurrentBlockCount, "Block and UnBlock calls should be balanced");

            // The first phase completes without observing the cancellation; the transition must not move on to the second phase.
            firstStep.OnRun = cancellationTokenSource.Cancel;

            var cancelled = false;
            try
            {
                await phasedController.StartTransitionSequence(
                    new TestTransitionData(IdB), diff, null, new SceneHistoryEntryId(2),
                    TransitionDirectionType.Forward, TransitionType.Exclusive, cancellationTokenSource.Token);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }

            Assert.IsTrue(cancelled, "The cancellation should be thrown to the caller");
            Assert.AreEqual(2, firstStep.RunCount);
            Assert.AreEqual(1, secondStep.RunCount, "No phase should run after the cancellation");
            Assert.AreEqual(0, inputBlocker.CurrentBlockCount, "UnBlock should be called on cancellation as well");
            Assert.IsNull(((SceneTransitionController)phasedController).CurrentTransitionPhase);
        });

        [UnityTest]
        public IEnumerator StepThatEndsOnAnotherThread_IsFollowedByTheMainThread() => UniTask.ToCoroutine(async () =>
        {
            var isNextPhaseOnMainThread = false;
            var phasedController = CreateController(
                new TestPhase(new ActionStep(_ => EndOnAnotherThread())),
                new TestPhase(new ActionStep(_ =>
                {
                    isNextPhaseOnMainThread = PlayerLoopHelper.IsMainThread;
                    return EndOnAnotherThread();
                })));

            await StartTransition(phasedController);

            Assert.IsTrue(isNextPhaseOnMainThread);
            Assert.IsTrue(inputBlocker.WasUnblockedOnMainThread);
            Assert.IsTrue(PlayerLoopHelper.IsMainThread);
        });

        [UnityTest]
        public IEnumerator StepThatFailsOnAnotherThread_LeavesNothingBehind() => UniTask.ToCoroutine(async () =>
        {
            var priority = Application.backgroundLoadingPriority;
            var isFailing = true;
            var phasedController = CreateController(new TestPhase(new ActionStep(async _ =>
            {
                await EndOnAnotherThread();
                if (isFailing)
                {
                    throw new InvalidOperationException("From the test");
                }
            })));

            Assert.AreEqual("From the test", (await CatchException(StartTransition(phasedController)))?.Message);

            Assert.IsTrue(inputBlocker.WasUnblockedOnMainThread);
            Assert.AreEqual(0, inputBlocker.CurrentBlockCount);
            Assert.AreEqual(priority, Application.backgroundLoadingPriority);
            Assert.IsNull(((SceneTransitionController)phasedController).CurrentTransitionPhase);

            isFailing = false;
            await StartTransition(phasedController);
        });

        [UnityTest]
        public IEnumerator ContextFactoryThatFails_LeavesNothingBehind() => UniTask.ToCoroutine(async () =>
        {
            var priority = Application.backgroundLoadingPriority;
            Assert.AreNotEqual(UnityEngine.ThreadPriority.High, priority, "The test cannot see a change.");
            contextFactory.CreateException = new InvalidOperationException("From the test");

            Assert.AreEqual("From the test", (await CatchException(StartTransition(controller)))?.Message);

            Assert.AreEqual(priority, Application.backgroundLoadingPriority);
            Assert.AreEqual(0, inputBlocker.CurrentBlockCount);

            contextFactory.CreateException = null;
            await StartTransition(controller);
        });

        [UnityTest]
        public IEnumerator InputBlockerThatFails_DoesNotStopTheNextTransition() => UniTask.ToCoroutine(async () =>
        {
            var phasedController = CreateController(new TestPhase(new ActionStep(_ => UniTask.CompletedTask)));
            inputBlocker.UnBlockException = new InvalidOperationException("From the test");

            Assert.AreEqual("From the test", (await CatchException(StartTransition(phasedController)))?.Message);

            inputBlocker.UnBlockException = null;
            await StartTransition(phasedController);
        });

        [UnityTest]
        public IEnumerator FailedStep_CancelsTheStepNextToIt() => UniTask.ToCoroutine(async () =>
        {
            var token = CancellationToken.None;
            var phasedController = CreateController(new TestPhase(
                new ActionStep(cancelToken =>
                {
                    token = cancelToken;

                    // Something of the product fails, too. The caller gets the first exception.
                    cancelToken.Register(() => throw new InvalidOperationException("From the cancellation"));
                    return UniTask.Never(cancelToken);
                }),
                new ActionStep(async _ =>
                {
                    await UniTask.Yield();
                    throw new InvalidOperationException("From the test");
                })));
            LogAssert.Expect(LogType.Error, new Regex("From the cancellation"));

            Assert.AreEqual("From the test", (await CatchException(StartTransition(phasedController)))?.Message);

            Assert.IsTrue(token.IsCancellationRequested);
            Assert.AreEqual(0, inputBlocker.CurrentBlockCount);
        });

        [UnityTest]
        public IEnumerator CompletedTransition_LeavesTheTokenOfItsSteps() => UniTask.ToCoroutine(async () =>
        {
            using var application = new CancellationTokenSource();
            var isNextStepFailing = false;
            var token = CancellationToken.None;
            var phasedController = CreateController(new TestPhase(new ActionStep(cancelToken =>
            {
                if (isNextStepFailing)
                {
                    throw new InvalidOperationException("From the test");
                }

                token = cancelToken;
                return UniTask.CompletedTask;
            })));

            await StartTransition(phasedController, application.Token);
            isNextStepFailing = true;
            Assert.IsNotNull(await CatchException(StartTransition(phasedController, application.Token)));

            // For something that a scene has started in the transition and that goes on after it.
            Assert.IsFalse(token.IsCancellationRequested);

            application.Cancel();

            Assert.IsTrue(token.IsCancellationRequested);
        });

        [Test]
        public void BlockInput_HasAnotherOwnerThanATransition()
        {
            controller.BlockInput();
            var owner = inputBlocker.LastOwner;

            Assert.AreEqual(1, inputBlocker.CurrentBlockCount);
            Assert.AreNotEqual(typeof(SceneTransitionController), owner);

            controller.UnblockInput();

            Assert.AreEqual(0, inputBlocker.CurrentBlockCount);
            Assert.AreEqual(owner, inputBlocker.LastOwner);
        }

        [Test]
        public void CreateRebootContext_UsesTheFactoryOfTheProduct()
        {
            var diff = new SceneTransitionDiff(GroupA, IdA, Array.Empty<MainSceneId>(), Array.Empty<ModuleSceneId>());
            var historyEntryId = new SceneHistoryEntryId(1);

            var context = controller.CreateRebootContext(diff, historyEntryId);

            Assert.AreSame(contextFactory.LastContext, context);
            Assert.AreSame(diff, context.SceneTransitionDiff);
            Assert.AreEqual(historyEntryId, context.CurrentHistoryEntryId);
            Assert.IsNull(context.NextHistoryEntryId);
            Assert.IsNull(context.TransitionData.MainSceneId);
            Assert.AreEqual(TransitionDirectionType.Back, context.TransitionDirectionType);
            Assert.AreEqual(TransitionType.Exclusive, context.TransitionType);
        }

        ISceneTransitionController CreateController(params ISceneTransitionPhase[] phases)
        {
            return new SceneTransitionController(
                new StubMainSceneManager(),
                new StubModuleSceneManager(),
                new StubSceneCameraManager(),
                new PhasedSequenceProvider(phases),
                contextFactory,
                inputBlocker);
        }

        static async UniTask EndOnAnotherThread()
        {
            // Not at once, or the caller goes on without a wait.
            await UniTask.Yield();
            await UniTask.SwitchToThreadPool();
        }

        static UniTask StartTransition(ISceneTransitionController controller, CancellationToken cancelToken = default)
        {
            return controller.StartTransitionSequence(
                new TestTransitionData(IdB), new SceneTransitionDiff(null, null, GroupB, IdB), null, new SceneHistoryEntryId(1),
                TransitionDirectionType.Forward, TransitionType.Exclusive, cancelToken);
        }

        static async UniTask<Exception> CatchException(UniTask task)
        {
            try
            {
                await task;
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
        }

        // ---- stubs ----

        class CapturingContextFactory : ISceneTransitionContextFactory
        {
            public TransitionType CapturedType { get; private set; }
            public ISceneTransitionContext LastContext { get; private set; }
            public Exception CreateException { get; set; }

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
                if (CreateException != null)
                {
                    throw CreateException;
                }

                CapturedType = transitionType;
                LastContext = new SceneTransitionContext(
                    transitionData, transitionDirectionType, transitionType,
                    sceneTransitionDiff, currentHistoryEntryId, nextHistoryEntryId, mainSceneManager, moduleSceneManager, sceneCameraManager);
                return LastContext;
            }
        }

        class SpyInputBlocker : IInputBlocker
        {
            public bool WasBlocked { get; private set; }
            public bool WasUnblocked { get; private set; }
            public bool WasUnblockedOnMainThread { get; private set; }
            public int CurrentBlockCount { get; private set; }
            public Type LastOwner { get; private set; }
            public Exception UnBlockException { get; set; }

            public IDisposable Block<T>(bool isSystemLayer = false)
            {
                WasBlocked = true;
                CurrentBlockCount++;
                LastOwner = typeof(T);
                return new NoopDisposable();
            }

            public void UnBlock<T>(bool isSystemLayer = false)
            {
                WasUnblocked = true;
                WasUnblockedOnMainThread = PlayerLoopHelper.IsMainThread;
                CurrentBlockCount--;
                LastOwner = typeof(T);
                if (UnBlockException != null)
                {
                    throw UnBlockException;
                }
            }

            class NoopDisposable : IDisposable
            {
                public void Dispose() { }
            }
        }

        class EmptySequenceProvider : ISceneTransitionSequenceProvider
        {
            static readonly ISceneTransitionPhase[] Empty = Array.Empty<ISceneTransitionPhase>();
            ISceneTransitionPhase[] ISceneTransitionSequenceProvider.CrossSequence => Empty;
            ISceneTransitionPhase[] ISceneTransitionSequenceProvider.ExclusiveSequence => Empty;
        }

        class PhasedSequenceProvider : ISceneTransitionSequenceProvider
        {
            readonly ISceneTransitionPhase[] phases;

            public PhasedSequenceProvider(params ISceneTransitionPhase[] phases)
            {
                this.phases = phases;
            }

            ISceneTransitionPhase[] ISceneTransitionSequenceProvider.CrossSequence => phases;
            ISceneTransitionPhase[] ISceneTransitionSequenceProvider.ExclusiveSequence => phases;
        }

        class TestPhase : ISceneTransitionPhase
        {
            public TestPhase(params ISceneTransitionStep[] steps)
            {
                Steps = steps;
            }

            public ISceneTransitionStep[] Steps { get; }
            public bool CanTransitionIntercept => false;
        }

        class ActionStep : ISceneTransitionStep
        {
            readonly Func<CancellationToken, UniTask> action;

            public ActionStep(Func<CancellationToken, UniTask> action)
            {
                this.action = action;
            }

            public UniTask Run(ISceneTransitionContext context, CancellationToken cancelToken) => action(cancelToken);
        }

        class RecordingStep : ISceneTransitionStep
        {
            public int RunCount { get; private set; }
            public Action OnRun { get; set; }

            public UniTask Run(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                RunCount++;
                OnRun?.Invoke();
                return UniTask.CompletedTask;
            }
        }

        class StubSceneCameraManager : ISceneCameraManager
        {
            public ISceneCamera BaseCamera => null;
            public ISceneCamera UICamera => null;
            public ISceneCamera[] OverlayCameraList => Array.Empty<ISceneCamera>();
            public void UpdateCameraStack(IMainSceneManager m, SceneTransitionDiff d) { }
        }

        class StubMainSceneManager : IMainSceneManager
        {
            public void SetEnqueueParentLifetimeScope(Func<IDisposable> e) { }
            public UniTask Load(ISceneTransitionContext c) => UniTask.CompletedTask;
            public UniTask Unload(ISceneTransitionContext c) => UniTask.CompletedTask;
            public UniTask Enter(ISceneTransitionContext c, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask Leave(ISceneTransitionContext c, CancellationToken ct) => UniTask.CompletedTask;
            public void ResetInAnimation(ISceneTransitionContext c) { }
            public UniTask PlayInAnimation(ISceneTransitionContext c) => UniTask.CompletedTask;
            public UniTask PlayOutAnimation(ISceneTransitionContext c) => UniTask.CompletedTask;
            public UniTask SaveSceneState(ISceneTransitionContext c, CancellationToken ct) => UniTask.CompletedTask;
            public ISceneCamera[] GetSceneCameraList(SceneTransitionDiff d) => Array.Empty<ISceneCamera>();
            public void InitializeCanvas(ISceneTransitionContext c) { }
            public void OnSceneTransitionFinished(ISceneTransitionContext c) { }
            public UniTask PreReboot() => UniTask.CompletedTask;
        }

        class StubModuleSceneManager : IModuleSceneManager
        {
            public void SetEnqueueParentLifetimeScope(Func<IDisposable> e) { }
            public UniTask Load(ISceneTransitionContext c) => UniTask.CompletedTask;
            public UniTask Unload(ISceneTransitionContext c) => UniTask.CompletedTask;
            public UniTask Enter(ISceneTransitionContext c, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask Leave(ISceneTransitionContext c, CancellationToken ct) => UniTask.CompletedTask;
            public void ResetAnimation(ISceneTransitionContext c) { }
            public UniTask PlayInAnimation(ISceneTransitionContext c) => UniTask.CompletedTask;
            public UniTask PlayOutAnimation(ISceneTransitionContext c) => UniTask.CompletedTask;
            public ISceneCamera[] GetSceneCameraList(ModuleSceneId[] ids) => Array.Empty<ISceneCamera>();
            public void InitializeCanvas(ISceneTransitionContext c) { }
            public void OnSceneTransitionFinished(ISceneTransitionContext c) { }
            public UniTask PreReboot() => UniTask.CompletedTask;
        }

        class TestTransitionData : TransitionDataBase
        {
            public override MainSceneId MainSceneId { get; }
            public TestTransitionData(MainSceneId id) { MainSceneId = id; }
        }
    }
}
