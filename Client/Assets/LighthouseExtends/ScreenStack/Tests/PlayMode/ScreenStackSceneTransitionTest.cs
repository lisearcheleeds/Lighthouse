using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using Lighthouse.Scene.SceneTransitionPhase;
using Lighthouse.Tests.PlayMode;
using LighthouseExtends.UIComponent.RaycastTargetObject;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace LighthouseExtends.ScreenStack.Tests.PlayMode
{
    /// <summary>
    /// Runs whole transitions while dialogs are open, and while the next scene opens one in its OnEnter.
    /// </summary>
    public class ScreenStackSceneTransitionTest : SceneTransitionTestBase
    {
        const string Message = "From the test";

        static readonly MainSceneId Home = new(1, "Home");
        static readonly MainSceneId Shop = new(2, "Shop");

        // The only scene without dialogs. The module scene is unloaded there.
        static readonly MainSceneId Login = new(3, "Login");
        static readonly ModuleSceneId ScreenStack = new(1, "ScreenStack");

        static readonly MainSceneId[] MainSceneIds = { Home, Shop, Login };

        static readonly List<string> Calls = new();
        static string dialogOfNextScene;
        static Action onSetupOfNextScene;
        static Exception exceptionOfNextScene;
        static string dialogThatNeverEnds;
        static string dialogThatCancels;

        SceneGroup[] groups;
        InputBlocker inputBlocker;
        IScreenStackModule screenStackModule;
        IApplicationLauncher launcher;

        [SetUp]
        public void SetUp()
        {
            Calls.Clear();
            dialogOfNextScene = null;
            onSetupOfNextScene = null;
            exceptionOfNextScene = null;
            dialogThatNeverEnds = null;
            dialogThatCancels = null;
            groups = CreateGroups(true);
            screenStackModule = productScope.Container.Resolve<IScreenStackModule>();
            launcher = productScope.Container.Resolve<IApplicationLauncher>();
            sceneApi.RegisterLauncher("Launcher", _ => { });
            sceneApi.Register(ScreenStack.Name, AddScreenStackScene);
            foreach (var mainSceneId in MainSceneIds)
            {
                sceneApi.Register(mainSceneId.Name, root => AddScene(root, typeof(MainScene)));
            }
        }

        [UnityTest]
        public IEnumerator FirstTransition_ShowsTheDialogOfTheScene([Values(TransitionType.Exclusive, TransitionType.Cross)] TransitionType transitionType) => UniTask.ToCoroutine(async () =>
        {
            dialogOfNextScene = "A";
            await sceneManager.TransitionScene(new TransitionData(Home), transitionType);

            await AssertDialogs("| A");
        });

        [UnityTest]
        public IEnumerator ForwardAndBack_ShowTheDialogsOfTheScene(
            [Values("Home Shop", "Login Home", "Home Login")] string scenes,
            [Values] bool isSameGroup,
            [Values(TransitionType.Exclusive, TransitionType.Cross)] TransitionType transitionType,
            [Values] bool isOpenOnLeave,
            [Values] bool opensInOnEnter) => UniTask.ToCoroutine(async () =>
        {
            var from = MainSceneIds.Single(id => id.Name == scenes.Split(' ')[0]);
            var to = MainSceneIds.Single(id => id.Name == scenes.Split(' ')[1]);
            groups = CreateGroups(isSameGroup);
            await sceneManager.TransitionScene(new TransitionData(from));
            if (isOpenOnLeave && from != Login)
            {
                await screenStackModule.Open(new DialogData("A"));
            }

            dialogOfNextScene = opensInOnEnter ? "B" : null;
            await sceneManager.TransitionScene(new TransitionData(to), transitionType);

            await AssertDialogs(opensInOnEnter && to != Login ? "| B" : "");
            if (isOpenOnLeave && to != Login)
            {
                await screenStackModule.Open(new DialogData("C"));
            }

            dialogOfNextScene = opensInOnEnter ? "D" : null;
            await sceneManager.BackScene(transitionType);

            // The save is lost when the module scene was unloaded in between.
            var isRestored = isOpenOnLeave && scenes == "Home Shop";
            var isOpened = opensInOnEnter && from != Login;
            await AssertDialogs(isRestored && isOpened ? "(A) | D" : isRestored ? "| A" : isOpened ? "| D" : "");
            if (isRestored && !isOpened)
            {
                Assert.Less(Calls.LastIndexOf("Home.OnEnter"), Calls.LastIndexOf("A.OnEnter"));
            }

            await screenStackModule.Close();
            await screenStackModule.Close();
            await AssertDialogs("");
            AssertAllDialogsAreClosed();
            await UniTask.DelayFrame(2);
            Assert.AreEqual(0, inputBlocker.Count);
        });

        [UnityTest]
        public IEnumerator ExclusiveTransition_ClosesTheDialogsBeforeTheNextSceneIsEntered() => UniTask.ToCoroutine(async () =>
        {
            await OpenAndTransition(TransitionType.Exclusive);

            AssertCalls("Home.OutAnimation", "A.PlayOutAnimation", "A.OnLeave", "A.Dispose", "Shop.OnEnter", "Shop.InAnimation");
            await screenStackModule.Open(new DialogData("B"));
            Calls.Clear();

            await sceneManager.BackScene(TransitionType.Exclusive);

            // The restored one is there without an animation.
            AssertCalls(
                "Shop.OutAnimation", "B.PlayOutAnimation", "B.OnLeave", "B.Dispose",
                "Home.OnEnter", "A.OnInitialize", "A.OnEnter", "Home.InAnimation");
        });

        [UnityTest]
        public IEnumerator CrossTransition_AnimatesTheDialogsWithTheScenes() => UniTask.ToCoroutine(async () =>
        {
            await OpenAndTransition(TransitionType.Cross);

            AssertOrder("Shop.OnEnter", "A.PlayOutAnimation", "A.Dispose");
            AssertOrder("Shop.InAnimation", "A.Dispose");
            await screenStackModule.Open(new DialogData("B"));
            Calls.Clear();

            await sceneManager.BackScene(TransitionType.Cross);

            AssertOrder("Home.OnEnter", "B.PlayOutAnimation", "B.Dispose", "A.OnInitialize", "A.PlayInAnimation");
            AssertOrder("Home.InAnimation", "B.Dispose");
        });

        // For example a message about a lost connection. So the input layer of the scene can be pushed after the one of the dialog.
        [UnityTest]
        public IEnumerator DialogOpenedBeforeTheNextSceneIsEntered_Stays([Values(TransitionType.Exclusive, TransitionType.Cross)] TransitionType transitionType) => UniTask.ToCoroutine(async () =>
        {
            await sceneManager.TransitionScene(new TransitionData(Home));
            onSetupOfNextScene = () => screenStackModule.Open(new DialogData("A")).Forget();

            await sceneManager.TransitionScene(new TransitionData(Shop), transitionType);

            AssertOrder("A.OnEnter", "Shop.OnEnter");
            await AssertDialogs("| A");
        });

        [UnityTest]
        public IEnumerator TransitionThatFailed_CanBeRepeated([Values(TransitionType.Exclusive, TransitionType.Cross)] TransitionType transitionType) => UniTask.ToCoroutine(async () =>
        {
            await sceneManager.TransitionScene(new TransitionData(Home));
            await screenStackModule.Open(new DialogData("A"));
            exceptionOfNextScene = new InvalidOperationException(Message);
            LogAssert.Expect(LogType.Error, new Regex(Message));
            try
            {
                await sceneManager.TransitionScene(new TransitionData(Shop), transitionType);
                Assert.Fail("The exception is lost.");
            }
            catch (InvalidOperationException e)
            {
                Assert.AreEqual(Message, e.Message);
            }

            await sceneManager.TransitionScene(new TransitionData(Shop), transitionType);
            await AssertDialogs("");

            await sceneManager.BackScene(transitionType);
            await AssertDialogs("| A");
        });

        // For example because its content is out of date.
        [UnityTest]
        public IEnumerator RestoredDialogThatCancels_DoesNotEndTheTransition([Values(TransitionType.Exclusive, TransitionType.Cross)] TransitionType transitionType) => UniTask.ToCoroutine(async () =>
        {
            await OpenAndTransition(transitionType);
            Calls.Clear();
            dialogThatCancels = "A";

            await sceneManager.BackScene(transitionType);

            Assert.AreEqual(Home, sceneManager.CurrentMainSceneId);
            CollectionAssert.Contains(Calls, "Home.InAnimation");
            AssertAllDialogsAreClosed();
            await AssertDialogs("");

            await sceneManager.TransitionScene(new TransitionData(Shop), transitionType);
            Assert.AreEqual(Shop, sceneManager.CurrentMainSceneId);
        });

        [UnityTest]
        public IEnumerator Reboot_EndsTheOpenDialogs([Values] bool hasDialogThatNeverEnds) => UniTask.ToCoroutine(async () =>
        {
            await launcher.Launch();
            await screenStackModule.Open(new DialogData("A"));
            if (hasDialogThatNeverEnds)
            {
                dialogThatNeverEnds = "B";
                screenStackModule.Open(new DialogData("B")).Forget();
                await UniTask.WaitUntil(() => Calls.Contains("B.OnEnter"));
            }

            await launcher.Reboot();

            await AssertStartedAgain();
        });

        // The module scene has not been entered then, but the dialog has.
        [UnityTest]
        public IEnumerator Reboot_AfterAFailedOnEnter_EndsTheDialogThatItHasOpened() => UniTask.ToCoroutine(async () =>
        {
            dialogOfNextScene = "A";
            exceptionOfNextScene = new InvalidOperationException(Message);
            LogAssert.Expect(LogType.Error, new Regex(Message));
            try
            {
                await launcher.Launch();
                Assert.Fail("The exception is lost.");
            }
            catch (InvalidOperationException e)
            {
                Assert.AreEqual(Message, e.Message);
            }

            CollectionAssert.Contains(Calls, "A.OnEnter");
            dialogOfNextScene = null;

            await launcher.Reboot();

            await AssertStartedAgain();
        });

        async UniTask AssertStartedAgain()
        {
            AssertAllDialogsAreClosed();
            Assert.AreEqual(0, inputBlocker.Count);
            await AssertDialogs("");

            await screenStackModule.Open(new DialogData("C"));
            await AssertDialogs("| C");
        }

        // From Home, where A is open, to Shop.
        async UniTask OpenAndTransition(TransitionType transitionType)
        {
            await sceneManager.TransitionScene(new TransitionData(Home));
            await screenStackModule.Open(new DialogData("A"));
            Calls.Clear();
            await sceneManager.TransitionScene(new TransitionData(Shop), transitionType);
        }

        protected override SceneGroup GetSceneGroup(MainSceneId mainSceneId)
        {
            return groups.Single(group => group.MainSceneIds.Contains(mainSceneId));
        }

        protected override void Configure(IContainerBuilder builder)
        {
            inputBlocker = new InputBlocker();
            builder.RegisterInstance<IInputBlocker>(inputBlocker);
            builder.Register<ScreenStackModuleProxy>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterInstance<ISceneTransitionSequenceProvider>(new SequenceProvider());
            builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterInstance<IApplicationLaunchProcess>(new LaunchProcess());
        }

        static SceneGroup[] CreateGroups(bool isOneGroup)
        {
            var map = MainSceneIds.ToDictionary(id => id, id => id == Login ? Array.Empty<ModuleSceneId>() : new[] { ScreenStack });
            return isOneGroup
                ? new[] { new SceneGroup(map) }
                : map.Select(pair => new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]> { [pair.Key] = pair.Value })).ToArray();
        }

        static void AddScreenStackScene(GameObject root)
        {
            var canvas = AddChild(root, "Canvas", typeof(Canvas)).GetComponent<Canvas>();
            var systemCanvas = AddChild(root, "SystemCanvas", typeof(Canvas)).GetComponent<Canvas>();
            var background = AddChild(root, "|", typeof(LHRaycastTargetObject), typeof(ScreenStackBackgroundInputBlocker));
            SetField(background.GetComponent<ScreenStackBackgroundInputBlocker>(), "raycastTargetObject", background.GetComponent<LHRaycastTargetObject>());

            var scene = root.AddComponent<ScreenStackModuleScene>();
            SetField(scene, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetField(scene, "canvasInitializer", root.GetComponent<SceneCanvasInitializer>());
            SetField(root.GetComponent<SceneCanvasInitializer>(), "sceneCanvasList", new[] { canvas, systemCanvas });

            var canvasController = root.AddComponent<ScreenStackCanvasController>();
            SetField(canvasController, "defaultLayerCanvas", canvas);
            SetField(canvasController, "systemLayerCanvas", systemCanvas);

            var scope = root.AddComponent<ScreenStackScope>();
            SetField(scope, "screenStackModuleSceneBase", scene);
            SetField(scope, "screenStackCanvasController", canvasController);
        }

        // The dialogs from the bottom to the top. A hidden one is in brackets, and "|" is the input block.
        async UniTask AssertDialogs(string expected)
        {
            // Destroyed dialogs are gone in the next frame.
            await UniTask.NextFrame();
            var root = sceneApi.GetRoots().SingleOrDefault(r => r.name == ScreenStack.Name);
            if (root == null)
            {
                Assert.AreEqual(expected, "");
                return;
            }

            var canvas = root.GetComponentInChildren<Canvas>();
            var children = canvas.transform.Cast<Transform>().Where(child => child.gameObject.activeSelf);
            Assert.AreEqual(expected, string.Join(" ", children.Select(child => child.TryGetComponent<Dialog>(out var dialog) && !dialog.IsShown ? $"({child.name})" : child.name)));

            Assert.IsTrue(canvas.isActiveAndEnabled);
            Assert.AreSame(uiCamera.GetCamera(), canvas.worldCamera);
            Assert.AreEqual(1f, root.GetComponent<CanvasGroup>().alpha);
        }

        static void AssertCalls(params string[] expected)
        {
            CollectionAssert.AreEqual(expected, Calls, string.Join(", ", Calls));
        }

        static void AssertOrder(params string[] expected)
        {
            CollectionAssert.AreEqual(expected, Calls.Where(expected.Contains), string.Join(", ", Calls));
        }

        static void AssertAllDialogsAreClosed()
        {
            foreach (var name in Calls.Where(call => call.EndsWith(".OnInitialize")).Select(call => call.Split('.')[0]).Distinct())
            {
                Assert.AreEqual(Calls.Count(call => call == $"{name}.OnEnter"), Calls.Count(call => call == $"{name}.OnLeave"), name);
                Assert.AreEqual(Calls.Count(call => call == $"{name}.OnInitialize"), Calls.Count(call => call == $"{name}.Dispose"), name);
            }
        }

        class TransitionData : TransitionDataBase
        {
            public override MainSceneId MainSceneId { get; }

            public TransitionData(MainSceneId mainSceneId)
            {
                MainSceneId = mainSceneId;
            }
        }

        class MainScene : MainSceneBase<TransitionData>
        {
            public override MainSceneId MainSceneId => MainSceneIds.Single(id => id.Name == name);

            [Inject]
            public IScreenStackModule ScreenStackModule { get; private set; }

            protected override UniTask OnSetup()
            {
                onSetupOfNextScene?.Invoke();
                return base.OnSetup();
            }

            protected override async UniTask OnEnter(TransitionData transitionData, ISceneTransitionContext context, CancellationToken cancelToken)
            {
                if (dialogOfNextScene != null)
                {
                    await ScreenStackModule.Open(new DialogData(dialogOfNextScene));
                }

                if (exceptionOfNextScene != null)
                {
                    var exception = exceptionOfNextScene;
                    exceptionOfNextScene = null;
                    throw exception;
                }

                // Long enough to see what else happens before this scene is entered.
                await UniTask.DelayFrame(5, cancellationToken: cancelToken);
                Calls.Add($"{name}.{nameof(OnEnter)}");
            }

            protected override async UniTask InAnimation(ISceneTransitionContext context)
            {
                await UniTask.Yield();
                Calls.Add($"{name}.{nameof(InAnimation)}");
            }

            protected override async UniTask OutAnimation(ISceneTransitionContext context)
            {
                await UniTask.Yield();
                Calls.Add($"{name}.{nameof(OutAnimation)}");
            }
        }

        class ScreenStackModuleScene : ScreenStackModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => ScreenStack;
        }

        class ScreenStackScope : ScreenStackLifetimeScopeBase
        {
            protected override void Configure(IContainerBuilder builder)
            {
                base.Configure(builder);
                builder.Register<DialogFactory>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.RegisterComponent(GetComponentInChildren<ScreenStackBackgroundInputBlocker>(true)).AsImplementedInterfaces();
            }
        }

        class DialogFactory : IScreenStackEntityFactory
        {
            public async UniTask<ScreenStackEntity> CreateAsync(IScreenStackData data, CancellationToken ct)
            {
                await UniTask.Yield(ct);
                return new ScreenStackEntity(new GameObject(data.ToString()).AddComponent<Dialog>(), data);
            }
        }

        class DialogData : IScreenStackData
        {
            readonly string name;

            public bool IsSystem => false;
            public bool IsOverlayOpen => false;

            public DialogData(string name)
            {
                this.name = name;
            }

            public override string ToString()
            {
                return name;
            }
        }

        class Dialog : ScreenStackBase
        {
            public bool IsShown { get; private set; }

            public override UniTask OnInitialize()
            {
                return Record(nameof(OnInitialize));
            }

            public override async UniTask OnEnter(bool isResume)
            {
                await Record(nameof(OnEnter));
                if (name == dialogThatCancels)
                {
                    throw new OperationCanceledException();
                }
            }

            public override UniTask OnLeave()
            {
                return Record(nameof(OnLeave));
            }

            public override void ResetInAnimation()
            {
                IsShown = false;
            }

            public override async UniTask PlayInAnimation()
            {
                await Record(nameof(PlayInAnimation));
                IsShown = true;
                if (name == dialogThatNeverEnds)
                {
                    await UniTask.Never(CancellationToken.None);
                }
            }

            public override void EndInAnimation()
            {
                IsShown = true;
            }

            public override async UniTask PlayOutAnimation()
            {
                await Record(nameof(PlayOutAnimation));
                IsShown = false;
            }

            public override void EndOutAnimation()
            {
                IsShown = false;
            }

            public override void Dispose()
            {
                Calls.Add($"{name}.{nameof(Dispose)}");
                base.Dispose();
            }

            // Animations do not run while the module scene is switched off.
            async UniTask Record(string hook)
            {
                await UniTask.Yield();
                Assert.IsTrue(isActiveAndEnabled, $"{name}.{hook}");
                Calls.Add($"{name}.{hook}");
            }
        }

        class LaunchProcess : IApplicationLaunchProcess
        {
            public UniTask OnFirstLaunch(CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask OnLaunch(CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public UniTask OnPreReboot(CancellationToken cancellationToken)
            {
                return UniTask.CompletedTask;
            }

            public TransitionDataBase GetEntryTransitionData()
            {
                return new TransitionData(Home);
            }
        }

        // Freeing the memory after every transition would take most of the time of these tests.
        class SequenceProvider : ISceneTransitionSequenceProvider
        {
            static readonly ISceneTransitionSequenceProvider Default = new DefaultSceneTransitionSequenceProvider();

            public ISceneTransitionPhase[] ExclusiveSequence { get; } = Default.ExclusiveSequence.Where(phase => phase is not CleanupPhase).ToArray();

            public ISceneTransitionPhase[] CrossSequence => Default.CrossSequence;
        }

        class InputBlocker : IInputBlocker
        {
            public int Count { get; private set; }

            public IDisposable Block<T>(bool isSystemLayer = false)
            {
                Count++;
                return null;
            }

            public void UnBlock<T>(bool isSystemLayer = false)
            {
                Count--;
            }
        }
    }
}
