using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Lighthouse.Tests.EditMode
{
    public class RebootSequenceTest
    {
        static readonly TimeSpan LongTimeLimit = TimeSpan.FromSeconds(30);
        static readonly TimeSpan ShortTimeLimit = TimeSpan.FromSeconds(0.2);
        static readonly ModuleSceneId ModuleId = new(1, "Module");

        static readonly List<string> Calls = new();

        // What a scene does in a call. The key is "Scene.Call".
        static readonly Dictionary<string, Func<CancellationToken, UniTask>> Actions = new();

        readonly List<GameObject> gameObjects = new();

        [SetUp]
        public void SetUp()
        {
            Calls.Clear();
            Actions.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var gameObject in gameObjects)
            {
                Object.DestroyImmediate(gameObject);
            }

            gameObjects.Clear();
        }

        // ---- Save ----

        [UnityTest]
        public IEnumerator Save_SavesOnlyWhatIsEntered() => UniTask.ToCoroutine(async () =>
        {
            var scenes = await CreateMainScenes();

            await RebootSequence.Save(scenes, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "Entered.SaveSceneState" }, Calls);
        });

        [UnityTest]
        public IEnumerator Save_GoesOnAfterAFailure() => UniTask.ToCoroutine(async () =>
        {
            var scenes = new[] { await CreateEntered<MainScene>("First"), await CreateEntered<MainScene>("Second") };
            Calls.Clear();
            Actions["First.SaveSceneState"] = _ => throw new InvalidOperationException("From the test");
            LogAssert.Expect(LogType.Error, new Regex(@"(?s)MainScene\.SaveSceneState failed.*From the test"));

            await RebootSequence.Save(scenes, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "First.SaveSceneState", "Second.SaveSceneState" }, Calls);
        });

        [UnityTest]
        public IEnumerator Save_EndsWithTheApplication([Values] bool isSaveCancelled) => UniTask.ToCoroutine(async () =>
        {
            var scenes = new[] { await CreateEntered<MainScene>("First"), await CreateEntered<MainScene>("Second") };
            Calls.Clear();
            using var application = new CancellationTokenSource();
            Actions["First.SaveSceneState"] = cancelToken =>
            {
                application.Cancel();
                return isSaveCancelled ? UniTask.FromCanceled(cancelToken) : UniTask.CompletedTask;
            };

            // No error log: the save has not failed.
            await AssertCancelled(RebootSequence.Save(scenes, application.Token));

            CollectionAssert.AreEqual(new[] { "First.SaveSceneState" }, Calls);
        });

        // ---- Leave ----

        [UnityTest]
        public IEnumerator Leave_CallsWhatASceneHasNotGotYet() => UniTask.ToCoroutine(async () =>
        {
            var scenes = await CreateMainScenes();

            await Leave(scenes, Array.Empty<ModuleSceneBase>(), LongTimeLimit);

            CollectionAssert.AreEquivalent(
                new[]
                {
                    "Entered.OnLeave", "Entered.OnUnload",
                    "FailedInOnEnter.OnLeave", "FailedInOnEnter.OnUnload",
                    "FailedInSecondOnEnter.OnLeave", "FailedInSecondOnEnter.OnUnload",
                    "Loaded.OnUnload",
                    "Left.OnUnload",
                    "FailedInOnLeave.OnUnload"
                },
                Calls);

            // Nobody is called again.
            Calls.Clear();
            await Leave(scenes, Array.Empty<ModuleSceneBase>(), LongTimeLimit);
            CollectionAssert.IsEmpty(Calls);
        });

        [UnityTest]
        public IEnumerator Leave_CallsMainScenesBeforeModuleScenes() => UniTask.ToCoroutine(async () =>
        {
            var main = await CreateEntered<MainScene>("Main");
            var module = await CreateEntered<ModuleScene>("Module");
            Calls.Clear();
            foreach (var call in new[] { "Main.OnLeave", "Module.OnLeave", "Main.OnUnload", "Module.OnUnload" })
            {
                Actions[call] = _ => UniTask.DelayFrame(3);
            }

            await Leave(new[] { main }, new[] { module }, LongTimeLimit);

            CollectionAssert.AreEqual(new[] { "Main.OnLeave", "Module.OnLeave", "Main.OnUnload", "Module.OnUnload" }, Calls);
        });

        [UnityTest]
        public IEnumerator Leave_ModuleSceneThatHasOnlyBeenToldThatItStays_IsLeft() => UniTask.ToCoroutine(async () =>
        {
            var staying = await CreateEntered<ModuleScene>("Staying");
            var left = await CreateEntered<ModuleScene>("Left");
            await staying.Leave(CreateContext(), CancellationToken.None);
            await left.Leave(CreateContext(ModuleId), CancellationToken.None);
            Calls.Clear();

            await Leave(Array.Empty<MainSceneBase>(), new[] { staying, left }, LongTimeLimit);

            CollectionAssert.AreEqual(new[] { "Staying.OnLeave", "Staying.OnUnload", "Left.OnUnload" }, Calls);
        });

        [UnityTest]
        public IEnumerator Leave_ModuleSceneThatWasSwitchedOnBeforeEnter_IsLeft() => UniTask.ToCoroutine(async () =>
        {
            var scene = Create<ModuleScene>("Module");
            await scene.CallBaseOnEnter();

            await Leave(Array.Empty<MainSceneBase>(), new[] { scene }, LongTimeLimit);

            CollectionAssert.AreEqual(new[] { "Module.OnLeave", "Module.OnUnload" }, Calls);
        });

        [UnityTest]
        public IEnumerator Leave_GoesOnAfterFailures() => UniTask.ToCoroutine(async () =>
        {
            var first = await CreateEntered<MainScene>("First");
            var second = await CreateEntered<MainScene>("Second");
            var module = await CreateEntered<ModuleScene>("Module");
            Calls.Clear();
            foreach (var call in new[] { "First.OnLeave", "Module.OnLeave", "First.OnUnload", "Module.OnUnload" })
            {
                Actions[call] = _ => throw new InvalidOperationException("From the test");
                LogAssert.Expect(LogType.Error, new Regex($@"(?s){call.Split('.')[1]} failed.*From the test"));
            }

            await Leave(new[] { first, second }, new[] { module }, LongTimeLimit);

            CollectionAssert.AreEqual(
                new[] { "First.OnLeave", "Second.OnLeave", "Module.OnLeave", "First.OnUnload", "Second.OnUnload", "Module.OnUnload" },
                Calls);
        });

        [UnityTest]
        public IEnumerator Leave_ScenesThatNeverEnd_AreCalledButNotWaitedFor() => UniTask.ToCoroutine(async () =>
        {
            var main = await CreateEntered<MainScene>("Main");
            var module = await CreateEntered<ModuleScene>("Module");
            Calls.Clear();
            var token = CancellationToken.None;
            Actions["Main.OnLeave"] = cancelToken =>
            {
                token = cancelToken;
                return UniTask.Never(CancellationToken.None);
            };
            Actions["Module.OnLeave"] = Actions["Module.OnUnload"] = _ => UniTask.Never(CancellationToken.None);
            LogAssert.Expect(LogType.Error, new Regex(@"MainScene\.OnLeave did not end in time"));
            LogAssert.Expect(LogType.Error, new Regex(@"ModuleScene\.OnLeave did not end in time"));
            LogAssert.Expect(LogType.Error, new Regex(@"ModuleScene\.OnUnload did not end in time"));
            var stopwatch = Stopwatch.StartNew();

            await Leave(new[] { main }, new[] { module }, ShortTimeLimit);

            // One limit for all of them.
            Assert.Less(stopwatch.Elapsed.TotalSeconds, 5);
            Assert.IsTrue(token.IsCancellationRequested);
            CollectionAssert.AreEqual(new[] { "Main.OnLeave", "Module.OnLeave", "Main.OnUnload", "Module.OnUnload" }, Calls);
        });

        [UnityTest]
        public IEnumerator Leave_EndsWithTheApplication() => UniTask.ToCoroutine(async () =>
        {
            var main = await CreateEntered<MainScene>("Main");
            var module = await CreateEntered<ModuleScene>("Module");
            Calls.Clear();
            using var application = new CancellationTokenSource();
            Actions["Main.OnLeave"] = _ => UniTask.Never(CancellationToken.None);

            var leaving = Leave(new[] { main }, new[] { module }, LongTimeLimit, application.Token);
            application.Cancel();

            // No error log: the scenes have not failed.
            await AssertCancelled(leaving);
            CollectionAssert.AreEqual(new[] { "Main.OnLeave" }, Calls);
        });

        [UnityTest]
        public IEnumerator Leave_SkipsWhatIsDestroyed() => UniTask.ToCoroutine(async () =>
        {
            var destroyed = await CreateEntered<MainScene>("Destroyed");
            var main = await CreateEntered<MainScene>("Main");
            Calls.Clear();
            Object.DestroyImmediate(destroyed.gameObject);

            await RebootSequence.Save(new[] { destroyed, main }, CancellationToken.None);
            await Leave(new[] { destroyed, main }, Array.Empty<ModuleSceneBase>(), LongTimeLimit);

            CollectionAssert.AreEqual(new[] { "Main.SaveSceneState", "Main.OnLeave", "Main.OnUnload" }, Calls);
        });

        [UnityTest]
        public IEnumerator Calls_AreMadeOnTheMainThread() => UniTask.ToCoroutine(async () =>
        {
            var main = await CreateEntered<MainScene>("Main");
            var module = await CreateEntered<ModuleScene>("Module");
            Calls.Clear();
            var callsOnAnotherThread = new List<string>();
            foreach (var call in new[] { "Main.SaveSceneState", "Main.OnLeave", "Module.OnLeave", "Main.OnUnload", "Module.OnUnload" })
            {
                Actions[call] = async _ =>
                {
                    if (!PlayerLoopHelper.IsMainThread)
                    {
                        callsOnAnotherThread.Add(call);
                    }

                    // Not at once, or the caller goes on without a wait.
                    await UniTask.Yield();
                    await UniTask.SwitchToThreadPool();
                };
            }

            await RebootSequence.Save(new[] { main }, CancellationToken.None);
            Assert.IsTrue(PlayerLoopHelper.IsMainThread);
            await Leave(new[] { main }, new[] { module }, LongTimeLimit);
            Assert.IsTrue(PlayerLoopHelper.IsMainThread);

            Assert.AreEqual(5, Calls.Count);
            CollectionAssert.IsEmpty(callsOnAnotherThread);
        });

        // ---- SceneBase ----

        [UnityTest]
        public IEnumerator SceneThatIsEnteredAgain_IsUnloadedAgain() => UniTask.ToCoroutine(async () =>
        {
            var scene = await CreateEntered<MainScene>("Main");
            await scene.Unload();
            await scene.Unload();
            Assert.AreEqual(1, Calls.Count(call => call == "Main.OnUnload"));

            await scene.Enter(CreateContext(), CancellationToken.None);
            await scene.Unload();
            Assert.AreEqual(2, Calls.Count(call => call == "Main.OnUnload"));
        });

        [UnityTest]
        public IEnumerator SceneThatIsCancelledInOnSetup_IsNotEntered() => UniTask.ToCoroutine(async () =>
        {
            var scene = Create<MainScene>("Main");
            using var transition = new CancellationTokenSource();
            Actions["Main.OnSetup"] = _ =>
            {
                transition.Cancel();
                return UniTask.CompletedTask;
            };

            await AssertCancelled(scene.Enter(CreateContext(), transition.Token));

            CollectionAssert.AreEqual(new[] { "Main.OnSetup" }, Calls);
            Assert.IsFalse(scene.NeedsLeave);
        });

        static UniTask Leave(
            IReadOnlyList<MainSceneBase> mainScenes,
            IReadOnlyList<ModuleSceneBase> moduleScenes,
            TimeSpan timeLimit,
            CancellationToken cancelToken = default)
        {
            return RebootSequence.Leave(mainScenes, moduleScenes, CreateContext(ModuleId), timeLimit, cancelToken);
        }

        static ISceneTransitionContext CreateContext(params ModuleSceneId[] deactivatedModuleSceneIds)
        {
            var sceneTransitionDiff = new SceneTransitionDiff(null, null, Array.Empty<MainSceneId>(), deactivatedModuleSceneIds);
            return new SceneTransitionContext(
                new RebootTransitionData(), TransitionDirectionType.Back, TransitionType.Exclusive, sceneTransitionDiff, null, null, null, null, null);
        }

        static async UniTask AssertCancelled(UniTask task)
        {
            var isCancelled = false;
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
                isCancelled = true;
            }

            Assert.IsTrue(isCancelled);
        }

        // One for every state that a main scene can be in after a transition that has failed.
        async UniTask<MainSceneBase[]> CreateMainScenes()
        {
            var entered = await CreateEntered<MainScene>("Entered");
            var failedInOnEnter = Create<MainScene>("FailedInOnEnter");
            var failedInSecondOnEnter = await CreateEntered<MainScene>("FailedInSecondOnEnter");
            var loaded = Create<MainScene>("Loaded");
            var left = await CreateEntered<MainScene>("Left");
            var failedInOnLeave = await CreateEntered<MainScene>("FailedInOnLeave");
            var failedAfterOnUnload = await CreateEntered<MainScene>("FailedAfterOnUnload");
            await left.Leave(CreateContext(), CancellationToken.None);
            await failedAfterOnUnload.Leave(CreateContext(), CancellationToken.None);
            await failedAfterOnUnload.Unload();

            foreach (var call in new[] { "FailedInOnEnter.OnEnter", "FailedInSecondOnEnter.OnEnter", "FailedInOnLeave.OnLeave" })
            {
                Actions[call] = _ => throw new InvalidOperationException("From the test");
            }

            await AssertFails(failedInOnEnter.Enter(CreateContext(), CancellationToken.None));
            await AssertFails(failedInSecondOnEnter.Enter(CreateContext(), CancellationToken.None));
            await AssertFails(failedInOnLeave.Leave(CreateContext(), CancellationToken.None));

            Actions.Clear();
            Calls.Clear();
            return new MainSceneBase[] { entered, failedInOnEnter, failedInSecondOnEnter, loaded, left, failedInOnLeave, failedAfterOnUnload };
        }

        static async UniTask AssertFails(UniTask task)
        {
            string message = null;
            try
            {
                await task;
            }
            catch (InvalidOperationException e)
            {
                message = e.Message;
            }

            Assert.AreEqual("From the test", message);
        }

        async UniTask<T> CreateEntered<T>(string name) where T : SceneBase
        {
            var scene = Create<T>(name);
            await scene.Enter(CreateContext(), CancellationToken.None);
            return scene;
        }

        T Create<T>(string name) where T : SceneBase
        {
            var gameObject = new GameObject(name);
            gameObjects.Add(gameObject);
            return gameObject.AddComponent<T>();
        }

        static UniTask Call(string sceneName, string hook, CancellationToken cancelToken = default)
        {
            var call = $"{sceneName}.{hook}";
            Calls.Add(call);
            return Actions.TryGetValue(call, out var action) ? action(cancelToken) : UniTask.CompletedTask;
        }

        class MainScene : MainSceneBase
        {
            public override MainSceneId MainSceneId => null;

            public override UniTask SaveSceneState(CancellationToken cancelToken) => Call(name, nameof(SaveSceneState), cancelToken);
            public override UniTask OnUnload() => Call(name, nameof(OnUnload));
            protected override UniTask OnSetup() => Call(name, nameof(OnSetup));
            protected override UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken) => Call(name, nameof(OnEnter), cancelToken);
            protected override UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken) => Call(name, nameof(OnLeave), cancelToken);
        }

        class ModuleScene : ModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => ModuleId;

            public UniTask CallBaseOnEnter() => base.OnEnter(CreateContext(), CancellationToken.None);

            public override UniTask OnUnload() => Call(name, nameof(OnUnload));
            protected override UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken) => Call(name, nameof(OnEnter), cancelToken);
            protected override UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken) => Call(name, nameof(OnLeave), cancelToken);
        }
    }
}
