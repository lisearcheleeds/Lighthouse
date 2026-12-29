using System;
using System.Collections;
using System.Collections.Generic;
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
                    return UniTask.Never(cancelToken);
                }),
                new ActionStep(async _ =>
                {
                    await UniTask.Yield();
                    throw new InvalidOperationException("From the test");
                })));

            Assert.AreEqual("From the test", (await CatchException(StartTransition(phasedController)))?.Message);

            Assert.IsTrue(token.IsCancellationRequested);
            Assert.AreEqual(0, inputBlocker.CurrentBlockCount);
        });

        [UnityTest]
        public IEnumerator CompletedTransition_DoesNotCancelWhatItsStepsHaveStarted() => UniTask.ToCoroutine(async () =>
        {
            var token = CancellationToken.None;

            await StartTransition(CreateController(new TestPhase(new ActionStep(cancelToken =>
            {
                token = cancelToken;
                return UniTask.CompletedTask;
            }))));

            Assert.IsFalse(token.IsCancellationRequested);
            Assert.DoesNotThrow(() => token.Register(() => { }));
        });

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

            public UniTask Run(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                return action(cancelToken);
            }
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
