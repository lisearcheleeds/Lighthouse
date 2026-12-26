using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;
using SceneManager = Lighthouse.Scene.SceneManager;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// Runs whole transitions with the real classes, registered as in the setup guide.
    /// Only the scenes are built by code, and they write down every call in the order in which it ends.
    /// </summary>
    public class SceneTransitionTest
    {
        static readonly MainSceneId Title = new(1, "Title");
        static readonly MainSceneId Home = new(2, "Home");
        static readonly MainSceneId Shop = new(3, "Shop");
        static readonly MainSceneId Login = new(4, "Login");
        static readonly ModuleSceneId Background = new(1, "Background");
        static readonly ModuleSceneId Logo = new(2, "Logo");
        static readonly ModuleSceneId Header = new(3, "Header");
        static readonly ModuleSceneId Cart = new(4, "Cart");

        static readonly MainSceneId[] MainSceneIds = { Title, Home, Shop, Login };
        static readonly ModuleSceneId[] ModuleSceneIds = { Background, Logo, Header, Cart };

        static readonly SceneGroup[] Groups =
        {
            CreateGroup((Title, new[] { Background, Logo })),
            CreateGroup((Home, new[] { Background, Header }), (Shop, new[] { Background, Cart })),
            CreateGroup((Login, null))
        };

        static readonly List<string> Calls = new();
        static readonly Dictionary<string, Action> Actions = new();
        static ISceneTransitionContext enteredContext;

        ISceneCamera uiCamera;
        LifetimeScope productScope;
        RuntimeSceneApi sceneApi;
        ISceneManager sceneManager;

        [SetUp]
        public void SetUp()
        {
            Calls.Clear();
            Actions.Clear();
            enteredContext = null;

            sceneApi = new RuntimeSceneApi();
            foreach (var name in MainSceneIds.Select(id => id.Name))
            {
                sceneApi.Register(name, root => AddScene(root, typeof(MainScene)));
            }

            foreach (var name in ModuleSceneIds.Select(id => id.Name))
            {
                sceneApi.Register(name, root => AddScene(root, typeof(ModuleScene)));
            }

            uiCamera = AddCamera(new GameObject("UICamera"), SceneCameraType.CameraUI);
            productScope = LifetimeScope.Create(builder =>
            {
                builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.RegisterInstance<ISceneGroupProvider>(new SceneGroupProvider());
                builder.RegisterInstance<ICanvasSceneObject>(new CanvasSceneObject(uiCamera));
                builder.RegisterInstance<IInputBlocker>(new InputBlocker());
            });
            var container = productScope.Container;
            container.Resolve<IMainSceneManager>().SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productScope));
            container.Resolve<IModuleSceneManager>().SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productScope));
            sceneManager = container.Resolve<ISceneManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Actions.Clear();
            foreach (var root in GetRoots())
            {
                yield return UnitySceneManager.UnloadSceneAsync(root.scene);
            }

            if (productScope != null)
            {
                productScope.Dispose();
            }

            Object.Destroy(uiCamera.GetCamera().gameObject);
            sceneApi.Dispose();
        }

        [UnityTest]
        public IEnumerator FirstTransition_LoadsTheGroupAndShowsTheScene() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Home);

            AssertCalls(
                new[] { "Input", "Home" },
                "Input.Block",
                "Home.LoadSceneState",
                "Home.OnLoad",
                "Home.ResetInAnimation",
                "Home.OnSetup",
                "Home.OnEnter",
                "Home.ResetInAnimation",
                "Home.InAnimation",
                "Home.OnSceneTransitionFinished",
                "Input.UnBlock");
            AssertCalls(new[] { "Shop" }, "Shop.OnLoad");
            AssertScenes("Background Header Home", "Shop");
            Assert.AreEqual(Home, sceneManager.CurrentMainSceneId);
            Assert.IsFalse(sceneManager.IsTransition);
        });

        [UnityTest]
        public IEnumerator ExclusiveTransition_LeavesTheOldGroupBeforeItEntersTheNewOne() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Title);
            Calls.Clear();

            await TransitionTo(Home);

            AssertCalls(
                new[] { "Input", "Title", "Home" },
                "Input.Block",
                "Title.SaveSceneState",
                "Home.LoadSceneState",
                "Title.OutAnimation",
                "Title.OnLeave",
                "Home.OnLoad",
                "Home.ResetInAnimation",
                "Title.OnUnload",
                "Home.OnSetup",
                "Home.OnEnter",
                "Home.ResetInAnimation",
                "Home.InAnimation",
                "Home.OnSceneTransitionFinished",
                "Input.UnBlock");
            AssertCalls(new[] { "Logo" }, "Logo.OutAnimation", "Logo.OnLeave", "Logo.OnUnload");
            AssertCalls(
                new[] { "Header" },
                "Header.OnLoad",
                "Header.ResetInAnimation",
                "Header.OnSetup",
                "Header.OnEnter",
                "Header.ResetInAnimation",
                "Header.InAnimation",
                "Header.OnSceneTransitionFinished");
            AssertScenes("Background Header Home", "Shop");
        });

        [UnityTest]
        public IEnumerator CrossTransition_InAGroup_SwitchesLoadedScenes() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Home);
            Calls.Clear();

            await TransitionTo(Shop);

            AssertCalls(
                new[] { "Home", "Shop" },
                "Home.SaveSceneState",
                "Shop.LoadSceneState",
                "Shop.ResetInAnimation",
                "Shop.OnSetup",
                "Shop.OnEnter",
                "Shop.ResetInAnimation",
                "Shop.InAnimation",
                "Home.OutAnimation",
                "Home.OnLeave",
                "Shop.OnSceneTransitionFinished");
            AssertScenes("Background Cart Shop", "Home");
            Calls.Clear();

            await TransitionTo(Home);

            CollectionAssert.DoesNotContain(Calls, "Home.OnSetup");
            CollectionAssert.DoesNotContain(Calls, "Home.OnLoad");
            AssertScenes("Background Header Home", "Shop");
        });

        [UnityTest]
        public IEnumerator CrossTransition_ShowsBothScenesDuringTheAnimations() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Home);
            var activeScenes = string.Empty;
            Actions["Shop.InAnimation"] = () => activeScenes = GetNames(true);

            await TransitionTo(Shop);

            StringAssert.Contains("Home", activeScenes);
            StringAssert.Contains("Shop", activeScenes);
        });

        [UnityTest]
        public IEnumerator ModuleOfBothScenes_StaysAsItIs() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Title);
            var background = GetRoots().Single(r => r.name == Background.Name);
            var wasInactive = false;
            foreach (var hook in new[] { "OutAnimation", "OnLeave", "OnEnter", "InAnimation" })
            {
                Actions[$"Home.{hook}"] = Actions[$"Title.{hook}"] = () => wasInactive |= !background.activeInHierarchy;
            }

            await TransitionTo(Home);

            Assert.AreSame(background, GetRoots().Single(r => r.name == Background.Name));
            Assert.AreEqual(1, Calls.Count(c => c == "Background.OnSetup"));
            CollectionAssert.DoesNotContain(Calls, "Background.OnUnload");
            Assert.IsFalse(wasInactive);
        });

        [UnityTest]
        public IEnumerator BackScene_ReturnsWithTheSameTransitionData() => UniTask.ToCoroutine(async () =>
        {
            var title = new TransitionData(Title);
            await sceneManager.TransitionScene(title);
            await TransitionTo(Home);

            await sceneManager.BackScene();

            Assert.AreSame(title, enteredContext.TransitionData);
            Assert.AreEqual(TransitionDirectionType.Back, enteredContext.TransitionDirectionType);
            Assert.AreEqual(Title, sceneManager.CurrentMainSceneId);
            AssertScenes("Background Logo Title");
        });

        [UnityTest]
        public IEnumerator Redirect_FromLoadSceneState_LoadsOnlyTheOtherScene() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Title);
            Calls.Clear();
            Actions["Home.LoadSceneState"] = () => throw new LHSceneInterceptException(new TransitionData(Login));

            await TransitionTo(Home);

            AssertCalls(new[] { "Home" }, "Home.LoadSceneState");
            Assert.AreEqual(1, Calls.Count(c => c == "Title.OnLeave"));
            AssertScenes("Login");
            Assert.AreEqual(Login, sceneManager.CurrentMainSceneId);

            await sceneManager.BackScene();

            AssertScenes("Background Logo Title");
        });

        [UnityTest]
        public IEnumerator ExceptionInAScene_ReachesTheCallerAndFreesTheInput() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Title);
            Calls.Clear();
            Actions["Home.OnEnter"] = () => throw new InvalidOperationException("From the test");
            LogAssert.Expect(LogType.Error, new Regex("From the test"));

            var exception = await CatchException(TransitionTo(Home));

            Assert.AreEqual("From the test", exception?.Message);
            Assert.AreEqual("Input.UnBlock", Calls.Last());
            Assert.IsFalse(sceneManager.IsTransition);
            Assert.AreEqual(Title, sceneManager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator Dispose_DuringATransition_StopsItBeforeTheNextPhase() => UniTask.ToCoroutine(async () =>
        {
            await TransitionTo(Title);
            Calls.Clear();
            Actions["Title.OutAnimation"] = () => productScope.Dispose();

            var exception = await CatchException(TransitionTo(Home));

            Assert.IsInstanceOf<OperationCanceledException>(exception);
            AssertCalls(new[] { "Input", "Title" }, "Input.Block", "Title.SaveSceneState", "Title.OutAnimation", "Input.UnBlock");
            AssertScenes("Background Logo Title");
        });

        [UnityTest]
        public IEnumerator SceneScope_IsAChildOfTheProductScope() => UniTask.ToCoroutine(async () =>
        {
            ISceneManager mainSceneManager = null;
            ISceneManager moduleSceneManager = null;
            Actions["Title.OnSetup"] = () => mainSceneManager = GetScene<MainScene>(Title.Name).SceneManager;
            Actions["Logo.OnSetup"] = () => moduleSceneManager = GetScene<ModuleScene>(Logo.Name).SceneManager;

            await TransitionTo(Title);

            Assert.AreSame(sceneManager, mainSceneManager);
            Assert.AreSame(sceneManager, moduleSceneManager);
        });

        [UnityTest]
        public IEnumerator CameraStack_HasTheCamerasOfTheSceneOnScreen() => UniTask.ToCoroutine(async () =>
        {
            foreach (var name in new[] { Home.Name, Shop.Name })
            {
                sceneApi.Register(name, root =>
                {
                    AddCamera(AddChild(root), SceneCameraType.Camera2D);
                    AddCamera(AddChild(root), SceneCameraType.Camera3D);
                    AddScene(root, typeof(MainScene));
                });
            }

            await TransitionTo(Title);
            AssertCameraStack(uiCamera);

            await TransitionTo(Home);
            var home = GetCameras(Home.Name);
            AssertCameraStack(home[1], home[0], uiCamera);

            await TransitionTo(Shop);
            var shop = GetCameras(Shop.Name);
            AssertCameraStack(shop[1], shop[0], uiCamera);
            CollectionAssert.IsEmpty(GetCameraData(home[1]).cameraStack);

            // The camera of the scene before is destroyed now.
            await TransitionTo(Title);
            AssertCameraStack(uiCamera);
        });

        [UnityTest]
        public IEnumerator CanvasScenes_GetTheUICamera() => UniTask.ToCoroutine(async () =>
        {
            sceneApi.Register(Title.Name, root => AddCanvasScene(root, typeof(CanvasMainScene)));
            sceneApi.Register(Logo.Name, root => AddCanvasScene(root, typeof(CanvasModuleScene)));

            await TransitionTo(Title);

            foreach (var root in GetRoots().Where(r => r.name == Title.Name || r.name == Logo.Name))
            {
                var canvas = root.GetComponentInChildren<Canvas>();
                Assert.IsTrue(canvas.enabled, root.name);
                Assert.AreSame(uiCamera.GetCamera(), canvas.worldCamera, root.name);
                Assert.AreEqual(1f, root.GetComponent<CanvasGroup>().alpha, root.name);
            }
        });

        UniTask TransitionTo(MainSceneId mainSceneId)
        {
            return sceneManager.TransitionScene(new TransitionData(mainSceneId));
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

        static SceneGroup CreateGroup(params (MainSceneId mainSceneId, ModuleSceneId[] moduleSceneIds)[] scenes)
        {
            return new SceneGroup(scenes.ToDictionary(s => s.mainSceneId, s => s.moduleSceneIds));
        }

        static void AddScene(GameObject root, Type sceneType)
        {
            root.AddComponent(sceneType);
            root.AddComponent<SceneScope>();
        }

        static void AddCanvasScene(GameObject root, Type sceneType)
        {
            var canvas = AddChild(root).AddComponent<Canvas>();
            AddScene(root, sceneType);
            SetField(root.GetComponent<SceneCanvasInitializer>(), "sceneCanvasList", new[] { canvas });

            var scene = root.GetComponent(sceneType);
            SetField(scene, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetField(scene, "canvasInitializer", root.GetComponent<SceneCanvasInitializer>());
        }

        static ISceneCamera AddCamera(GameObject gameObject, SceneCameraType type)
        {
            var sceneCamera = gameObject.AddComponent<SceneCamera>();
            SetField(sceneCamera, "bindCamera", gameObject.GetComponent<Camera>());
            SetField(sceneCamera, "sceneCameraType", type);
            return sceneCamera;
        }

        static GameObject AddChild(GameObject root)
        {
            var child = new GameObject("Child");
            child.transform.SetParent(root.transform);
            return child;
        }

        // What a user sets in the Inspector.
        static void SetField(Component component, string fieldName, object value)
        {
            for (var type = component.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    field.SetValue(component, value);
                    return;
                }
            }

            Assert.Fail($"{component.GetType().Name} has no field {fieldName}.");
        }

        static IReadOnlyList<GameObject> GetRoots()
        {
            var names = MainSceneIds.Select(id => id.Name).Concat(ModuleSceneIds.Select(id => id.Name)).ToArray();
            return Enumerable.Range(0, UnitySceneManager.sceneCount)
                .Select(UnitySceneManager.GetSceneAt)
                .Where(scene => scene.isLoaded && names.Contains(scene.name))
                .Select(scene => scene.GetRootGameObjects().Single())
                .ToArray();
        }

        static T GetScene<T>(string sceneName)
        {
            return GetRoots().Single(r => r.name == sceneName).GetComponent<T>();
        }

        static ISceneCamera[] GetCameras(string sceneName)
        {
            return GetRoots().Single(r => r.name == sceneName).GetComponentsInChildren<ISceneCamera>(true);
        }

        static string GetNames(bool isActive)
        {
            return string.Join(" ", GetRoots().Where(r => r.activeInHierarchy == isActive).Select(r => r.name).OrderBy(name => name));
        }

        static void AssertScenes(string active, string inactive = "")
        {
            Assert.AreEqual(active, GetNames(true));
            Assert.AreEqual(inactive, GetNames(false));
        }

        static void AssertCalls(string[] names, params string[] expected)
        {
            CollectionAssert.AreEqual(expected, Calls.Where(c => names.Contains(c.Split('.')[0])), string.Join("\n", Calls));
        }

        static void AssertCameraStack(ISceneCamera baseCamera, params ISceneCamera[] overlayCameras)
        {
            Assert.AreEqual(CameraRenderType.Base, GetCameraData(baseCamera).renderType);
            CollectionAssert.AreEqual(overlayCameras.Select(c => c.GetCamera()), GetCameraData(baseCamera).cameraStack);
            foreach (var overlayCamera in overlayCameras)
            {
                Assert.AreEqual(CameraRenderType.Overlay, GetCameraData(overlayCamera).renderType);
            }
        }

        static UniversalAdditionalCameraData GetCameraData(ISceneCamera sceneCamera)
        {
            return sceneCamera.GetCamera().GetUniversalAdditionalCameraData();
        }

        static void RecordNow(string sceneName, string hook)
        {
            Calls.Add($"{sceneName}.{hook}");
            if (Actions.TryGetValue($"{sceneName}.{hook}", out var action))
            {
                action();
            }
        }

        static async UniTask Record(string sceneName, string hook)
        {
            // The calls are only in the right order when Lighthouse waits for each of them.
            await UniTask.Yield();
            RecordNow(sceneName, hook);
        }

        class TransitionData : TransitionDataBase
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

        class MainScene : MainSceneBase<TransitionData>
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
                enteredContext = context;
                return Record(name, nameof(OnEnter));
            }

            protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                await base.OnLeave(context, cancelToken);
                await Record(name, nameof(OnLeave));
            }

            protected override UniTask InAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(InAnimation));
            }

            protected override UniTask OutAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(OutAnimation));
            }
        }

        class ModuleScene : ModuleSceneBase
        {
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
                await base.OnEnter(context, cancelToken);
                await Record(name, nameof(OnEnter));
            }

            protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                await base.OnLeave(context, cancelToken);
                await Record(name, nameof(OnLeave));
            }

            protected override UniTask InAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(InAnimation));
            }

            protected override UniTask OutAnimation(ISceneTransitionContext context)
            {
                return Record(name, nameof(OutAnimation));
            }
        }

        class CanvasMainScene : CanvasMainSceneBase<TransitionData>
        {
            public override MainSceneId MainSceneId => MainSceneIds.Single(id => id.Name == name);
        }

        class CanvasModuleScene : CanvasModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => ModuleSceneIds.Single(id => id.Name == name);
        }

        class SceneScope : LifetimeScope
        {
            protected override void Configure(IContainerBuilder builder)
            {
                builder.RegisterComponent(GetComponent<SceneBase>());
            }
        }

        class SceneGroupProvider : ISceneGroupProvider
        {
            public SceneGroup GetSceneGroup(MainSceneId mainSceneId)
            {
                return Groups.FirstOrDefault(group => group.MainSceneIds.Contains(mainSceneId));
            }
        }

        class CanvasSceneObject : ICanvasSceneObject
        {
            public ISceneCamera UICamera { get; }

            public EventSystem UIEventSystem => null;

            public CanvasSceneObject(ISceneCamera uiCamera)
            {
                UICamera = uiCamera;
            }
        }

        class InputBlocker : IInputBlocker
        {
            public IDisposable Block<T>(bool isSystemLayer = false)
            {
                RecordNow("Input", nameof(Block));
                return null;
            }

            public void UnBlock<T>(bool isSystemLayer = false)
            {
                RecordNow("Input", nameof(UnBlock));
            }
        }
    }
}
