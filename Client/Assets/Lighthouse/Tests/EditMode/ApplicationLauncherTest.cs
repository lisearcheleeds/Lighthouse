using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Lighthouse.Tests.EditMode
{
    public class ApplicationLauncherTest
    {
        static readonly MainSceneId EntryId = new MainSceneId(1, "Entry");

        List<string> log;
        StubSceneManager sceneManager;
        StubLaunchProcess launchProcess;
        StubLauncherSceneLoader loader;
        IApplicationLauncher launcher;

        [SetUp]
        public void SetUp()
        {
            log = new List<string>();
            sceneManager = new StubSceneManager(log);
            launchProcess = new StubLaunchProcess(log);
            loader = new StubLauncherSceneLoader(log);
            launcher = new ApplicationLauncher(sceneManager, launchProcess, new StubInputBlocker(log), loader);
        }

        [UnityTest]
        public IEnumerator Launch_RunsStepsInOrder() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();

            CollectionAssert.AreEqual(
                new[] { "OnFirstLaunch", "OnLaunch", "TransitionScene:Entry", "UnloadLauncher" },
                log);
            Assert.IsFalse(launcher.IsLaunching);
        });

        [UnityTest]
        public IEnumerator Launch_CalledTwice_Throws() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();

            await AssertThrows<InvalidOperationException>(() => launcher.Launch());
        });

        [UnityTest]
        public IEnumerator Launch_EntryTransitionDataNull_Throws() => UniTask.ToCoroutine(async () =>
        {
            launchProcess.EntryTransitionData = null;

            await AssertThrows<InvalidOperationException>(() => launcher.Launch());

            CollectionAssert.DoesNotContain(log, "UnloadLauncher");
            Assert.IsFalse(launcher.IsLaunching);
        });

        [UnityTest]
        public IEnumerator Launch_HookThrows_PropagatesAndDoesNotTransition() => UniTask.ToCoroutine(async () =>
        {
            launchProcess.OnLaunchException = new ApplicationException("launch failed");

            await AssertThrows<ApplicationException>(() => launcher.Launch());

            CollectionAssert.DoesNotContain(log, "TransitionScene:Entry");
            Assert.IsFalse(launcher.IsLaunching);
        });

        [UnityTest]
        public IEnumerator Reboot_BeforeLaunch_Throws() => UniTask.ToCoroutine(async () =>
        {
            await AssertThrows<InvalidOperationException>(() => launcher.Reboot());
        });

        [UnityTest]
        public IEnumerator Reboot_RunsStepsInOrder_WithoutFirstLaunch() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            log.Clear();

            await launcher.Reboot();

            CollectionAssert.AreEqual(
                new[] { "Block", "OnPreReboot", "PreReboot", "LoadLauncherSingle", "UnBlock", "OnLaunch", "TransitionScene:Entry", "UnloadLauncher" },
                log);
            Assert.IsFalse(launcher.IsLaunching);
        });

        [UnityTest]
        public IEnumerator Reboot_AfterFirstLaunchFailed_RunsFirstLaunchAgain() => UniTask.ToCoroutine(async () =>
        {
            launchProcess.OnFirstLaunchException = new ApplicationException("first launch failed");
            await AssertThrows<ApplicationException>(() => launcher.Launch());

            launchProcess.OnFirstLaunchException = null;
            log.Clear();

            await launcher.Reboot();

            CollectionAssert.AreEqual(
                new[] { "Block", "OnPreReboot", "PreReboot", "LoadLauncherSingle", "UnBlock", "OnFirstLaunch", "OnLaunch", "TransitionScene:Entry", "UnloadLauncher" },
                log);
        });

        [UnityTest]
        public IEnumerator Reboot_DuringLaunch_Throws() => UniTask.ToCoroutine(async () =>
        {
            var hold = new UniTaskCompletionSource();
            launchProcess.OnLaunchHold = hold;

            var launch = launcher.Launch();
            Assert.IsTrue(launcher.IsLaunching);

            await AssertThrows<InvalidOperationException>(() => launcher.Reboot());

            hold.TrySetResult();
            await launch;
        });

        [UnityTest]
        public IEnumerator Reboot_ConcurrentCalls_RunOnce() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            log.Clear();

            var hold = new UniTaskCompletionSource();
            launchProcess.OnPreRebootHold = hold;

            var first = launcher.Reboot();
            var second = launcher.Reboot();
            Assert.IsTrue(launcher.IsLaunching);

            hold.TrySetResult();
            await UniTask.WhenAll(first, second);

            Assert.AreEqual(1, log.FindAll(x => x == "OnPreReboot").Count);
            Assert.AreEqual(1, log.FindAll(x => x == "LoadLauncherSingle").Count);
            Assert.IsFalse(launcher.IsLaunching);
        });

        [UnityTest]
        public IEnumerator Reboot_WaitsForCurrentTransitionToEnd() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            log.Clear();

            sceneManager.IsTransition = true;
            var reboot = launcher.Reboot();

            await UniTask.Yield();
            await UniTask.Yield();

            // From the first moment, and not only after the transition.
            CollectionAssert.AreEqual(new[] { "Block" }, log);

            sceneManager.IsTransition = false;
            await reboot;

            Assert.AreEqual("OnPreReboot", log[1]);
        });

        [UnityTest]
        public IEnumerator Reboot_Failed_CanRebootAgain() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();

            launchProcess.OnLaunchException = new ApplicationException("launch failed");
            await AssertThrows<ApplicationException>(() => launcher.Reboot());
            Assert.IsFalse(launcher.IsLaunching);

            launchProcess.OnLaunchException = null;
            log.Clear();
            await launcher.Reboot();

            Assert.AreEqual("UnloadLauncher", log[log.Count - 1]);
        });

        [UnityTest]
        public IEnumerator Reboot_FailsBeforeTheLauncherIsLoaded_FreesTheInput(
            [Values("OnPreReboot", "LoadLauncherSingle")] string failingStep) => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            log.Clear();
            var exception = new ApplicationException("failed");
            launchProcess.OnPreRebootException = failingStep == "OnPreReboot" ? exception : null;
            loader.LoadException = failingStep == "LoadLauncherSingle" ? exception : null;

            await AssertThrows<ApplicationException>(() => launcher.Reboot());

            Assert.AreEqual("UnBlock", log[log.Count - 1]);
            Assert.AreEqual(failingStep, log[log.Count - 2]);
            Assert.IsFalse(launcher.IsLaunching);

            launchProcess.OnPreRebootException = null;
            loader.LoadException = null;
            await launcher.Reboot();
            Assert.AreEqual("UnloadLauncher", log[log.Count - 1]);
        });

        [UnityTest]
        public IEnumerator Reboot_CancelledDuringATransition_StopsThere() => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            log.Clear();
            using var cancellationTokenSource = new CancellationTokenSource();
            sceneManager.IsTransition = true;

            var reboot = launcher.Reboot(cancellationTokenSource.Token);
            cancellationTokenSource.Cancel();
            await AssertThrows<OperationCanceledException>(() => reboot);

            CollectionAssert.AreEqual(new[] { "Block", "UnBlock" }, log);
            Assert.IsFalse(launcher.IsLaunching);
        });

        [UnityTest]
        public IEnumerator Reboot_CancelledAfterOnPreReboot_GoesOn([Values] bool withFirstLaunch) => UniTask.ToCoroutine(async () =>
        {
            launchProcess.OnFirstLaunchException = withFirstLaunch ? new ApplicationException("first launch failed") : null;
            try
            {
                await launcher.Launch();
            }
            catch (ApplicationException)
            {
                launchProcess.OnFirstLaunchException = null;
            }

            // The token of a scene, which ends together with that scene.
            using var cancellationTokenSource = new CancellationTokenSource();
            sceneManager.OnPreReboot = cancellationTokenSource.Cancel;
            launchProcess.IsCancelled = false;

            await launcher.Reboot(cancellationTokenSource.Token);

            Assert.IsTrue(cancellationTokenSource.IsCancellationRequested);
            Assert.AreEqual("UnloadLauncher", log[log.Count - 1]);
            Assert.IsFalse(launchProcess.IsCancelled);
        });

        static async UniTask AssertThrows<TException>(Func<UniTask> action) where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException)
            {
                return;
            }

            Assert.Fail($"Expected {typeof(TException).Name}.");
        }

        // ---- stubs ----

        // Without the members that are new in 1.2.0, like one that a product has written for 1.1.0.
        class StubSceneManager : ISceneManager
        {
            readonly List<string> log;

            public StubSceneManager(List<string> log)
            {
                this.log = log;
            }

            public bool IsTransition { get; set; }

            public MainSceneId CurrentMainSceneId => null;
            public Action OnPreReboot { get; set; }

            public UniTask TransitionScene(TransitionDataBase nextTransitionData, TransitionType transitionType, MainSceneId backMainSceneId)
            {
                log.Add($"TransitionScene:{nextTransitionData.MainSceneId.Name}");
                return UniTask.CompletedTask;
            }

            public UniTask BackScene(TransitionType transitionType) => UniTask.CompletedTask;

            public UniTask PreReboot()
            {
                log.Add("PreReboot");
                OnPreReboot?.Invoke();
                return UniTask.CompletedTask;
            }
        }

        class StubInputBlocker : IInputBlocker
        {
            readonly List<string> log;

            public StubInputBlocker(List<string> log)
            {
                this.log = log;
            }

            public IDisposable Block<T>(bool isSystemLayer = false)
            {
                log.Add("Block");
                return null;
            }

            public void UnBlock<T>(bool isSystemLayer = false)
            {
                log.Add("UnBlock");
            }
        }

        class StubLaunchProcess : IApplicationLaunchProcess
        {
            readonly List<string> log;

            public StubLaunchProcess(List<string> log)
            {
                this.log = log;
            }

            public TransitionDataBase EntryTransitionData { get; set; } = new EntryTransitionDataStub();
            public Exception OnFirstLaunchException { get; set; }
            public Exception OnLaunchException { get; set; }
            public Exception OnPreRebootException { get; set; }
            public UniTaskCompletionSource OnLaunchHold { get; set; }
            public UniTaskCompletionSource OnPreRebootHold { get; set; }
            public bool IsCancelled { get; set; }

            public UniTask OnFirstLaunch(CancellationToken cancellationToken)
            {
                log.Add("OnFirstLaunch");
                IsCancelled |= cancellationToken.IsCancellationRequested;
                return OnFirstLaunchException != null ? UniTask.FromException(OnFirstLaunchException) : UniTask.CompletedTask;
            }

            public async UniTask OnLaunch(CancellationToken cancellationToken)
            {
                log.Add("OnLaunch");
                IsCancelled |= cancellationToken.IsCancellationRequested;
                if (OnLaunchHold != null)
                {
                    await OnLaunchHold.Task;
                }

                if (OnLaunchException != null)
                {
                    throw OnLaunchException;
                }
            }

            public async UniTask OnPreReboot(CancellationToken cancellationToken)
            {
                log.Add("OnPreReboot");
                if (OnPreRebootHold != null)
                {
                    await OnPreRebootHold.Task;
                }

                if (OnPreRebootException != null)
                {
                    throw OnPreRebootException;
                }
            }

            public TransitionDataBase GetEntryTransitionData()
            {
                return EntryTransitionData;
            }
        }

        class StubLauncherSceneLoader : ILauncherSceneLoader
        {
            readonly List<string> log;

            public StubLauncherSceneLoader(List<string> log)
            {
                this.log = log;
            }

            public Exception LoadException { get; set; }

            public UniTask LoadLauncherSceneSingle()
            {
                log.Add("LoadLauncherSingle");
                return LoadException != null ? UniTask.FromException(LoadException) : UniTask.CompletedTask;
            }

            public UniTask UnloadLauncherScene()
            {
                log.Add("UnloadLauncher");
                return UniTask.CompletedTask;
            }
        }

        class EntryTransitionDataStub : TransitionDataBase
        {
            public override MainSceneId MainSceneId => EntryId;
        }
    }
}
