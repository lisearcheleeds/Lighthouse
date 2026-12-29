using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace Lighthouse.Tests.PlayMode
{
    public class SceneTransitionTest : RecordingSceneTestBase
    {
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
            var background = sceneApi.GetRoots().Single(r => r.name == Background.Name);
            var wasInactive = false;
            foreach (var hook in new[] { "OutAnimation", "OnLeave", "OnEnter", "InAnimation" })
            {
                Actions[$"Home.{hook}"] = Actions[$"Title.{hook}"] = () => wasInactive |= !background.activeInHierarchy;
            }

            await TransitionTo(Home);

            Assert.AreSame(background, sceneApi.GetRoots().Single(r => r.name == Background.Name));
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

            var context = Contexts["Title.OnEnter"];
            Assert.AreSame(title, context.TransitionData);
            Assert.AreEqual(TransitionDirectionType.Back, context.TransitionDirectionType);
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

        // Unity activates a scene as soon as it is loaded, also while the other scenes of the group are not ready yet.
        [UnityTest]
        public IEnumerator LoadedScenes_AreHiddenBeforeTheyAreRendered() => UniTask.ToCoroutine(async () =>
        {
            foreach (var mainSceneId in new[] { Home, Shop, Title })
            {
                var transition = TransitionTo(mainSceneId).Preserve();
                var flashes = new List<string>();
                do
                {
                    // After all scripts of the frame, before the rendering.
                    await UniTask.Yield(PlayerLoopTiming.LastPreLateUpdate);
                    flashes.AddRange(GetNames(true).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(name => !Calls.Contains($"{name}.OnSetup")));
                }
                while (!transition.Status.IsCompleted());

                await transition;
                CollectionAssert.IsEmpty(flashes, mainSceneId.Name);
            }
        });

        [UnityTest]
        public IEnumerator CanvasScenes_GetTheUICamera() => UniTask.ToCoroutine(async () =>
        {
            sceneApi.Register(Title.Name, root => AddCanvasScene(root, typeof(CanvasMainScene)));
            sceneApi.Register(Logo.Name, root => AddCanvasScene(root, typeof(CanvasModuleScene)));

            await TransitionTo(Title);

            foreach (var root in sceneApi.GetRoots().Where(r => r.name == Title.Name || r.name == Logo.Name))
            {
                var canvas = root.GetComponentInChildren<Canvas>();
                Assert.IsTrue(canvas.enabled, root.name);
                Assert.AreSame(uiCamera.GetCamera(), canvas.worldCamera, root.name);
                Assert.AreEqual(1f, root.GetComponent<CanvasGroup>().alpha, root.name);
            }
        });

        static void AddCanvasScene(GameObject root, Type sceneType)
        {
            var canvas = AddChild(root).AddComponent<Canvas>();
            AddScene(root, sceneType);
            SetField(root.GetComponent<SceneCanvasInitializer>(), "sceneCanvasList", new[] { canvas });

            var scene = root.GetComponent(sceneType);
            SetField(scene, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetField(scene, "canvasInitializer", root.GetComponent<SceneCanvasInitializer>());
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

        class CanvasMainScene : CanvasMainSceneBase<TransitionData>
        {
            public override MainSceneId MainSceneId => MainSceneIds.Single(id => id.Name == name);
        }

        class CanvasModuleScene : CanvasModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => ModuleSceneIds.Single(id => id.Name == name);
        }
    }
}
