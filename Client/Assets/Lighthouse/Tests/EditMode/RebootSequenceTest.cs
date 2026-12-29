using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using NUnit.Framework;
using Object = UnityEngine.Object;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lighthouse.Tests.EditMode
{
    public class RebootSequenceTest
    {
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

        [UnityTest]
        public IEnumerator Leave_ModuleSceneThatWasSwitchedOnBeforeEnter_IsLeft() => UniTask.ToCoroutine(async () =>
        {
            var scene = Create<ModuleScene>("Module");
            await scene.CallBaseOnEnter();

            await Leave(Array.Empty<MainSceneBase>(), new[] { scene });

            CollectionAssert.AreEqual(new[] { "Module.OnLeave", "Module.OnUnload" }, Calls);
        });

        [UnityTest]
        public IEnumerator Leave_EndsWithTheApplication() => UniTask.ToCoroutine(async () =>
        {
            var main = await CreateEntered<MainScene>("Main");
            var module = await CreateEntered<ModuleScene>("Module");
            Calls.Clear();
            using var application = new CancellationTokenSource();
            Actions["Main.OnLeave"] = _ => UniTask.Never(CancellationToken.None);

            var leaving = Leave(new[] { main }, new[] { module }, application.Token);
            application.Cancel();

            // No error log: the scenes have not failed.
            await AssertCancelled(leaving);
            CollectionAssert.AreEqual(new[] { "Main.OnLeave" }, Calls);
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
            CancellationToken cancelToken = default)
        {
            return RebootSequence.Leave(mainScenes, moduleScenes, CreateContext(), TimeSpan.FromSeconds(30), cancelToken);
        }

        static ISceneTransitionContext CreateContext()
        {
            var sceneTransitionDiff = new SceneTransitionDiff(null, null, Array.Empty<MainSceneId>(), Array.Empty<ModuleSceneId>());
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

            public override UniTask SaveSceneState(CancellationToken cancelToken)
            {
                return Call(name, nameof(SaveSceneState), cancelToken);
            }

            public override UniTask OnUnload()
            {
                return Call(name, nameof(OnUnload));
            }

            protected override UniTask OnSetup()
            {
                return Call(name, nameof(OnSetup));
            }

            protected override UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                return Call(name, nameof(OnEnter), cancelToken);
            }

            protected override UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                return Call(name, nameof(OnLeave), cancelToken);
            }
        }

        class ModuleScene : ModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => ModuleId;

            public UniTask CallBaseOnEnter()
            {
                return base.OnEnter(CreateContext(), CancellationToken.None);
            }

            public override UniTask OnUnload()
            {
                return Call(name, nameof(OnUnload));
            }

            protected override UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                return Call(name, nameof(OnEnter), cancelToken);
            }

            protected override UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                return Call(name, nameof(OnLeave), cancelToken);
            }
        }
    }
}
