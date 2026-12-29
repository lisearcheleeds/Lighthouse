using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lighthouse.Tests.EditMode
{
    public class SceneManagerTest
    {
        static readonly MainSceneId IdA = new MainSceneId(1, "A");
        static readonly MainSceneId IdB = new MainSceneId(2, "B");
        static readonly MainSceneId IdC = new MainSceneId(3, "C");
        static readonly MainSceneId IdD = new MainSceneId(4, "D");

        static readonly SceneGroup GroupA = new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
        {
            { IdA, Array.Empty<ModuleSceneId>() }
        });
        static readonly SceneGroup GroupB = new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
        {
            { IdB, Array.Empty<ModuleSceneId>() }
        });
        static readonly SceneGroup GroupC = new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
        {
            { IdC, Array.Empty<ModuleSceneId>() }
        });
        static readonly SceneGroup GroupD = new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
        {
            { IdD, Array.Empty<ModuleSceneId>() }
        });

        static ISceneManager CreateManager(ISceneTransitionController controller, IMainSceneManager mainSceneManager = null, IModuleSceneManager moduleSceneManager = null)
        {
            var provider = new StubSceneGroupProvider(new Dictionary<MainSceneId, SceneGroup>
            {
                { IdA, GroupA },
                { IdB, GroupB },
                { IdC, GroupC },
                { IdD, GroupD }
            });
            return (ISceneManager)new SceneManager(controller, mainSceneManager ?? new StubMainSceneManager(), moduleSceneManager ?? new StubModuleSceneManager(), provider);
        }

        [UnityTest]
        public IEnumerator BackScene_EmptyStack_DoesNothing() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(0, controller.CallCount);
        });

        [UnityTest]
        public IEnumerator BackScene_SingleEntry_DoesNothing() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            controller.Reset();

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(0, controller.CallCount);
        });

        [UnityTest]
        public IEnumerator BackScene_TwoEntries_TransitionsWithBackDirection() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            controller.Reset();

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(1, controller.CallCount);
            Assert.AreEqual(TransitionDirectionType.Back, controller.LastDirection);
        });

        [UnityTest]
        public IEnumerator BackScene_SkipsNonBackableEntry_FindsValidTarget() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB, canBackTransition: false));
            await manager.TransitionScene(new TestTransitionData(IdC));
            controller.Reset();

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(1, controller.CallCount);
            Assert.AreEqual(TransitionDirectionType.Back, controller.LastDirection);
            Assert.AreEqual(IdA, controller.LastNextTransitionData.MainSceneId);
        });

        [UnityTest]
        public IEnumerator TransitionScene_BackMainSceneId_BackReturnsToThatScene() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdC));
            await manager.TransitionScene(new TestTransitionData(IdD), TransitionType.Auto, IdA);
            controller.Reset();

            // History is A, D: Back from D returns to A, and then there is nothing left to go back to.
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(1, controller.CallCount);
            Assert.AreEqual(IdA, controller.LastNextTransitionData.MainSceneId);

            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(1, controller.CallCount);
        });

        [UnityTest]
        public IEnumerator TransitionScene_BackMainSceneIdIsCurrentScene_KeepsHistory() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdC), TransitionType.Auto, IdB);
            controller.Reset();

            // History is A, B, C: same as a plain forward transition.
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdB, controller.LastNextTransitionData.MainSceneId);
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdA, controller.LastNextTransitionData.MainSceneId);
        });

        [UnityTest]
        public IEnumerator TransitionScene_BackMainSceneIdIsNextScene_ReplacesOlderEntry() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdC));
            await manager.TransitionScene(new TestTransitionData(IdB), TransitionType.Auto, IdB);
            controller.Reset();

            // The older B entry and everything above it are replaced by the new B: history is A, B.
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(1, controller.CallCount);
            Assert.AreEqual(IdA, controller.LastNextTransitionData.MainSceneId);

            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(1, controller.CallCount);
        });

        [UnityTest]
        public IEnumerator TransitionScene_BackMainSceneIdNotInHistory_ThrowsWithoutTransition() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            controller.Reset();

            var thrown = false;
            try
            {
                await manager.TransitionScene(new TestTransitionData(IdC), TransitionType.Auto, IdD);
            }
            catch (LHSceneTransitionRefusedException)
            {
                thrown = true;
            }

            Assert.IsTrue(thrown);
            Assert.AreEqual(0, controller.CallCount);
            Assert.AreEqual(IdB, manager.CurrentMainSceneId);

            // History is still A, B.
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdA, controller.LastNextTransitionData.MainSceneId);
        });

        [UnityTest]
        public IEnumerator TransitionScene_BackMainSceneIdIsNextSceneNotInHistory_ThrowsWithoutTransition() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            controller.Reset();

            var thrown = false;
            try
            {
                await manager.TransitionScene(new TestTransitionData(IdC), TransitionType.Auto, IdC);
            }
            catch (LHSceneTransitionRefusedException)
            {
                thrown = true;
            }

            Assert.IsTrue(thrown);
            Assert.AreEqual(0, controller.CallCount);
        });

        [UnityTest]
        public IEnumerator PreReboot_ClearsStack_SubsequentBackDoesNothing() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var mainSceneManager = new StubMainSceneManager();
            var moduleSceneManager = new StubModuleSceneManager();
            var manager = CreateManager(controller, mainSceneManager, moduleSceneManager);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.PreReboot();
            controller.Reset();

            Assert.AreEqual(1, mainSceneManager.PreRebootCount);
            Assert.AreEqual(1, moduleSceneManager.PreRebootCount);

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(0, controller.CallCount);
        });

        [Test]
        public void CurrentMainSceneId_BeforeFirstTransition_IsNull()
        {
            var manager = CreateManager(new StubSceneTransitionController());

            Assert.IsNull(manager.CurrentMainSceneId);
        }

        [UnityTest]
        public IEnumerator CurrentMainSceneId_FollowsForwardAndBackTransitions() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(new StubSceneTransitionController());

            await manager.TransitionScene(new TestTransitionData(IdA));
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);

            await manager.TransitionScene(new TestTransitionData(IdB));
            Assert.AreEqual(IdB, manager.CurrentMainSceneId);

            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator CurrentMainSceneId_DuringTransition_IsPreviousScene_DisposeCancelsIt() => UniTask.ToCoroutine(async () =>
        {
            var controller = new HoldingStubController();
            var manager = CreateManager(controller);

            var transition = manager.TransitionScene(new TestTransitionData(IdA));
            Assert.IsNull(manager.CurrentMainSceneId);

            controller.Complete();
            await transition;
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);

            // The scope ends while the next transition waits: the waiting transition receives the cancellation.
            var cancelledTransition = manager.TransitionScene(new TestTransitionData(IdB));
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);

            ((IDisposable)manager).Dispose();

            var cancelled = false;
            try
            {
                await cancelledTransition;
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }

            Assert.IsTrue(cancelled);
            Assert.IsFalse(manager.IsTransition);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);

            // A second Dispose does nothing.
            Assert.DoesNotThrow(() => ((IDisposable)manager).Dispose());

            // A request after the scope ended does not start.
            var rejected = false;
            try
            {
                await manager.TransitionScene(new TestTransitionData(IdC));
            }
            catch (OperationCanceledException)
            {
                rejected = true;
            }

            Assert.IsTrue(rejected);
            Assert.AreEqual(2, controller.CallCount);
        });

        [UnityTest]
        public IEnumerator CurrentMainSceneId_AfterInterceptRedirect_IsRedirectTarget() => UniTask.ToCoroutine(async () =>
        {
            var controller = new ThrowOnceStubController(new LHSceneInterceptException(new TestTransitionData(IdC)));
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));

            Assert.AreEqual(IdC, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator BackScene_InterceptedAndRedirected_DiffStartsFromSceneOnScreen() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdC));

            // Back from C to B is intercepted and redirected to A.
            // BackScene has already popped C and B, so the stack top is A, but C is still on screen.
            // C -> A is a valid transition: the same-scene check must compare with C, not with the stack top.
            controller.ThrowOnNextCall(new LHSceneInterceptException(new TestTransitionData(IdA)));
            await manager.BackScene(TransitionType.Auto);

            var redirectDiff = controller.Diffs[^1];
            Assert.AreEqual(IdC, redirectDiff.CurrentMainSceneId);
            Assert.AreEqual(IdA, redirectDiff.NextMainSceneId);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator CurrentMainSceneId_AfterPreReboot_IsNull() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(new StubSceneTransitionController());

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.PreReboot();

            Assert.IsNull(manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator PreReboot_DuringTransition_Throws() => UniTask.ToCoroutine(async () =>
        {
            var controller = new HoldingStubController();
            var manager = CreateManager(controller);

            var transition = manager.TransitionScene(new TestTransitionData(IdA));

            var thrown = false;
            try
            {
                await manager.PreReboot();
            }
            catch (InvalidOperationException)
            {
                thrown = true;
            }

            controller.Complete();
            await transition;

            Assert.IsTrue(thrown);
        });

        [UnityTest]
        public IEnumerator TransitionScene_WhileAlreadyTransitioning_Throws() => UniTask.ToCoroutine(async () =>
        {
            var controller = new HoldingStubController();
            var manager = CreateManager(controller);

            var firstTransition = manager.TransitionScene(new TestTransitionData(IdA));

            // IsTransition = true here; the second request must not be dropped silently.
            var thrown = false;
            try
            {
                await manager.TransitionScene(new TestTransitionData(IdB));
            }
            catch (LHSceneTransitionRefusedException)
            {
                thrown = true;
            }

            controller.Complete();
            await firstTransition;

            Assert.IsTrue(thrown);
            Assert.AreEqual(1, controller.CallCount);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator BackScene_WhileAlreadyTransitioning_Throws() => UniTask.ToCoroutine(async () =>
        {
            var controller = new HoldingStubController();
            var manager = CreateManager(controller);

            var firstTransition = manager.TransitionScene(new TestTransitionData(IdA));

            var thrown = false;
            try
            {
                await manager.BackScene(TransitionType.Auto);
            }
            catch (LHSceneTransitionRefusedException)
            {
                thrown = true;
            }

            controller.Complete();
            await firstTransition;

            Assert.IsTrue(thrown);
            Assert.AreEqual(1, controller.CallCount);
        });

        [UnityTest]
        public IEnumerator TransitionScene_CanTransitionFalse_SkipsWithoutException([Values] bool isCurrentScene) => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            controller.Reset();

            // The data decides not to be a destination: skipped by design, not an error.
            await manager.TransitionScene(new TestTransitionData(isCurrentScene ? IdA : IdB, canTransition: false));

            Assert.AreEqual(0, controller.CallCount);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
            Assert.IsFalse(manager.IsTransition);
        });

        [UnityTest]
        public IEnumerator TransitionScene_LHSceneInterceptException_RedirectsToNewTarget() => UniTask.ToCoroutine(async () =>
        {
            var redirectTarget = new TestTransitionData(IdC);
            var controller = new ThrowOnceStubController(new LHSceneInterceptException(redirectTarget));
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));

            // First call threw; second call is the redirect to IdC
            Assert.AreEqual(2, controller.CallCount);
            Assert.AreEqual(IdC, controller.LastNextTransitionData.MainSceneId);
        });

        // ---- transition to the current main scene ----

        [UnityTest]
        public IEnumerator TransitionScene_ToCurrentMainScene_ThrowsWithoutTransition() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            controller.Reset();

            var thrown = false;
            try
            {
                await manager.TransitionScene(new TestTransitionData(IdA));
            }
            catch (LHSceneTransitionRefusedException)
            {
                thrown = true;
            }

            Assert.IsTrue(thrown);

            Assert.AreEqual(0, controller.CallCount);
            Assert.IsFalse(manager.IsTransition);

            // The stack is unchanged: a new transition and Back still work.
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdA, controller.LastNextTransitionData.MainSceneId);
        });

        [UnityTest]
        public IEnumerator BackScene_OnlyCurrentMainSceneLeftAsTarget_DoesNothing() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);

            // Stack A, B (not backable), A: reachable by forward transitions alone.
            // The only candidate left is A, the current scene, so there is nowhere to go back to.
            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB, canBackTransition: false));
            await manager.TransitionScene(new TestTransitionData(IdA));
            controller.Reset();

            await manager.BackScene(TransitionType.Auto);
            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(0, controller.CallCount);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
            Assert.AreEqual(0, observer.Notifications.Count);

            // Nothing was popped: a forward transition and Back return to this A.
            await manager.TransitionScene(new TestTransitionData(IdC));
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
            Assert.AreEqual(1, observer.Notifications.Count);
        });

        [UnityTest]
        public IEnumerator BackScene_OnlyNonBackableEntriesBelow_DoesNothing() => UniTask.ToCoroutine(async () =>
        {
            var controller = new StubSceneTransitionController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA, canBackTransition: false));
            await manager.TransitionScene(new TestTransitionData(IdB));
            controller.Reset();

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(0, controller.CallCount);
            Assert.AreEqual(IdB, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator TransitionScene_TenRedirectsInARow_Work() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(new MutualRedirectStubController(10));

            await manager.TransitionScene(new TestTransitionData(IdB));

            Assert.AreEqual(IdB, manager.CurrentMainSceneId);
        });

        // Two scenes that redirect to each other. Without a limit, the transition would never end, and a reboot would wait for it.
        [UnityTest]
        public IEnumerator TransitionScene_EndlessRedirects_Throws() => UniTask.ToCoroutine(async () =>
        {
            var controller = new MutualRedirectStubController(100);
            var manager = CreateManager(controller);
            await manager.TransitionScene(new TestTransitionData(IdA));

            Exception exception = null;
            try
            {
                await manager.TransitionScene(new TestTransitionData(IdB));
            }
            catch (InvalidOperationException e) when (e is not LHSceneTransitionRefusedException)
            {
                exception = e;
            }

            Assert.IsNotNull(exception, "The redirects ended without an exception.");
            StringAssert.Contains($"from '{IdB}' to '{IdC}'", exception.Message);
            Assert.AreEqual(12, controller.CallCount, "A, B, and ten redirects");
            Assert.IsFalse(manager.IsTransition);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator TransitionScene_InterceptRedirectToCurrentMainScene_Throws() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);
            await manager.TransitionScene(new TestTransitionData(IdA));

            // B is intercepted and redirected to A, which is the scene on screen.
            controller.ThrowOnNextCall(new LHSceneInterceptException(new TestTransitionData(IdA)));
            var thrown = false;
            try
            {
                await manager.TransitionScene(new TestTransitionData(IdB));
            }
            catch (InvalidOperationException e) when (e is not LHSceneTransitionRefusedException)
            {
                thrown = true;
            }

            Assert.IsTrue(thrown);

            Assert.AreEqual(2, controller.Diffs.Count);
            Assert.IsFalse(manager.IsTransition);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
        });

        // ---- history entries ----

        [UnityTest]
        public IEnumerator TransitionScene_EachVisitGetsNewEntryId_EvenForSameScene() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdA));

            Assert.IsNull(controller.CurrentEntryIds[0]);
            Assert.AreEqual(3, controller.NextEntryIds.Distinct().Count());
            Assert.AreEqual(controller.NextEntryIds[0], controller.CurrentEntryIds[1]);
            Assert.AreEqual(controller.NextEntryIds[1], controller.CurrentEntryIds[2]);
        });

        [UnityTest]
        public IEnumerator BackScene_EntersTargetVisitEntryId() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdC));
            var visitB = controller.NextEntryIds[1];
            var visitC = controller.NextEntryIds[2];

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(visitC, controller.CurrentEntryIds[^1]);
            Assert.AreEqual(visitB, controller.NextEntryIds[^1]);
        });

        [UnityTest]
        public IEnumerator BackScene_NotifiesLeftEntryOnce_ForwardNotifiesNothing() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            Assert.AreEqual(0, observer.Notifications.Count);

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(1, observer.Notifications.Count);
            CollectionAssert.AreEquivalent(new[] { controller.NextEntryIds[1] }, observer.Notifications[0]);
        });

        [UnityTest]
        public IEnumerator BackScene_SkippedTargets_AreNotified() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB, canBackTransition: false));
            await manager.TransitionScene(new TestTransitionData(IdC));

            await manager.BackScene(TransitionType.Auto);

            CollectionAssert.AreEquivalent(
                new[] { controller.NextEntryIds[1], controller.NextEntryIds[2] },
                observer.Notifications.Single());
        });

        [UnityTest]
        public IEnumerator BackScene_InterceptedAndRedirected_NotifiesLeftEntryAndTargetAfterRedirect() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdC));

            controller.ThrowOnNextCall(new LHSceneInterceptException(new TestTransitionData(IdA)));
            await manager.BackScene(TransitionType.Auto);

            CollectionAssert.AreEquivalent(
                new[] { controller.NextEntryIds[1], controller.NextEntryIds[2] },
                observer.Notifications.Single());
        });

        [UnityTest]
        public IEnumerator TransitionScene_BackMainSceneId_NotifiesTrimmedEntries() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.TransitionScene(new TestTransitionData(IdC), TransitionType.Auto, IdA);

            // Only B is trimmed: A stays as the Back target and C is the scene on screen.
            var removed = observer.Notifications.Single();
            CollectionAssert.AreEquivalent(new[] { controller.NextEntryIds[1] }, removed);
        });

        [UnityTest]
        public IEnumerator PreReboot_NotifiesEveryRemainingEntry() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));
            await manager.PreReboot();

            CollectionAssert.AreEquivalent(controller.NextEntryIds, observer.Notifications.Single());
        });

        [UnityTest]
        public IEnumerator BackScene_FailsWithException_NotifiesNothingUntilPreReboot() => UniTask.ToCoroutine(async () =>
        {
            LogAssert.Expect(LogType.Error, new Regex("Exception during scene transition"));
            await AssertBackSceneEndsWithoutCompletion(new InvalidOperationException("test failure"));
        });

        [UnityTest]
        public IEnumerator BackScene_Cancelled_NotifiesNothingUntilPreRebootWithoutErrorLog() => UniTask.ToCoroutine(async () =>
        {
            // No LogAssert.Expect: a cancellation is not a failure and must not log an error.
            await AssertBackSceneEndsWithoutCompletion(new OperationCanceledException());
        });

        // Back from B to A ends with the given exception (a failure or a cancellation). Both keep the same history promise:
        // the scene on screen stays current, the popped Back target is kept for the observers,
        // and nothing is reported until PreReboot.
        static async UniTask AssertBackSceneEndsWithoutCompletion(Exception exception)
        {
            var controller = new RecordingStubController();
            var manager = CreateManager(controller);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));

            controller.ThrowOnNextCall(exception);
            Exception thrown = null;
            try
            {
                await manager.BackScene(TransitionType.Auto);
            }
            catch (Exception e)
            {
                thrown = e;
            }

            Assert.IsInstanceOf(exception.GetType(), thrown);
            Assert.IsFalse(manager.IsTransition);
            Assert.AreEqual(IdB, manager.CurrentMainSceneId);
            Assert.AreEqual(0, observer.Notifications.Count);

            await manager.PreReboot();

            CollectionAssert.AreEquivalent(controller.NextEntryIds.Take(2), observer.Notifications.Single());
        }

        [Test]
        public void AddObserver_Twice_Throws()
        {
            var history = (ISceneHistory)CreateManager(new StubSceneTransitionController());
            var observer = new RecordingHistoryObserver();
            history.AddObserver(observer);

            Assert.Throws<InvalidOperationException>(() => history.AddObserver(observer));
        }

        [Test]
        public void RemoveObserver_NotRegistered_Throws()
        {
            var history = (ISceneHistory)CreateManager(new StubSceneTransitionController());

            Assert.Throws<InvalidOperationException>(() => history.RemoveObserver(new RecordingHistoryObserver()));
        }

        [UnityTest]
        public IEnumerator RemovedObserver_IsNotNotified() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(new StubSceneTransitionController());
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);
            ((ISceneHistory)manager).RemoveObserver(observer);

            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.PreReboot();

            Assert.AreEqual(0, observer.Notifications.Count);
        });

        [UnityTest]
        public IEnumerator ObserverThatThrows_StopsNeitherTheTransitionNorTheOthers() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(new StubSceneTransitionController());
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(new ThrowingHistoryObserver());
            ((ISceneHistory)manager).AddObserver(observer);
            LogAssert.Expect(LogType.Error, new Regex("(?s)ThrowingHistoryObserver.*test failure"));
            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));

            await manager.BackScene(TransitionType.Auto);

            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
            Assert.AreEqual(1, observer.Notifications.Count);
        });

        // ---- reboot ----

        [UnityTest]
        public IEnumerator BeginReboot_RefusesRequestsUntilEveryHandleIsDisposed() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RebootStubController();
            var manager = CreateManager(controller);
            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));

            var first = manager.BeginReboot();
            var second = manager.BeginReboot();
            first.Dispose();
            first.Dispose();

            await AssertRefused(() => manager.TransitionScene(new TestTransitionData(IdC)));
            await AssertRefused(() => manager.BackScene(TransitionType.Auto));
            CollectionAssert.AreEqual(new[] { "BlockInput" }, controller.InputCalls);

            second.Dispose();

            CollectionAssert.AreEqual(new[] { "BlockInput", "UnblockInput" }, controller.InputCalls);
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator PreReboot_RefusesRequestsWhileItRuns() => UniTask.ToCoroutine(async () =>
        {
            var controller = new RebootStubController();
            var manager = CreateManager(controller);
            await manager.TransitionScene(new TestTransitionData(IdA));

            await manager.PreReboot(() => AssertRefused(() => manager.TransitionScene(new TestTransitionData(IdB))));

            CollectionAssert.AreEqual(new[] { "BlockInput", "UnblockInput" }, controller.InputCalls);
            await manager.TransitionScene(new TestTransitionData(IdB));
            Assert.AreEqual(IdB, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator PreReboot_BeforeLeaveFails_ChangesNothing([Values] bool isOnAnotherThread) => UniTask.ToCoroutine(async () =>
        {
            var controller = new RebootStubController();
            var mainSceneManager = new StubMainSceneManager();
            var manager = CreateManager(controller, mainSceneManager);
            var observer = new RecordingHistoryObserver();
            ((ISceneHistory)manager).AddObserver(observer);
            await manager.TransitionScene(new TestTransitionData(IdA));
            await manager.TransitionScene(new TestTransitionData(IdB));

            var message = string.Empty;
            try
            {
                await manager.PreReboot(async () =>
                {
                    if (isOnAnotherThread)
                    {
                        await UniTask.Yield();
                        await UniTask.SwitchToThreadPool();
                    }

                    throw new InvalidOperationException("test failure");
                });
            }
            catch (InvalidOperationException e)
            {
                message = e.Message;
            }

            Assert.AreEqual("test failure", message);
            Assert.IsTrue(controller.IsUnblockedOnMainThread);
            Assert.AreEqual(0, mainSceneManager.PreRebootCount);
            Assert.AreEqual(0, observer.Notifications.Count);
            CollectionAssert.AreEqual(new[] { "BlockInput", "UnblockInput" }, controller.InputCalls);
            await manager.BackScene(TransitionType.Auto);
            Assert.AreEqual(IdA, manager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator PreReboot_ScenesGetAContext_WhateverTheControllerDoes([Values("HasOne", "HasNone", "Fails")] string controllerCase) => UniTask.ToCoroutine(async () =>
        {
            var gameObject = new GameObject();
            try
            {
                var scene = gameObject.AddComponent<TestMainScene>();
                var controller = new RebootStubController();
                var manager = CreateManager(controller, new StubMainSceneManager { LoadedScenes = new MainSceneBase[] { scene } });
                await manager.TransitionScene(new TestTransitionData(IdA));
                await scene.Enter(null, CancellationToken.None);
                var expected = new SceneTransitionContext(null, default, default, null, null, null, null, null, null);
                switch (controllerCase)
                {
                    case "HasOne":
                        controller.CreateContext = _ => expected;
                        break;
                    case "Fails":
                        controller.CreateContext = _ => throw new InvalidOperationException("test failure");
                        LogAssert.Expect(LogType.Error, new Regex("test failure"));
                        break;
                }

                await manager.PreReboot();

                var context = scene.LeaveContext;
                if (controllerCase == "HasOne")
                {
                    Assert.AreSame(expected, context);
                    return;
                }

                Assert.IsNull(context.TransitionData.MainSceneId);
                Assert.AreEqual(TransitionDirectionType.Back, context.TransitionDirectionType);
                Assert.AreEqual(TransitionType.Exclusive, context.TransitionType);
                Assert.IsNotNull(context.CurrentHistoryEntryId);
                Assert.IsNull(context.NextHistoryEntryId);
                Assert.IsNotNull(context.MainSceneManager);
                Assert.IsNotNull(context.ModuleSceneManager);
                Assert.AreEqual(IdA, context.SceneTransitionDiff.CurrentMainSceneId);
                Assert.IsNull(context.SceneTransitionDiff.NextMainSceneId);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        });

        [UnityTest]
        public IEnumerator PreReboot_AfterDispose_IsCancelled() => UniTask.ToCoroutine(async () =>
        {
            var mainSceneManager = new StubMainSceneManager();
            var manager = CreateManager(new StubSceneTransitionController(), mainSceneManager);
            ((IDisposable)manager).Dispose();

            var cancelled = false;
            try
            {
                await manager.PreReboot();
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }

            Assert.IsTrue(cancelled);
            Assert.AreEqual(0, mainSceneManager.PreRebootCount);
        });

        static async UniTask AssertRefused(Func<UniTask> request)
        {
            var refused = false;
            try
            {
                await request();
            }
            catch (LHSceneTransitionRefusedException)
            {
                refused = true;
            }

            Assert.IsTrue(refused);
        }

        // ---- scene groups ----

        [UnityTest]
        public IEnumerator TransitionScene_SceneWithoutAGroup_ThrowsWithTheCause() => UniTask.ToCoroutine(async () =>
        {
            var groups = new Dictionary<MainSceneId, SceneGroup>
            {
                { IdA, null },
                { IdB, GroupA }
            };

            foreach (var id in groups.Keys)
            {
                var controller = new StubSceneTransitionController();
                ISceneManager manager = new SceneManager(controller, new StubMainSceneManager(), new StubModuleSceneManager(), new StubSceneGroupProvider(groups));

                InvalidOperationException exception = null;
                try
                {
                    await manager.TransitionScene(new TestTransitionData(id));
                }
                catch (InvalidOperationException e)
                {
                    exception = e;
                }

                Assert.IsNotNull(exception, $"{id}");
                StringAssert.Contains($"'{id}' is not in a SceneGroup", exception.Message);
                Assert.AreEqual(0, controller.CallCount);
                Assert.IsFalse(manager.IsTransition);
            }
        });

        // ---- stubs ----

        class RebootStubController : ISceneTransitionController
        {
            public List<string> InputCalls { get; } = new();
            public bool IsUnblockedOnMainThread { get; private set; }
            public Func<SceneTransitionDiff, ISceneTransitionContext> CreateContext { get; set; } = _ => null;

            public UniTask StartTransitionSequence(
                TransitionDataBase transitionData,
                SceneTransitionDiff sceneTransitionDiff,
                SceneHistoryEntryId currentHistoryEntryId,
                SceneHistoryEntryId nextHistoryEntryId,
                TransitionDirectionType transitionDirectionType,
                TransitionType transitionType,
                CancellationToken cancelToken) => UniTask.CompletedTask;

            public ISceneTransitionContext CreateRebootContext(SceneTransitionDiff sceneTransitionDiff, SceneHistoryEntryId currentHistoryEntryId) => CreateContext(sceneTransitionDiff);
            public void BlockInput() => InputCalls.Add(nameof(BlockInput));

            public void UnblockInput()
            {
                InputCalls.Add(nameof(UnblockInput));
                IsUnblockedOnMainThread = PlayerLoopHelper.IsMainThread;
            }
        }

        class TestMainScene : MainSceneBase
        {
            public ISceneTransitionContext LeaveContext { get; private set; }

            public override MainSceneId MainSceneId => IdA;

            protected override UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                LeaveContext = context;
                return UniTask.CompletedTask;
            }
        }

        class ThrowingHistoryObserver : ISceneHistoryObserver
        {
            public void OnHistoryEntriesRemoved(IReadOnlyList<SceneHistoryEntryId> removedEntryIds)
            {
                throw new InvalidOperationException("test failure");
            }
        }

        class StubSceneTransitionController : ISceneTransitionController
        {
            public int CallCount { get; private set; }
            public TransitionDirectionType LastDirection { get; private set; }
            public TransitionDataBase LastNextTransitionData { get; private set; }

            public void Reset()
            {
                CallCount = 0;
            }

            public UniTask StartTransitionSequence(
                TransitionDataBase transitionData,
                SceneTransitionDiff sceneTransitionDiff,
                SceneHistoryEntryId currentHistoryEntryId,
                SceneHistoryEntryId nextHistoryEntryId,
                TransitionDirectionType transitionDirectionType,
                TransitionType transitionType,
                CancellationToken cancelToken)
            {
                CallCount++;
                LastDirection = transitionDirectionType;
                LastNextTransitionData = transitionData;
                return UniTask.CompletedTask;
            }
        }

        class StubSceneGroupProvider : ISceneGroupProvider
        {
            readonly Dictionary<MainSceneId, SceneGroup> map;

            public StubSceneGroupProvider(Dictionary<MainSceneId, SceneGroup> map)
            {
                this.map = map;
            }

            public SceneGroup GetSceneGroup(MainSceneId id) => map[id];
        }

        class StubMainSceneManager : IMainSceneManager
        {
            public int PreRebootCount { get; private set; }
            public IReadOnlyList<MainSceneBase> LoadedScenes { get; set; } = Array.Empty<MainSceneBase>();

            public IReadOnlyList<MainSceneBase> GetLoadedScenes() => LoadedScenes;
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

            public UniTask PreReboot()
            {
                PreRebootCount++;
                return UniTask.CompletedTask;
            }
        }

        // Without the members that are new in 1.2.0, like one that a product has written for 1.1.0.
        class StubModuleSceneManager : IModuleSceneManager
        {
            public int PreRebootCount { get; private set; }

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

            public UniTask PreReboot()
            {
                PreRebootCount++;
                return UniTask.CompletedTask;
            }
        }

        class TestTransitionData : TransitionDataBase
        {
            public override MainSceneId MainSceneId { get; }

            public TestTransitionData(MainSceneId id, bool canTransition = true, bool canBackTransition = true)
            {
                MainSceneId = id;
                CanTransition = canTransition;
                CanBackTransition = canBackTransition;
            }
        }

        class HoldingStubController : ISceneTransitionController
        {
            UniTaskCompletionSource tcs = new UniTaskCompletionSource();
            public int CallCount { get; private set; }

            public void Complete() => tcs.TrySetResult();

            public async UniTask StartTransitionSequence(
                TransitionDataBase transitionData,
                SceneTransitionDiff sceneTransitionDiff,
                SceneHistoryEntryId currentHistoryEntryId,
                SceneHistoryEntryId nextHistoryEntryId,
                TransitionDirectionType transitionDirectionType,
                TransitionType transitionType,
                CancellationToken cancelToken)
            {
                CallCount++;

                // Each call waits for its own Complete, and stops waiting when the token is cancelled.
                var completion = new UniTaskCompletionSource();
                tcs = completion;
                using (cancelToken.Register(() => completion.TrySetCanceled(cancelToken)))
                {
                    await completion.Task;
                }
            }
        }

        class RecordingStubController : ISceneTransitionController
        {
            Exception toThrow;

            public List<SceneTransitionDiff> Diffs { get; } = new();
            public List<SceneHistoryEntryId> CurrentEntryIds { get; } = new();
            public List<SceneHistoryEntryId> NextEntryIds { get; } = new();

            public void ThrowOnNextCall(Exception exception)
            {
                toThrow = exception;
            }

            public UniTask StartTransitionSequence(
                TransitionDataBase transitionData,
                SceneTransitionDiff sceneTransitionDiff,
                SceneHistoryEntryId currentHistoryEntryId,
                SceneHistoryEntryId nextHistoryEntryId,
                TransitionDirectionType transitionDirectionType,
                TransitionType transitionType,
                CancellationToken cancelToken)
            {
                Diffs.Add(sceneTransitionDiff);
                CurrentEntryIds.Add(currentHistoryEntryId);
                NextEntryIds.Add(nextHistoryEntryId);

                if (toThrow != null)
                {
                    var exception = toThrow;
                    toThrow = null;
                    throw exception;
                }

                return UniTask.CompletedTask;
            }
        }

        class RecordingHistoryObserver : ISceneHistoryObserver
        {
            public List<SceneHistoryEntryId[]> Notifications { get; } = new();

            public void OnHistoryEntriesRemoved(IReadOnlyList<SceneHistoryEntryId> removedEntryIds)
            {
                Notifications.Add(removedEntryIds.ToArray());
            }
        }

        // B redirects to C, and C to B.
        class MutualRedirectStubController : ISceneTransitionController
        {
            int redirectCount;

            public int CallCount { get; private set; }

            public MutualRedirectStubController(int redirectCount)
            {
                this.redirectCount = redirectCount;
            }

            public UniTask StartTransitionSequence(
                TransitionDataBase transitionData,
                SceneTransitionDiff sceneTransitionDiff,
                SceneHistoryEntryId currentHistoryEntryId,
                SceneHistoryEntryId nextHistoryEntryId,
                TransitionDirectionType transitionDirectionType,
                TransitionType transitionType,
                CancellationToken cancelToken)
            {
                CallCount++;
                if (transitionData.MainSceneId == IdA || redirectCount == 0)
                {
                    return UniTask.CompletedTask;
                }

                redirectCount--;
                throw new LHSceneInterceptException(new TestTransitionData(transitionData.MainSceneId == IdB ? IdC : IdB));
            }
        }

        class ThrowOnceStubController : ISceneTransitionController
        {
            LHSceneInterceptException toThrow;
            public int CallCount { get; private set; }
            public TransitionDataBase LastNextTransitionData { get; private set; }

            public ThrowOnceStubController(LHSceneInterceptException toThrow)
            {
                this.toThrow = toThrow;
            }

            public UniTask StartTransitionSequence(
                TransitionDataBase transitionData,
                SceneTransitionDiff sceneTransitionDiff,
                SceneHistoryEntryId currentHistoryEntryId,
                SceneHistoryEntryId nextHistoryEntryId,
                TransitionDirectionType transitionDirectionType,
                TransitionType transitionType,
                CancellationToken cancelToken)
            {
                CallCount++;
                LastNextTransitionData = transitionData;

                if (toThrow != null)
                {
                    var ex = toThrow;
                    toThrow = null;
                    throw ex;
                }

                return UniTask.CompletedTask;
            }
        }
    }
}
