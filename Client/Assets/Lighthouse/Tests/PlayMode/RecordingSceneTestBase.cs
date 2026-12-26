using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using VContainer;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// For tests with whole transitions. The scenes write down every call in the order in which it ends.
    /// </summary>
    public abstract class RecordingSceneTestBase : SceneTransitionTestBase
    {
        protected static readonly MainSceneId Title = new(1, "Title");
        protected static readonly MainSceneId Home = new(2, "Home");
        protected static readonly MainSceneId Shop = new(3, "Shop");
        protected static readonly MainSceneId Login = new(4, "Login");
        protected static readonly ModuleSceneId Background = new(1, "Background");
        protected static readonly ModuleSceneId Logo = new(2, "Logo");
        protected static readonly ModuleSceneId Header = new(3, "Header");
        protected static readonly ModuleSceneId Cart = new(4, "Cart");

        protected static readonly MainSceneId[] MainSceneIds = { Title, Home, Shop, Login };
        protected static readonly ModuleSceneId[] ModuleSceneIds = { Background, Logo, Header, Cart };

        static readonly SceneGroup[] Groups =
        {
            CreateGroup((Title, new[] { Background, Logo })),
            CreateGroup((Home, new[] { Background, Header }), (Shop, new[] { Background, Cart })),
            CreateGroup((Login, null))
        };

        // "Scene.Call"
        protected static readonly List<string> Calls = new();
        protected static readonly List<string> CallsOnAnotherThread = new();
        protected static readonly List<string> CallsWithFreeInput = new();

        // What a test does in a call.
        protected static readonly Dictionary<string, Action> Actions = new();

        // What a test waits for at the end of every call that is awaited.
        protected static Func<string, UniTask> AfterCall { get; set; }

        // The context of the last OnEnter and the last OnLeave of every scene.
        protected static readonly Dictionary<string, ISceneTransitionContext> Contexts = new();

        protected static int InputBlockCount { get; private set; }

        [SetUp]
        public void SetUpScenes()
        {
            ClearCalls();
            Contexts.Clear();
            InputBlockCount = 0;

            foreach (var name in MainSceneIds.Select(id => id.Name))
            {
                sceneApi.Register(name, root => AddScene(root, typeof(MainScene)));
            }

            foreach (var name in ModuleSceneIds.Select(id => id.Name))
            {
                sceneApi.Register(name, root => AddScene(root, typeof(ModuleScene)));
            }
        }

        [TearDown]
        public void TearDownScenes()
        {
            Actions.Clear();
            AfterCall = null;
        }

        protected override SceneGroup GetSceneGroup(MainSceneId mainSceneId)
        {
            return Groups.FirstOrDefault(group => group.MainSceneIds.Contains(mainSceneId));
        }

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance<IInputBlocker>(new InputBlocker());
        }

        protected static void ClearCalls()
        {
            Calls.Clear();
            CallsOnAnotherThread.Clear();
            CallsWithFreeInput.Clear();
        }

        protected UniTask TransitionTo(MainSceneId mainSceneId)
        {
            return sceneManager.TransitionScene(new TransitionData(mainSceneId));
        }

        protected static async UniTask<Exception> CatchException(UniTask task)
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

        protected T GetScene<T>(string sceneName)
        {
            return sceneApi.GetRoots().Single(r => r.name == sceneName).GetComponent<T>();
        }

        protected ISceneCamera[] GetCameras(string sceneName)
        {
            return sceneApi.GetRoots().Single(r => r.name == sceneName).GetComponentsInChildren<ISceneCamera>(true);
        }

        protected static UniversalAdditionalCameraData GetCameraData(ISceneCamera sceneCamera)
        {
            return sceneCamera.GetCamera().GetUniversalAdditionalCameraData();
        }

        protected string GetNames(bool isActive)
        {
            return string.Join(" ", sceneApi.GetRoots().Where(r => r.activeInHierarchy == isActive).Select(r => r.name).OrderBy(name => name));
        }

        protected void AssertScenes(string active, string inactive = "")
        {
            Assert.AreEqual(active, GetNames(true));
            Assert.AreEqual(inactive, GetNames(false));
        }

        protected static void AssertCalls(string[] names, params string[] expected)
        {
            CollectionAssert.AreEqual(expected, Calls.Where(c => names.Contains(c.Split('.')[0])), string.Join("\n", Calls));
        }

        protected static void RecordNow(string sceneName, string hook)
        {
            var call = $"{sceneName}.{hook}";
            CheckThread(call);
            Calls.Add(call);
            if (InputBlockCount == 0 && sceneName != "Input")
            {
                CallsWithFreeInput.Add(call);
            }

            if (Actions.TryGetValue(call, out var action))
            {
                action();
            }
        }

        protected static async UniTask Record(string sceneName, string hook)
        {
            var call = $"{sceneName}.{hook}";
            CheckThread(call);

            // The calls are only in the right order when Lighthouse waits for each of them.
            await UniTask.Yield();
            RecordNow(sceneName, hook);

            if (AfterCall != null)
            {
                await AfterCall(call);
            }
        }

        static void CheckThread(string call)
        {
            if (!PlayerLoopHelper.IsMainThread)
            {
                CallsOnAnotherThread.Add(call);
            }
        }

        static SceneGroup CreateGroup(params (MainSceneId mainSceneId, ModuleSceneId[] moduleSceneIds)[] scenes)
        {
            return new SceneGroup(scenes.ToDictionary(s => s.mainSceneId, s => s.moduleSceneIds));
        }

        protected class TransitionData : TransitionDataBase
        {
            public override MainSceneId MainSceneId { get; }

            public TransitionData(MainSceneId mainSceneId)
            {
                MainSceneId = mainSceneId;
            }

            public override UniTask LoadSceneState(TransitionDirectionType transitionDirectionType, CancellationToken cancelToken)
            {
                return Record(MainSceneId.Name, nameof(LoadSceneState));
            }
        }

        protected class MainScene : MainSceneBase<TransitionData>
        {
            public override MainSceneId MainSceneId => MainSceneIds.Single(id => id.Name == name);

            [Inject]
            public ISceneManager SceneManager { get; private set; }

            public override ISceneCamera[] GetSceneCameraList()
            {
                return GetComponentsInChildren<ISceneCamera>(true);
            }

            public override async UniTask OnLoad()
            {
                await base.OnLoad();
                await Record(name, nameof(OnLoad));
            }

            public override UniTask OnUnload()
            {
                return Record(name, nameof(OnUnload));
            }

            public override UniTask SaveSceneState(CancellationToken cancelToken)
            {
                return Record(name, nameof(SaveSceneState));
            }

            public override void ResetInAnimation(ISceneTransitionContext context)
            {
                RecordNow(name, nameof(ResetInAnimation));
            }

            public override void OnSceneTransitionFinished(SceneTransitionDiff sceneTransitionDiff)
            {
                RecordNow(name, nameof(OnSceneTransitionFinished));
            }

            protected override UniTask OnSetup()
            {
                return Record(name, nameof(OnSetup));
            }

            protected override UniTask OnEnter(TransitionData transitionData, ISceneTransitionContext context, CancellationToken cancelToken)
            {
                Contexts[$"{name}.{nameof(OnEnter)}"] = context;
                return Record(name, nameof(OnEnter));
            }

            protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                Contexts[$"{name}.{nameof(OnLeave)}"] = context;
                await base.OnLeave(context, cancelToken);
                await Record(name, nameof(OnLeave));
            }

            protected override UniTask InAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(InAnimation));
            }

            protected override void OnCompleteInAnimation(ISceneTransitionContext context)
            {
                CheckThread(nameof(OnCompleteInAnimation));
            }

            protected override UniTask OutAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(OutAnimation));
            }

            protected override void OnCompleteOutAnimation(ISceneTransitionContext context)
            {
                CheckThread(nameof(OnCompleteOutAnimation));
            }
        }

        protected class ModuleScene : ModuleSceneBase
        {
            // The name of an OnLeave after which the scene stays for the next main scene.
            public const string OnLeaveToStay = nameof(OnLeaveToStay);

            public override ModuleSceneId ModuleSceneId => ModuleSceneIds.Single(id => id.Name == name);

            [Inject]
            public ISceneManager SceneManager { get; private set; }

            public override async UniTask OnLoad()
            {
                await base.OnLoad();
                await Record(name, nameof(OnLoad));
            }

            public override UniTask OnUnload()
            {
                return Record(name, nameof(OnUnload));
            }

            public override void ResetInAnimation(ISceneTransitionContext context)
            {
                RecordNow(name, nameof(ResetInAnimation));
            }

            public override void OnSceneTransitionFinished(SceneTransitionDiff sceneTransitionDiff)
            {
                RecordNow(name, nameof(OnSceneTransitionFinished));
            }

            protected override UniTask OnSetup()
            {
                return Record(name, nameof(OnSetup));
            }

            protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                Contexts[$"{name}.{nameof(OnEnter)}"] = context;
                await base.OnEnter(context, cancelToken);
                await Record(name, nameof(OnEnter));
            }

            protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                Contexts[$"{name}.{nameof(OnLeave)}"] = context;
                await base.OnLeave(context, cancelToken);
                await Record(name, context.SceneTransitionDiff.DeactivateSceneModuleIds.Contains(ModuleSceneId) ? nameof(OnLeave) : OnLeaveToStay);
            }

            protected override UniTask InAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(InAnimation));
            }

            protected override void OnCompleteInAnimation(ISceneTransitionContext context)
            {
                CheckThread(nameof(OnCompleteInAnimation));
            }

            protected override UniTask OutAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(OutAnimation));
            }

            protected override void OnCompleteOutAnimation(ISceneTransitionContext context)
            {
                CheckThread(nameof(OnCompleteOutAnimation));
            }
        }

        class InputBlocker : IInputBlocker
        {
            public IDisposable Block<T>(bool isSystemLayer = false)
            {
                InputBlockCount++;
                RecordNow("Input", nameof(Block));
                return null;
            }

            public void UnBlock<T>(bool isSystemLayer = false)
            {
                InputBlockCount--;
                RecordNow("Input", nameof(UnBlock));
            }
        }
    }
}
