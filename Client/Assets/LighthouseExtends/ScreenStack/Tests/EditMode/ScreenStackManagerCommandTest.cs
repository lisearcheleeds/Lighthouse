using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    /// <summary>
    /// Every command gets its result, and the stack stays in order: when a call is wrong, when a screen stack fails or cancels,
    /// and when the manager is shut down or disposed.
    /// </summary>
    public class ScreenStackManagerCommandTest
    {
        const string Message = "From the test";

        static readonly SceneHistoryEntryId Visit = new(1);

        static readonly string[] OpeningSteps = { "B.OnInitialize", "B.OnEnter", "B.PlayInAnimation" };
        static readonly string[] ClosingSteps = { "B.PlayOutAnimation", "B.OnLeave", "A.OnEnter", "A.PlayInAnimation" };
        static readonly string[] FailingSteps = { "B.ResetInAnimation", "B.OnInitialize", "A.PlayOutAnimation", "A.OnLeave", "B.OnEnter", "B.PlayInAnimation" };
        static readonly string[] ResumingSteps = { "A.Create", "B.OnInitialize", "A.OnLeave", "B.OnEnter", "B.PlayInAnimation" };

        // All calls in their order, and what a step does instead of ending at once.
        static readonly List<string> Calls = new();
        static readonly List<string> CallsOnAnotherThread = new();
        static readonly Dictionary<string, Func<UniTask>> Steps = new();
        static Func<UniTask> everyOtherStep;

        readonly Data a = new("A");
        readonly Data b = new("B");
        readonly Data c = new("C");

        InspectableManager inspectable;
        IScreenStackManager manager;

        [SetUp]
        public void SetUp()
        {
            Calls.Clear();
            CallsOnAnotherThread.Clear();
            Steps.Clear();
            everyOtherStep = () => UniTask.CompletedTask;
            inspectable = new InspectableManager();
            inspectable.Construct(new CanvasController(), new EntityFactory(), new BackgroundInputBlocker(), new InputBlocker(), new SceneHistory());
            manager = inspectable;
        }

        [UnityTest]
        public IEnumerator Open_TakesTheWaitingOnesInTheirOrder() => UniTask.ToCoroutine(async () =>
        {
            await manager.Enqueue(a);
            await manager.Enqueue(b);

            await manager.Open();
            AssertOpen("A");

            await manager.Open();
            AssertOpen("A", "B");
        });

        [UnityTest]
        public IEnumerator Open_WithData_OpensThisOne() => UniTask.ToCoroutine(async () =>
        {
            await manager.Enqueue(a);
            await manager.Enqueue(b);

            await manager.Open(c);
            AssertOpen("C");

            // B does not wait any more after that.
            await manager.Open(b);
            await manager.Open();
            AssertOpen("C", "B", "A");
            Assert.IsNotNull(await GetException(manager.Open()));
        });

        [UnityTest]
        public IEnumerator Close_LeavesTheWaitingOnes_UntilTheyAreClosedThemselves() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Enqueue(b);
            await manager.Enqueue(c);

            await manager.Close();
            await manager.Close();
            await manager.Close(b);
            await manager.Open();

            AssertOpen("C");
        });

        [UnityTest]
        public IEnumerator Close_WithData_OfASuspendedStack_RemovesItThere() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Open(b);
            await manager.Suspend(Visit);

            await manager.Close(a);

            await manager.Resume(Visit, false);
            AssertOpen("B");
        });

        [UnityTest]
        public IEnumerator Close_WithData_ThatIsEqualToAnother_ClosesTheOneThatIsMeant() => UniTask.ToCoroutine(async () =>
        {
            var first = new EqualData("First");
            var second = new EqualData("Second");
            await manager.Open(first);
            await manager.Open(second);

            await manager.Close(new EqualData("Third"));
            AssertOpen("First", "Second");

            await manager.Close(second);
            AssertOpen("First");
        });

        [UnityTest]
        public IEnumerator Close_AnOverlay_LeavesTheOneBelowOnScreen() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Open(new Data("Overlay", true));
            Calls.Clear();

            await manager.Close();

            Assert.AreEqual(1, Count("A.OnEnter"));
            Assert.AreEqual(0, Count("A.PlayInAnimation"));
        });

        [UnityTest]
        public IEnumerator Close_ShowsTheOthersAsIfItHadNeverBeenOpen(
            [Values] bool isOverlayB, [Values] bool isOverlayC, [Values("A", "B", "C")] string closed) => UniTask.ToCoroutine(async () =>
        {
            var all = new[] { a, new Data("B", isOverlayB), new Data("C", isOverlayC) };
            await OpenAll(all.Where(data => data.ToString() != closed));
            var expected = NamesOnScreen;
            await manager.ClearAll();
            Calls.Clear();
            await OpenAll(all);
            var outAnimations = Count($"{closed}.PlayOutAnimation") + (NamesOnScreen.Contains(closed) ? 1 : 0);

            await manager.Close(all.Single(data => data.ToString() == closed));

            CollectionAssert.AreEqual(expected, NamesOnScreen);
            Assert.AreEqual(outAnimations, Count($"{closed}.PlayOutAnimation"));
            AssertLeftAndDisposed(closed);
            Assert.AreEqual("Background.Block", LastBackgroundCall);

            // Only the one on top is entered.
            foreach (var name in inspectable.OpenNames)
            {
                Assert.AreEqual(name == inspectable.OpenNames.Last() ? 1 : 0, Count($"{name}.OnEnter") - Count($"{name}.OnLeave"), name);
            }
        });

        [UnityTest]
        public IEnumerator ClearAll_LetsAllThatAreOnScreenGoOutTogether() => UniTask.ToCoroutine(async () =>
        {
            await OpenAll(new[] { a, new Data("B", true), c });
            CollectionAssert.AreEqual(new[] { "A", "C" }, NamesOnScreen);
            Calls.Clear();
            Steps["A.PlayOutAnimation"] = () => UniTask.WaitUntil(() => Calls.Contains("C.PlayOutAnimation"));
            Steps["C.PlayOutAnimation"] = () => UniTask.WaitUntil(() => Calls.Contains("A.PlayOutAnimation"));

            Assert.IsNull(await GetException(manager.ClearAll()));

            Assert.AreEqual(0, Count("B.PlayOutAnimation"));
        });

        [UnityTest]
        public IEnumerator Suspend_Again_AddsToTheSave() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Suspend(Visit);
            await manager.Open(b);

            await manager.Suspend(Visit);

            AssertOpen();
            await manager.Resume(Visit, false);
            AssertOpen("A", "B");
        });

        [UnityTest]
        public IEnumerator Resume_LeavesTheOpenOnesBelow([Values] bool hasSave) => UniTask.ToCoroutine(async () =>
        {
            if (hasSave)
            {
                await manager.Open(a);
                await manager.Suspend(Visit);
            }

            await manager.Open(b);

            await manager.Resume(Visit, true);

            AssertOpen(hasSave ? new[] { "B", "A" } : new[] { "B" });
            Assert.AreEqual(1, Count("B.OnInitialize"));
        });

        [UnityTest]
        public IEnumerator RunBeforeNextCommand_PutsTheCommandsOfTheActionInFront() => UniTask.ToCoroutine(async () =>
        {
            manager.RunBeforeNextCommand(() => Assert.Fail("It was replaced."));
            manager.RunBeforeNextCommand(() => manager.Open(a).Forget());

            await manager.Open(b);
            AssertOpen("A", "B");

            await manager.Open(c);
            AssertOpen("A", "B", "C");
        });

        [UnityTest]
        public IEnumerator WrongCall_ChangesNothing() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(b);
            await manager.Suspend(Visit);
            await manager.Open(a);
            Calls.Clear();

            Assert.IsInstanceOf<InvalidOperationException>(await GetException(manager.Open()));
            Assert.IsInstanceOf<InvalidOperationException>(await GetException(manager.Open(a)));
            Assert.IsInstanceOf<InvalidOperationException>(await GetException(manager.Open(null)));
            Assert.IsInstanceOf<InvalidOperationException>(await GetException(manager.Enqueue(null)));

            CollectionAssert.IsEmpty(Calls.Where(call => !call.StartsWith("Input.")));
            AssertOpen("A");
            await manager.ClearCurrentAll();
            await manager.Resume(Visit, false);
            AssertOpen("B");
        });

        [UnityTest]
        public IEnumerator Failure_OfTheFactory_ChangesNothing([Values] bool isCancelled) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(b);
            await manager.Suspend(Visit);
            await manager.Open(a);
            Calls.Clear();
            Steps["C.Create"] = isCancelled ? Cancel : Throw;

            var exception = await GetException(manager.Open(c));

            Assert.AreEqual(isCancelled ? typeof(OperationCanceledException) : typeof(InvalidOperationException), exception?.GetType());
            CollectionAssert.AreEqual(new[] { "C.Create" }, Calls.Where(call => !call.StartsWith("Input.")));
            AssertOpen("A");
            await manager.ClearCurrentAll();
            await manager.Resume(Visit, false);
            AssertOpen("B");
        });

        [UnityTest]
        public IEnumerator Failure_DoesNotStopTheCommandsBehindIt([Values] bool cleanupFails) => UniTask.ToCoroutine(async () =>
        {
            var loading = new UniTaskCompletionSource();
            Steps["A.OnInitialize"] = () => loading.Task;
            LogAssert.Expect(LogType.Error, new Regex(Message));
            if (cleanupFails)
            {
                Steps["Background.UnBlock"] = ThrowOnce;
                LogAssert.Expect(LogType.Error, new Regex(Message));
            }

            var openA = manager.Open(a);
            var close = manager.Close();
            var openB = manager.Open(b);
            var suspend = manager.Suspend(Visit);

            loading.TrySetException(new InvalidOperationException(Message));

            Assert.AreEqual(Message, (await GetException(openA))?.Message);
            Assert.IsNull(await GetException(close));
            Assert.IsNull(await GetException(openB));
            Assert.IsNull(await GetException(suspend));
            Assert.AreEqual("Input.UnBlock", Calls.Last());
            AssertOpen();
            await manager.Resume(Visit, false);
            AssertOpen("B");
        });

        [UnityTest]
        public IEnumerator Failure_OfTheInputBlocker_DoesNotStopTheNextCommand() => UniTask.ToCoroutine(async () =>
        {
            Steps["Input.UnBlock"] = ThrowOnce;
            LogAssert.Expect(LogType.Exception, new Regex(Message));
            await manager.Open(a);
            await UniTask.Yield();

            Assert.IsNull(await GetException(manager.Open(b)));
        });

        [UnityTest]
        public IEnumerator Failure_RemovesAll([ValueSource(nameof(FailingSteps))] string step) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(c);
            await manager.Suspend(Visit);
            await manager.Enqueue(c);
            await manager.Open(a);
            Steps[step] = Throw;
            LogAssert.Expect(LogType.Error, new Regex(Message));

            Assert.AreEqual(Message, (await GetException(manager.Open(b)))?.Message);

            Steps.Clear();
            AssertOpen();
            AssertLeftAndDisposed("A");
            AssertLeftAndDisposed("B");
            Assert.AreEqual("Background.UnBlock", LastBackgroundCall);

            // Nothing waits, and nothing is saved.
            Assert.IsNotNull(await GetException(manager.Open()));
            await manager.Resume(Visit, false);
            AssertOpen();
        });

        [UnityTest]
        public IEnumerator Failure_OfOnLeaveAndDispose_StillRemovesAll() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Open(b);
            Steps["C.PlayInAnimation"] = Throw;
            Steps["C.OnLeave"] = Throw;
            Steps["A.Dispose"] = Throw;
            LogAssert.Expect(LogType.Error, new Regex(Message));
            LogAssert.Expect(LogType.Error, new Regex(Message));
            LogAssert.Expect(LogType.Error, new Regex(Message));

            Assert.AreEqual(Message, (await GetException(manager.Open(c)))?.Message);

            AssertOpen();
            AssertLeftAndDisposed("A");
            AssertLeftAndDisposed("B");
            AssertLeftAndDisposed("C");
        });

        [UnityTest]
        public IEnumerator ClearAll_CallsOnLeaveOnlyWhereItIsMissing() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Open(b);
            await manager.Enqueue(c);

            await manager.ClearAll();

            AssertOpen();
            AssertLeftAndDisposed("A");
            AssertLeftAndDisposed("B");
            Assert.AreEqual("Background.UnBlock", LastBackgroundCall);
            Assert.IsNotNull(await GetException(manager.Open()));
        });

        [UnityTest]
        public IEnumerator Open_CancelledByTheNewOne_LeavesTheOneBelowOnTop([ValueSource(nameof(OpeningSteps))] string step) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            Steps[step] = Cancel;

            Assert.IsInstanceOf<OperationCanceledException>(await GetException(manager.Open(b)));

            AssertOpen("A");
            Assert.AreEqual(1, Count("A.EndInAnimation"));
            Assert.AreEqual(Count("A.OnLeave") + 1, Count("A.OnEnter"));
            AssertLeftAndDisposed("B");

            await manager.Close();
            AssertOpen();
            AssertLeftAndDisposed("A");
            Assert.AreEqual("Background.UnBlock", LastBackgroundCall);
        });

        [UnityTest]
        public IEnumerator Open_CancelledByTheOneBelow_StillOpens([Values("A.PlayOutAnimation", "A.OnLeave")] string step) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            Steps[step] = Cancel;

            Assert.IsNull(await GetException(manager.Open(b)));

            AssertOpen("A", "B");
            Assert.AreEqual(1, Count("A.OnLeave"));
            Assert.AreEqual(1, Count("B.PlayInAnimation"));
        });

        [UnityTest]
        public IEnumerator Close_CancelledByAScreenStack_StillShowsTheOneBelow([ValueSource(nameof(ClosingSteps))] string step) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Open(b);
            Calls.Clear();
            Steps[step] = Cancel;

            Assert.IsNull(await GetException(manager.Close()));

            AssertOpen("A");
            CollectionAssert.IsSubsetOf(new[] { "B.PlayOutAnimation", "B.OnLeave", "B.Dispose", "A.OnEnter", "A.PlayInAnimation" }, Calls);
            Assert.AreEqual(step == "A.PlayInAnimation" ? 1 : 0, Count("A.EndInAnimation"));
            Assert.AreEqual("Background.Block", LastBackgroundCall);
        });

        [UnityTest]
        public IEnumerator Dispose_EndsAllCommands_AndTouchesNothing(
            [Values("B.Create", "B.OnInitialize", "A.PlayOutAnimation", "A.OnLeave", "B.OnEnter", "B.PlayInAnimation", "C.PlayOutAnimation")] string step) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            Steps[step] = () => UniTask.Never(CancellationToken.None);
            var commands = step[0] == 'C'
                ? new[] { manager.Open(c), manager.ClearAll(), manager.Open(b) }
                : new[] { manager.Open(b), manager.Close(), manager.Suspend(Visit) };
            await UniTask.WaitUntil(() => Calls.Contains(step)).Timeout(TimeSpan.FromSeconds(5));
            Calls.Clear();

            ((IDisposable)inspectable).Dispose();

            for (var i = step[0] == 'C' ? 1 : 0; i < commands.Length; i++)
            {
                Assert.IsInstanceOf<OperationCanceledException>(await GetException(commands[i]));
            }

            Assert.IsInstanceOf<OperationCanceledException>(await GetException(manager.Open(c)));
            CollectionAssert.AreEqual(new[] { "Input.UnBlock" }, Calls);
        });

        [UnityTest]
        public IEnumerator Dispose_DuringResume_TouchesNothing([ValueSource(nameof(ResumingSteps))] string step) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Open(b);
            await manager.Suspend(Visit);
            Calls.Clear();
            Steps[step] = () => UniTask.Never(CancellationToken.None);
            var resume = manager.Resume(Visit, true);
            await UniTask.WaitUntil(() => Calls.Contains(step)).Timeout(TimeSpan.FromSeconds(5));
            Calls.Clear();

            ((IDisposable)inspectable).Dispose();

            Assert.IsInstanceOf<OperationCanceledException>(await GetException(resume));
            CollectionAssert.AreEqual(new[] { "Input.UnBlock" }, Calls);
        });

        // For example a screen stack that starts the game again.
        [UnityTest]
        public IEnumerator Dispose_InsideAStep_EndsTheCommandThere([Values("B.OnEnter", "B.Dispose")] string step, [Values] bool fails) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            if (step == "B.Dispose")
            {
                await manager.Open(b);
            }

            Steps[step] = () =>
            {
                Calls.Clear();
                ((IDisposable)inspectable).Dispose();
                return fails ? Throw() : UniTask.CompletedTask;
            };

            Assert.IsInstanceOf<OperationCanceledException>(await GetException(step == "B.Dispose" ? manager.Close() : manager.Open(b)));

            await UniTask.DelayFrame(2);
            CollectionAssert.AreEqual(new[] { "Input.UnBlock" }, Calls);
        });

        [UnityTest]
        public IEnumerator Dispose_WhileTheFactoryCreates_CancelsItsToken_AndRemovesWhatItStillCreates() => UniTask.ToCoroutine(async () =>
        {
            var loading = new UniTaskCompletionSource();
            Steps["A.Create"] = () => loading.Task;
            var open = manager.Open(a);
            Assert.IsFalse(EntityFactory.LastToken.IsCancellationRequested);

            ((IDisposable)inspectable).Dispose();

            Assert.IsTrue(EntityFactory.LastToken.IsCancellationRequested);
            Assert.IsInstanceOf<OperationCanceledException>(await GetException(open));
            loading.TrySetResult();
            CollectionAssert.AreEqual(new[] { "Input.Block", "A.Create", "Input.UnBlock", "A.Dispose" }, Calls);
        });

        [UnityTest]
        public IEnumerator Shutdown_LeavesAndRemovesAllWithoutAnimations() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(c);
            await manager.Suspend(Visit);
            await manager.Enqueue(c);
            await manager.Open(a);
            await manager.Open(b);
            Calls.Clear();

            await manager.Shutdown();

            CollectionAssert.AreEqual(new[] { "B.OnLeave", "A.Dispose", "B.Dispose", "Background.UnBlock" }, Calls);
            AssertOpen();
        });

        [UnityTest]
        public IEnumerator Shutdown_DoesNotWaitForTheCommandThatIsRunning(
            [Values("B.Create", "B.OnInitialize", "A.PlayOutAnimation", "A.OnLeave", "B.OnEnter", "B.PlayInAnimation", "C.PlayOutAnimation")] string step) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            Steps[step] = () => UniTask.Never(CancellationToken.None);
            var commands = step[0] == 'C'
                ? new[] { manager.Open(c), manager.ClearAll(), manager.Open(b) }
                : new[] { manager.Open(b), manager.Close(), manager.Open(c) };
            await UniTask.WaitUntil(() => Calls.Contains(step)).Timeout(TimeSpan.FromSeconds(5));

            Assert.IsNull(await GetException(manager.Shutdown()));

            for (var i = step[0] == 'C' ? 1 : 0; i < commands.Length; i++)
            {
                Assert.IsInstanceOf<OperationCanceledException>(await GetException(commands[i]));
            }

            AssertOpen();
            foreach (var name in new[] { "A", "B", "C" }.Where(name => 0 < Count($"{name}.ResetInAnimation")))
            {
                AssertLeftAndDisposed(name);
            }

            Assert.AreEqual(Count("Input.Block"), Count("Input.UnBlock"));
        });

        [UnityTest]
        public IEnumerator Shutdown_GoesOnAfterAFailure() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            Steps["A.OnLeave"] = Throw;
            LogAssert.Expect(LogType.Error, new Regex(Message));

            Assert.IsNull(await GetException(manager.Shutdown()));

            AssertOpen();
            AssertLeftAndDisposed("A");
        });

        [UnityTest]
        public IEnumerator Shutdown_CalledAgain_LeavesOnlyOnce() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            Steps["A.OnLeave"] = () => UniTask.DelayFrame(3);

            await UniTask.WhenAll(manager.Shutdown(), manager.Shutdown());

            AssertLeftAndDisposed("A");
        });

        [UnityTest]
        public IEnumerator Shutdown_FollowedBySetupAtOnce_HasEndedAllCommands() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            var closing = manager.Close();
            var opening = manager.Open(b);
            Assert.AreEqual("A.Dispose", Calls.Last(), "Close has to wait for the next frame here.");

            await manager.Shutdown();
            manager.Setup();
            Calls.Clear();

            Assert.IsInstanceOf<OperationCanceledException>(await GetException(closing));
            Assert.IsInstanceOf<OperationCanceledException>(await GetException(opening));
            CollectionAssert.IsEmpty(Calls);
            AssertOpen();
        });

        // A reboot waits only a few seconds for an OnLeave.
        [UnityTest]
        public IEnumerator Shutdown_WhoseOnLeaveEndsLate_LeavesTheNextDialogsAlone() => UniTask.ToCoroutine(async () =>
        {
            var leaving = new UniTaskCompletionSource();
            await manager.Open(a);
            Steps["A.OnLeave"] = () => leaving.Task;
            var shutdown = manager.Shutdown();

            manager.Setup();
            AssertOpen();
            await manager.Open(b);
            Calls.Clear();
            leaving.TrySetResult();
            await shutdown;

            CollectionAssert.IsEmpty(Calls);
            AssertOpen("B");
        });

        [UnityTest]
        public IEnumerator Shutdown_WhoseOnLeaveEndsAfterDispose_DoesNothingMore() => UniTask.ToCoroutine(async () =>
        {
            var leaving = new UniTaskCompletionSource();
            await manager.Open(a);
            Steps["A.OnLeave"] = () => leaving.Task;
            var shutdown = manager.Shutdown();

            ((IDisposable)inspectable).Dispose();
            Calls.Clear();
            leaving.TrySetResult();
            await shutdown;

            CollectionAssert.IsEmpty(Calls);
            Assert.IsInstanceOf<OperationCanceledException>(await GetException(manager.Open(b)));
        });

        [UnityTest]
        public IEnumerator Shutdown_ForgetsTheActionBeforeTheNextCommand() => UniTask.ToCoroutine(async () =>
        {
            var isCalled = false;
            manager.RunBeforeNextCommand(() => isCalled = true);

            await manager.Shutdown();
            Assert.IsInstanceOf<OperationCanceledException>(await GetException(manager.Open(a)));

            Assert.IsFalse(isCalled);
        });

        // The manager can be in a scope that outlives the module scene.
        [UnityTest]
        public IEnumerator Shutdown_RefusesCommandsUntilTheNextSetup([Values] bool isSetupByCommand) => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(a);
            await manager.Shutdown();
            Assert.IsInstanceOf<OperationCanceledException>(await GetException(manager.Open(b)));

            if (isSetupByCommand)
            {
                manager.RunBeforeNextCommand(manager.Setup);
            }
            else
            {
                manager.Setup();
            }

            await manager.Open(b);
            AssertOpen("B");
            await manager.Shutdown();
            AssertOpen();
        });

        [UnityTest]
        public IEnumerator Shutdown_WhileTheFactoryCreates_RemovesWhatItStillCreates([Values] bool isSetupAgain) => UniTask.ToCoroutine(async () =>
        {
            var loading = new UniTaskCompletionSource();
            Steps["A.Create"] = () => loading.Task;
            var open = manager.Open(a);

            await manager.Shutdown();
            if (isSetupAgain)
            {
                manager.Setup();
            }

            loading.TrySetResult();

            Assert.IsInstanceOf<OperationCanceledException>(await GetException(open));
            Assert.AreEqual("A.Dispose", Calls.Last());
            AssertOpen();
        });

        [UnityTest]
        public IEnumerator StepsThatEndOnAnotherThread_AreFollowedByTheMainThread() => UniTask.ToCoroutine(async () =>
        {
            everyOtherStep = async () =>
            {
                // Not at once, or the caller goes on without a wait.
                await UniTask.Yield();
                await UniTask.SwitchToThreadPool();
            };

            Assert.IsNull(await GetException(manager.Open(a)));
            Assert.IsNull(await GetException(manager.Open(b)));
            Assert.IsNull(await GetException(manager.Close()));
            Assert.IsNull(await GetException(manager.Suspend(Visit)));
            Assert.IsNull(await GetException(manager.Resume(Visit, true)));
            AssertOpen("A");
            Assert.IsNull(await GetException(manager.Shutdown()));

            CollectionAssert.IsEmpty(CallsOnAnotherThread);
        });

        // A command that never ends fails the test instead of holding it.
        static async UniTask<Exception> GetException(UniTask task)
        {
            try
            {
                await task.Timeout(TimeSpan.FromSeconds(5));
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
        }

        static UniTask Throw()
        {
            throw new InvalidOperationException(Message);
        }

        static UniTask ThrowOnce()
        {
            Steps.Remove(Calls.Last());
            return Throw();
        }

        static UniTask Cancel()
        {
            throw new OperationCanceledException();
        }

        static int Count(string call)
        {
            return Calls.Count(x => x == call);
        }

        static string LastBackgroundCall => Calls.Last(call => call.StartsWith("Background."));

        // Those whose last animation was an in-animation.
        string[] NamesOnScreen => inspectable.OpenNames
            .Where(name => Calls.Last(call => call.StartsWith($"{name}.") && call.EndsWith("Animation")).Contains("InAnimation"))
            .ToArray();

        async UniTask OpenAll(IEnumerable<IScreenStackData> all)
        {
            foreach (var data in all)
            {
                await manager.Open(data);
            }
        }

        void AssertOpen(params string[] names)
        {
            CollectionAssert.AreEqual(names, inspectable.OpenNames);
            CollectionAssert.AreEqual(names, inspectable.DataNames);
        }

        // Every OnEnter got one OnLeave, and Dispose was the last call.
        static void AssertLeftAndDisposed(string name)
        {
            Assert.AreEqual(Count($"{name}.OnEnter"), Count($"{name}.OnLeave"), name);
            Assert.AreEqual(1, Count($"{name}.Dispose"), name);
            Assert.AreEqual($"{name}.Dispose", Calls.Last(call => call.StartsWith($"{name}.")));
        }

        static UniTask Record(string call)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                CallsOnAnotherThread.Add(call);
            }

            Calls.Add(call);
            return Steps.TryGetValue(call, out var step) ? step() : everyOtherStep();
        }

        class InspectableManager : ScreenStackManager
        {
            public IEnumerable<string> OpenNames => ScreenStackEntityList.Select(e => e.ScreenStackData.ToString());
            public IEnumerable<string> DataNames => (ScreenStackDataList ?? new List<IScreenStackData>()).Select(d => d.ToString());
        }

        class Data : IScreenStackData
        {
            readonly string name;

            public bool IsSystem => false;
            public bool IsOverlayOpen { get; }

            public Data(string name, bool isOverlayOpen = false)
            {
                this.name = name;
                IsOverlayOpen = isOverlayOpen;
            }

            public override string ToString()
            {
                return name;
            }
        }

        // Like records with the same values.
        class EqualData : Data
        {
            public EqualData(string name) : base(name)
            {
            }

            public override bool Equals(object obj)
            {
                return obj is EqualData;
            }

            public override int GetHashCode()
            {
                return 0;
            }
        }

        class FakeScreenStack : IScreenStack
        {
            readonly string name;

            public FakeScreenStack(string name)
            {
                this.name = name;
            }

            public void SetParent(Transform parentTransform)
            {
            }

            public UniTask OnInitialize()
            {
                return Record($"{name}.OnInitialize");
            }

            public UniTask OnEnter(bool isResume)
            {
                return Record($"{name}.OnEnter");
            }

            public UniTask OnLeave()
            {
                return Record($"{name}.OnLeave");
            }

            public void ResetInAnimation()
            {
                Record($"{name}.ResetInAnimation").Forget();
            }

            public UniTask PlayInAnimation()
            {
                return Record($"{name}.PlayInAnimation");
            }

            public void EndInAnimation()
            {
                Record($"{name}.EndInAnimation").Forget();
            }

            public void ResetOutAnimation()
            {
            }

            public UniTask PlayOutAnimation()
            {
                return Record($"{name}.PlayOutAnimation");
            }

            public void EndOutAnimation()
            {
                Record($"{name}.EndOutAnimation").Forget();
            }

            public void Dispose()
            {
                Record($"{name}.Dispose").Forget();
            }
        }

        class EntityFactory : IScreenStackEntityFactory
        {
            public static CancellationToken LastToken { get; private set; }

            public async UniTask<ScreenStackEntity> CreateAsync(IScreenStackData data, CancellationToken ct)
            {
                LastToken = ct;
                await Record($"{data}.Create");
                return new ScreenStackEntity(new FakeScreenStack(data.ToString()), data);
            }
        }

        class CanvasController : IScreenStackCanvasController
        {
            public void AddChild(IScreenStack screenStack, bool isSystemLayer)
            {
            }

            public void AddChild(IScreenStackBackgroundInputBlocker screenStackBackgroundInputBlocker, bool isSystemLayer)
            {
            }
        }

        class BackgroundInputBlocker : IScreenStackBackgroundInputBlocker
        {
            public void Setup()
            {
            }

            public void SetParent(Transform parent)
            {
            }

            public void BlockScreenStackBackground(bool isSystem)
            {
                Record("Background.Block").Forget();
            }

            public void UnBlock()
            {
                Record("Background.UnBlock").Forget();
            }
        }

        class InputBlocker : IInputBlocker
        {
            public IDisposable Block<T>(bool isSystemLayer = false)
            {
                Record("Input.Block").Forget();
                return null;
            }

            public void UnBlock<T>(bool isSystemLayer = false)
            {
                Record("Input.UnBlock").Forget();
            }
        }

        class SceneHistory : ISceneHistory
        {
            public void AddObserver(ISceneHistoryObserver observer)
            {
            }

            public void RemoveObserver(ISceneHistoryObserver observer)
            {
            }
        }
    }
}
