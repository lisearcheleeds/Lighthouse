using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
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
            launcher = new ApplicationLauncher(sceneManager, launchProcess, loader);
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
                new[] { "OnPreReboot", "PreReboot", "LoadLauncherSingle", "OnLaunch", "TransitionScene:Entry", "UnloadLauncher" },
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
                new[] { "OnPreReboot", "PreReboot", "LoadLauncherSingle", "OnFirstLaunch", "OnLaunch", "TransitionScene:Entry", "UnloadLauncher" },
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
            CollectionAssert.IsEmpty(log);

            sceneManager.IsTransition = false;
            await reboot;

            Assert.AreEqual("OnPreReboot", log[0]);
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
        public IEnumerator Reboot_HoldsBeginRebootUntilTheLauncherIsLoaded() => UniTask.ToCoroutine(async () =>
        {
            UseRebootSceneManager();
            await launcher.Launch();
            log.Clear();

            await launcher.Reboot();

            CollectionAssert.AreEqual(
                new[] { "BeginReboot", "Save", "OnPreReboot", "Leave", "LoadLauncherSingle", "EndReboot", "OnLaunch", "TransitionScene:Entry", "UnloadLauncher" },
                log);
        });

        [UnityTest]
        public IEnumerator Reboot_StartsWithBeginRebootAlsoDuringATransition() => UniTask.ToCoroutine(async () =>
        {
            UseRebootSceneManager();
            await launcher.Launch();
            log.Clear();
            sceneManager.IsTransition = true;

            var reboot = launcher.Reboot();
            CollectionAssert.AreEqual(new[] { "BeginReboot" }, log);

            sceneManager.IsTransition = false;
            await reboot;
        });

        [UnityTest]
        public IEnumerator Reboot_FailsBeforeTheLauncherIsLoaded_EndsReboot([Values("OnPreReboot", "LoadLauncherSingle")] string failingStep) => UniTask.ToCoroutine(async () =>
        {
            UseRebootSceneManager();
            await launcher.Launch();
            log.Clear();
            var exception = new ApplicationException("failed");
            launchProcess.OnPreRebootException = failingStep == "OnPreReboot" ? exception : null;
            loader.LoadException = failingStep == "LoadLauncherSingle" ? exception : null;

            await AssertThrows<ApplicationException>(() => launcher.Reboot());

            Assert.AreEqual("EndReboot", log[log.Count - 1]);
            Assert.AreEqual(failingStep, log[log.Count - 2]);
            Assert.IsFalse(launcher.IsLaunching);

            launchProcess.OnPreRebootException = null;
            loader.LoadException = null;
            await launcher.Reboot();
            Assert.AreEqual("UnloadLauncher", log[log.Count - 1]);
        });

        [UnityTest]
        public IEnumerator Reboot_CancelledBeforeOnPreReboot_StopsThere([Values("Transition", "Save")] string cancelledStep) => UniTask.ToCoroutine(async () =>
        {
            var rebootSceneManager = UseRebootSceneManager();
            await launcher.Launch();
            log.Clear();
            using var cancellationTokenSource = new CancellationTokenSource();
            if (cancelledStep == "Save")
            {
                rebootSceneManager.OnSave = cancellationTokenSource.Cancel;
            }

            sceneManager.IsTransition = cancelledStep == "Transition";
            var reboot = launcher.Reboot(cancellationTokenSource.Token);
            if (cancelledStep == "Transition")
            {
                cancellationTokenSource.Cancel();
            }

            await AssertThrows<OperationCanceledException>(() => reboot);

            CollectionAssert.AreEqual(
                cancelledStep == "Save" ? new[] { "BeginReboot", "Save", "EndReboot" } : new[] { "BeginReboot", "EndReboot" },
                log);
            Assert.IsFalse(launcher.IsLaunching);
        });

        [UnityTest]
        public IEnumerator Reboot_CancelledAfterOnPreReboot_GoesOn([Values] bool withFirstLaunch) => UniTask.ToCoroutine(async () =>
        {
            var rebootSceneManager = UseRebootSceneManager();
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
            rebootSceneManager.OnLeave = cancellationTokenSource.Cancel;
            launchProcess.IsCancelled = false;

            await launcher.Reboot(cancellationTokenSource.Token);

            Assert.IsTrue(cancellationTokenSource.IsCancellationRequested);
            Assert.AreEqual("UnloadLauncher", log[log.Count - 1]);
            Assert.IsFalse(launchProcess.IsCancelled);
        });

        [UnityTest]
        public IEnumerator HooksThatEndOnAnotherThread_AreFollowedByTheMainThread([Values] bool isPreRebootFailing) => UniTask.ToCoroutine(async () =>
        {
            UseRebootSceneManager();
            launchProcess.EndsOnAnotherThread = true;
            await launcher.Launch();
            launchProcess.OnPreRebootException = isPreRebootFailing ? new ApplicationException("failed") : null;

            try
            {
                await launcher.Reboot();
            }
            catch (ApplicationException)
            {
                Assert.IsTrue(isPreRebootFailing);
            }

            // Every step checks its thread.
            Assert.AreEqual(isPreRebootFailing ? "EndReboot" : "UnloadLauncher", log[log.Count - 1]);
        });

        RebootSceneManager UseRebootSceneManager()
        {
            var rebootSceneManager = new RebootSceneManager(log);
            sceneManager = rebootSceneManager;
            launcher = new ApplicationLauncher(sceneManager, launchProcess, loader);
            return rebootSceneManager;
        }

        static void AssertMainThread()
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                throw new InvalidOperationException("Not on the main thread.");
            }
        }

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

            public UniTask TransitionScene(TransitionDataBase nextTransitionData, TransitionType transitionType, MainSceneId backMainSceneId)
            {
                AssertMainThread();
                log.Add($"TransitionScene:{nextTransitionData.MainSceneId.Name}");
                return UniTask.CompletedTask;
            }

            public UniTask BackScene(TransitionType transitionType) => UniTask.CompletedTask;

            public UniTask PreReboot()
            {
                log.Add("PreReboot");
                return UniTask.CompletedTask;
            }
        }

        class RebootSceneManager : StubSceneManager, ISceneManager
        {
            readonly List<string> log;

            public Action OnSave { get; set; }
            public Action OnLeave { get; set; }

            public RebootSceneManager(List<string> log) : base(log)
            {
                this.log = log;
            }

            IDisposable ISceneManager.BeginReboot()
            {
                log.Add("BeginReboot");
                return new RebootHandle(log);
            }

            async UniTask ISceneManager.PreReboot(Func<UniTask> beforeLeave)
            {
                log.Add("Save");
                OnSave?.Invoke();
                await beforeLeave();
                await UniTask.SwitchToMainThread();
                log.Add("Leave");
                OnLeave?.Invoke();
            }

            class RebootHandle : IDisposable
            {
                readonly List<string> log;

                public RebootHandle(List<string> log)
                {
                    this.log = log;
                }

                public void Dispose()
                {
                    AssertMainThread();
                    log.Add("EndReboot");
                }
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
            public bool EndsOnAnotherThread { get; set; }
            public bool IsCancelled { get; set; }

            public async UniTask OnFirstLaunch(CancellationToken cancellationToken)
            {
                AssertMainThread();
                log.Add("OnFirstLaunch");
                IsCancelled |= cancellationToken.IsCancellationRequested;
                await EndOnAnotherThread();

                if (OnFirstLaunchException != null)
                {
                    throw OnFirstLaunchException;
                }
            }

            public async UniTask OnLaunch(CancellationToken cancellationToken)
            {
                AssertMainThread();
                log.Add("OnLaunch");
                IsCancelled |= cancellationToken.IsCancellationRequested;
                await EndOnAnotherThread();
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
                AssertMainThread();
                log.Add("OnPreReboot");
                await EndOnAnotherThread();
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
                AssertMainThread();
                return EntryTransitionData;
            }

            async UniTask EndOnAnotherThread()
            {
                if (EndsOnAnotherThread)
                {
                    // Not at once, or the caller goes on without a wait.
                    await UniTask.Yield();
                    await UniTask.SwitchToThreadPool();
                }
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
                AssertMainThread();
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
