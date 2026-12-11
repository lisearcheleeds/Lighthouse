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
            public UniTaskCompletionSource OnLaunchHold { get; set; }
            public UniTaskCompletionSource OnPreRebootHold { get; set; }

            public UniTask OnFirstLaunch(CancellationToken cancellationToken)
            {
                log.Add("OnFirstLaunch");
                return OnFirstLaunchException != null ? UniTask.FromException(OnFirstLaunchException) : UniTask.CompletedTask;
            }

            public async UniTask OnLaunch(CancellationToken cancellationToken)
            {
                log.Add("OnLaunch");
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
            }

            public TransitionDataBase GetEntryTransitionData() => EntryTransitionData;
        }

        class StubLauncherSceneLoader : ILauncherSceneLoader
        {
            readonly List<string> log;

            public StubLauncherSceneLoader(List<string> log)
            {
                this.log = log;
            }

            public UniTask LoadLauncherSceneSingle()
            {
                log.Add("LoadLauncherSingle");
                return UniTask.CompletedTask;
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
