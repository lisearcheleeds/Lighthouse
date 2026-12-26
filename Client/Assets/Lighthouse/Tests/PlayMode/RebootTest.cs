using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// Reboots with the real launcher. The entry scene is Title.
    /// </summary>
    public class RebootTest : RecordingSceneTestBase
    {
        // The calls of the scenes in a transition from Title to Home, and in one from Home to Shop.
        static readonly string[] ExclusiveCalls =
        {
            "Title.SaveSceneState", "Home.LoadSceneState",
            "Title.OutAnimation", "Background.OutAnimation", "Logo.OutAnimation",
            "Title.OnLeave", "Background.OnLeaveToStay", "Logo.OnLeave",
            "Home.OnLoad", "Shop.OnLoad", "Home.ResetInAnimation", "Header.OnLoad", "Background.ResetInAnimation", "Header.ResetInAnimation",
            "Title.OnUnload", "Logo.OnUnload",
            "Home.OnSetup", "Home.OnEnter", "Background.OnEnter", "Header.OnSetup", "Header.OnEnter",
            "Home.InAnimation", "Background.InAnimation", "Header.InAnimation",
            "Home.OnSceneTransitionFinished", "Background.OnSceneTransitionFinished", "Header.OnSceneTransitionFinished"
        };

        static readonly string[] CrossCalls =
        {
            "Home.SaveSceneState", "Shop.LoadSceneState",
            "Shop.ResetInAnimation", "Cart.OnLoad", "Background.ResetInAnimation", "Cart.ResetInAnimation",
            "Shop.OnSetup", "Shop.OnEnter", "Background.OnEnter", "Cart.OnSetup", "Cart.OnEnter",
            "Shop.InAnimation", "Background.InAnimation", "Cart.InAnimation",
            "Home.OutAnimation", "Background.OutAnimation", "Header.OutAnimation",
            "Home.OnLeave", "Background.OnLeaveToStay", "Header.OnLeave",
            "Header.OnUnload",
            "Shop.OnSceneTransitionFinished", "Background.OnSceneTransitionFinished", "Cart.OnSceneTransitionFinished"
        };

        // The calls of the scenes in a reboot from Home.
        static readonly string[] RebootCalls =
        {
            "Home.SaveSceneState",
            "Home.OnLeave", "Background.OnLeave", "Header.OnLeave",
            "Home.OnUnload", "Shop.OnUnload", "Background.OnUnload", "Header.OnUnload"
        };

        IApplicationLauncher launcher;

        [SetUp]
        public void SetUp()
        {
            sceneApi.RegisterLauncher("Launcher", _ => RecordNow("Launcher", "Load"));
            launcher = productScope.Container.Resolve<IApplicationLauncher>();
        }

        [UnityTest]
        public IEnumerator Reboot_SavesAndLeavesTheScenesBeforeItStartsAgain() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);

            await launcher.Reboot();

            AssertCalls(
                new[] { "Input", "Home", "Process", "Launcher", "Title" },
                "Input.Block",
                "Home.SaveSceneState",
                "Process.OnPreReboot",
                "Home.OnLeave",
                "Home.OnUnload",
                "Launcher.Load",
                "Input.UnBlock",
                "Process.OnLaunch",
                "Input.Block",
                "Title.LoadSceneState",
                "Title.OnLoad",
                "Title.ResetInAnimation",
                "Title.OnSetup",
                "Title.OnEnter",
                "Title.ResetInAnimation",
                "Title.InAnimation",
                "Title.OnSceneTransitionFinished",
                "Input.UnBlock");
            AssertCalls(new[] { "Shop" }, "Shop.OnUnload");
            AssertCalls(new[] { "Header" }, "Header.OnLeave", "Header.OnUnload");
            Assert.Less(Calls.IndexOf("Home.OnLeave"), Calls.IndexOf("Header.OnLeave"));
            Assert.Less(Calls.IndexOf("Header.OnLeave"), Calls.IndexOf("Home.OnUnload"));
            Assert.Less(Calls.IndexOf("Shop.OnUnload"), Calls.IndexOf("Header.OnUnload"));
            await AssertStartedAgain();
        });

        [UnityTest]
        public IEnumerator Reboot_TellsTheScenesThatThereIsNoNextScene() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);

            await launcher.Reboot();

            foreach (var name in new[] { "Home", "Header", "Background" })
            {
                var context = Contexts[$"{name}.OnLeave"];
                Assert.AreEqual(TransitionDirectionType.Back, context.TransitionDirectionType);
                Assert.AreEqual(TransitionType.Exclusive, context.TransitionType);
                Assert.IsNull(context.TransitionData.MainSceneId);
                Assert.IsNull(context.NextHistoryEntryId);
                Assert.IsNotNull(context.SceneCameraManager);

                var sceneTransitionDiff = context.SceneTransitionDiff;
                Assert.IsNull(sceneTransitionDiff.NextMainSceneId);
                Assert.AreEqual(Home, sceneTransitionDiff.CurrentMainSceneId);
                CollectionAssert.AreEquivalent(new[] { Home, Shop }, sceneTransitionDiff.UnloadMainSceneIds);
                CollectionAssert.AreEquivalent(new[] { Background, Header }, sceneTransitionDiff.UnloadSceneModuleIds);
                CollectionAssert.AreEquivalent(new[] { Background, Header }, sceneTransitionDiff.DeactivateSceneModuleIds);
            }
        });

        [UnityTest]
        public IEnumerator Reboot_AfterAFailedExclusiveTransition_EndsEveryScene([ValueSource(nameof(ExclusiveCalls))] string failingCall) => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            await AssertRebootAfterFailure(Home, failingCall);
        });

        [UnityTest]
        public IEnumerator Reboot_AfterAFailedCrossTransition_EndsEveryScene([ValueSource(nameof(CrossCalls))] string failingCall) => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            await TransitionTo(Home);
            await AssertRebootAfterFailure(Shop, failingCall);
        });

        [UnityTest]
        public IEnumerator Reboot_GoesOnWhenASceneFails([ValueSource(nameof(RebootCalls))] string failingCall) => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            Actions[failingCall] = () => throw new InvalidOperationException("From the test");
            LogAssert.Expect(LogType.Error, new Regex($"(?s){failingCall.Split('.')[1]} failed.*From the test"));

            await launcher.Reboot();

            CollectionAssert.IsSubsetOf(RebootCalls, Calls);
            await AssertStartedAgain();
        });

        [UnityTest]
        public IEnumerator Reboot_DoesNotWaitForeverForAScene() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            AfterCall = call => call == "Home.OnLeave" ? UniTask.Never(CancellationToken.None) : UniTask.CompletedTask;

            // The other scenes get their calls after that, but there is no time left for them.
            foreach (var call in RebootCalls.Skip(1))
            {
                LogAssert.Expect(LogType.Error, new Regex($"{call.Split('.')[1]} did not end in time"));
            }

            // The game may be paused.
            Time.timeScale = 0;
            var startTime = Time.realtimeSinceStartup;
            try
            {
                await launcher.Reboot();
            }
            finally
            {
                Time.timeScale = 1;
            }

            // The limit is 5 seconds.
            Assert.Less(Time.realtimeSinceStartup - startTime, 10);
            CollectionAssert.IsSubsetOf(RebootCalls, Calls);
            await AssertStartedAgain();
        });

        [UnityTest]
        public IEnumerator SceneThatIsStillSetUp_IsNotEnteredAfterAnotherOneHasFailed() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();

            // OnSetup ends while the reboot still waits for another scene.
            AfterCall = call => call switch
            {
                "Header.OnSetup" => UniTask.DelayFrame(20),
                "Home.OnLeave" => UniTask.DelayFrame(40),
                _ => UniTask.CompletedTask
            };
            Actions["Background.OnEnter"] = () => throw new InvalidOperationException("From the test");
            LogAssert.Expect(LogType.Error, new Regex("From the test"));
            await CatchException(TransitionTo(Home));
            Actions.Clear();

            await launcher.Reboot();

            AssertCalls(new[] { "Header" }, "Header.OnLoad", "Header.ResetInAnimation", "Header.OnSetup", "Header.OnUnload");
            await AssertStartedAgain();
        });

        // For example "Retry" while there is no connection.
        [UnityTest]
        public IEnumerator Reboot_AfterAFailedReboot_StartsAgain(
            [Values("Process.OnPreReboot", "Process.OnLaunch", "Title.LoadSceneState", "Title.OnLoad", "Title.OnEnter", "Logo.OnEnter", "Title.InAnimation")] string failingCall) => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            Actions[failingCall] = () => throw new InvalidOperationException("From the test");
            if (!failingCall.StartsWith("Process."))
            {
                LogAssert.Expect(LogType.Error, new Regex("From the test"));
            }

            Assert.AreEqual("From the test", (await CatchException(launcher.Reboot()))?.Message);
            Assert.IsFalse(launcher.IsLaunching);
            Assert.AreEqual(0, InputBlockCount);
            Actions.Clear();

            await launcher.Reboot();

            await AssertStartedAgain();
        });

        // As behind a wrapper that a product has written for 1.1.0, without GetLoadedScenes.
        [UnityTest]
        public IEnumerator PreReboot_OfTheMainSceneManagerAlone_SavesTheSceneOnScreen() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            var mainSceneManager = productScope.Container.Resolve<IMainSceneManager>();

            await mainSceneManager.PreReboot();

            CollectionAssert.AreEqual(new[] { "Home.SaveSceneState" }, Calls);
            CollectionAssert.IsEmpty(mainSceneManager.GetLoadedScenes());
        });

        [UnityTest]
        public IEnumerator Reboot_BlocksTheInputUntilTheLauncherIsLoaded() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            var transition = TransitionTo(Shop);

            // From the first moment, and not only after the transition that is running.
            var reboot = launcher.Reboot();
            Assert.AreEqual(2, InputBlockCount);
            await transition;
            Assert.AreEqual(1, InputBlockCount);
            await reboot;

            // As at the launch.
            CollectionAssert.AreEqual(new[] { "Process.OnLaunch" }, CallsWithFreeInput);
            Assert.AreEqual(0, InputBlockCount);
        });

        [UnityTest]
        public IEnumerator Transition_DuringAReboot_IsRefused() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            Exception refusedInOnPreReboot = null;
            Actions["Process.OnPreReboot"] = () => CatchException(TransitionTo(Login)).ContinueWith(e => refusedInOnPreReboot = e).Forget();

            var transition = TransitionTo(Shop);
            var reboot = launcher.Reboot();
            await transition;

            // The reboot has not started its work yet.
            var refusedTransition = await CatchException(TransitionTo(Login));
            var refusedBack = await CatchException(sceneManager.BackScene());
            await reboot;

            foreach (var exception in new[] { refusedTransition, refusedBack, refusedInOnPreReboot })
            {
                Assert.IsInstanceOf<InvalidOperationException>(exception);
            }

            CollectionAssert.DoesNotContain(Calls, "Login.LoadSceneState");
            await AssertStartedAgain();
        });

        [UnityTest]
        public IEnumerator Redirect_OfTheRunningTransition_GoesOnDuringAReboot() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            UniTask reboot = default;
            Actions["Shop.LoadSceneState"] = () =>
            {
                reboot = launcher.Reboot();
                throw new LHSceneInterceptException(new TransitionData(Login));
            };

            await TransitionTo(Shop);
            Assert.AreEqual(Login, sceneManager.CurrentMainSceneId);
            await reboot;

            await AssertStartedAgain();
        });

        [UnityTest]
        public IEnumerator FailedOnPreReboot_KeepsTheSceneOnScreen([Values] bool isOnAnotherThread) => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            AfterCall = async call =>
            {
                if (call == "Process.OnPreReboot")
                {
                    if (isOnAnotherThread)
                    {
                        await EndOnAnotherThread();
                    }

                    throw new InvalidOperationException("From the test");
                }
            };

            var exception = await CatchException(launcher.Reboot());

            Assert.AreEqual("From the test", exception?.Message);
            CollectionAssert.IsEmpty(CallsOnAnotherThread);
            AssertCalls(new[] { "Home", "Header", "Launcher" }, "Home.SaveSceneState");
            AssertScenes("Background Header Home", "Shop");
            Assert.AreEqual(0, InputBlockCount);
            Assert.IsFalse(launcher.IsLaunching);

            await sceneManager.BackScene();
            Assert.AreEqual(Title, sceneManager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator Reboot_WithTheTokenOfAScene_IsNotStoppedByTheEndOfThatScene() => UniTask.ToCoroutine(async () =>
        {
            await LaunchAndGoTo(Home);
            var token = GetScene<MainScene>(Home.Name).destroyCancellationToken;

            await launcher.Reboot(token);

            Assert.IsTrue(token.IsCancellationRequested);
            await AssertStartedAgain();
        });

        [UnityTest]
        public IEnumerator CallsThatEndOnAnotherThread_AreFollowedByCallsOnTheMainThread() => UniTask.ToCoroutine(async () =>
        {
            AfterCall = _ => EndOnAnotherThread();

            await launcher.Launch();
            await TransitionTo(Home);
            await TransitionTo(Shop);
            await sceneManager.BackScene();
            await sceneManager.BackScene();
            await launcher.Reboot();

            CollectionAssert.IsEmpty(CallsOnAnotherThread);
            await AssertStartedAgain();
        });

        [UnityTest]
        public IEnumerator CallThatFailsOnAnotherThread_FreesTheInput([Values("Home.LoadSceneState", "Home.OnLoad", "Home.OnEnter")] string failingCall) => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            AfterCall = async call =>
            {
                if (call == failingCall)
                {
                    await EndOnAnotherThread();
                    throw new InvalidOperationException("From the test");
                }
            };
            LogAssert.Expect(LogType.Error, new Regex("From the test"));

            var exception = await CatchException(TransitionTo(Home));

            Assert.AreEqual("From the test", exception?.Message);
            Assert.AreEqual(0, InputBlockCount);
            CollectionAssert.IsEmpty(CallsOnAnotherThread);
            AfterCall = null;

            await launcher.Reboot();
            await AssertStartedAgain();
        });

        protected override void Configure(IContainerBuilder builder)
        {
            base.Configure(builder);
            builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
        }

        static async UniTask EndOnAnotherThread()
        {
            // Not at once, or the caller goes on without a wait.
            await UniTask.Yield();
            await UniTask.SwitchToThreadPool();
        }

        async UniTask LaunchAndGoTo(MainSceneId mainSceneId)
        {
            await launcher.Launch();
            await TransitionTo(mainSceneId);
            ClearCalls();
        }

        async UniTask AssertRebootAfterFailure(MainSceneId nextMainSceneId, string failingCall)
        {
            Actions[failingCall] = () => throw new InvalidOperationException("From the test");
            LogAssert.Expect(LogType.Error, new Regex("From the test"));
            var exception = await CatchException(TransitionTo(nextMainSceneId));
            Assert.AreEqual("From the test", exception?.Message, "The transition did not make the call.");
            Actions.Clear();
            var callsBeforeReboot = Calls.ToArray();

            await launcher.Reboot();

            // The scenes before the reboot. Every one of them was loaded once.
            var calls = Calls.TakeWhile(call => call != "Launcher.Load").ToArray();
            foreach (var scene in calls.Select(call => call.Split('.')[0]).Distinct())
            {
                var hooks = calls.Where(call => call.StartsWith($"{scene}.")).Select(call => call.Split('.')[1]).ToArray();
                var visits = hooks.Where(hook => hook is "OnEnter" or "OnLeave").ToArray();
                var message = $"{scene}: {string.Join(" ", hooks)}";
                Assert.AreNotEqual("OnEnter", visits.LastOrDefault(), message);
                Assert.IsFalse(visits.Zip(visits.Skip(1), (first, second) => first == "OnLeave" && second == "OnLeave").Any(x => x), message);
                Assert.LessOrEqual(hooks.Count(hook => hook == "OnUnload"), 1, message);
                if (visits.Any())
                {
                    Assert.AreEqual("OnUnload", hooks.Last(), message);
                }
            }

            // Only what was entered is saved.
            var enteredMainScenes = MainSceneIds
                .Select(id => id.Name)
                .Where(name => callsBeforeReboot.LastOrDefault(call => call == $"{name}.OnEnter" || call == $"{name}.OnLeave") == $"{name}.OnEnter")
                .Where(name => failingCall != $"{name}.OnEnter");
            CollectionAssert.AreEquivalent(
                enteredMainScenes.Select(name => $"{name}.SaveSceneState"),
                calls.Skip(callsBeforeReboot.Length).Where(call => call.EndsWith(".SaveSceneState")));

            await AssertStartedAgain();
        }

        // The entry scene is on screen, nothing is left of the time before, and the next transitions work.
        async UniTask AssertStartedAgain()
        {
            Assert.IsFalse(launcher.IsLaunching);
            Assert.IsFalse(sceneManager.IsTransition);
            Assert.AreEqual(0, InputBlockCount);
            Assert.AreEqual(Title, sceneManager.CurrentMainSceneId);
            AssertScenes("Background Logo Title");

            await sceneManager.BackScene();
            AssertScenes("Background Logo Title");

            await TransitionTo(Home);
            AssertScenes("Background Header Home", "Shop");
        }

        class LaunchProcess : IApplicationLaunchProcess
        {
            public UniTask OnFirstLaunch(CancellationToken cancellationToken)
            {
                return Record("Process", nameof(OnFirstLaunch));
            }

            public UniTask OnLaunch(CancellationToken cancellationToken)
            {
                return Record("Process", nameof(OnLaunch));
            }

            public UniTask OnPreReboot(CancellationToken cancellationToken)
            {
                return Record("Process", nameof(OnPreReboot));
            }

            public TransitionDataBase GetEntryTransitionData()
            {
                return new TransitionData(Title);
            }
        }
    }
}
