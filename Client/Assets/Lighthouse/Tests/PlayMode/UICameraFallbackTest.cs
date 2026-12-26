using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// In batch mode, Unity does not render the frames by itself. So most of these tests raise the events of the render pipeline,
    /// and look at the cameras between them, as URP does.
    /// </summary>
    public class UICameraFallbackTest : RecordingSceneTestBase
    {
        readonly List<Object> objects = new();

        Camera camera;
        UniversalAdditionalCameraData cameraData;
        UICameraFallback fallback;
        List<Camera> camerasOfTheFrame;
        string[] statesBeforeTheFrame;

        [SetUp]
        public void SetUpUICamera()
        {
            camera = uiCamera.GetCamera();
            cameraData = GetCameraData(uiCamera);
            fallback = camera.gameObject.AddComponent<UICameraFallback>();

            // As after a scene with a camera of its own. A new Camera has the other values.
            uiCamera.SetupCamera(CameraRenderType.Overlay, 2);
            Assert.AreEqual(CameraClearFlags.Skybox, camera.clearFlags);
            Assert.AreNotEqual(Color.black, camera.backgroundColor);
        }

        [TearDown]
        public void TearDownCameras()
        {
            camera.targetTexture = null;
            foreach (var x in objects)
            {
                Object.DestroyImmediate(x);
            }

            objects.Clear();
        }

        [Test]
        public void WithoutAnotherCamera_ItIsRenderedAlone()
        {
            RenderFrame(() => AssertRenderedAlone(Color.black));

            SetField(fallback, "backgroundColor", Color.blue);
            RenderFrame(() => AssertRenderedAlone(Color.blue));
        }

        [Test]
        public void AsABaseCamera_ItStaysAsItIs()
        {
            cameraData.renderType = CameraRenderType.Base;
            CreateCamera(-1);

            RenderFrame(AssertNothingHasChanged);
        }

        [Test]
        public void WithManyCamerasInFront_ItIsRenderedAlone()
        {
            for (var i = 0; i < 10; i++)
            {
                CreateCamera(1);
            }

            RenderFrame(() => AssertRenderedAlone(Color.black));
        }

        // For example the camera that a product shows while it loads something. URP would log a warning for the stack of an Overlay camera.
        [Test]
        [TestMustExpectAllLogs]
        public void InTheStackOfACameraThatIsOn_ItStaysAsItIs([Values(-1f, 1f)] float depth)
        {
            GetStack(CreateCamera(depth)).Add(camera);
            CreateCamera(-2, CameraRenderType.Overlay);
            CreateCamera(-1);
            CreateCamera(0);

            RenderFrame(AssertNothingHasChanged);
        }

        [Test]
        public void InTheStackOfACameraThatIsOff_ItIsRenderedAlone([Values] bool isDestroyed)
        {
            var other = CreateCamera(0);
            GetStack(other).Add(camera);
            if (isDestroyed)
            {
                Object.DestroyImmediate(other.gameObject);
            }
            else
            {
                other.gameObject.SetActive(false);
            }

            RenderFrame(() => AssertRenderedAlone(Color.black));
        }

        // For example a background of the product, or the next scene while it is entered.
        [Test]
        public void WithCamerasBehind_ItIsRenderedOnTopOfTheLastOne([Values(-1f, 0f)] float depth)
        {
            var behind = CreateCamera(depth);
            var overlay = CreateCamera(0, CameraRenderType.Overlay);
            GetStack(behind).Add(overlay);
            var farBehind = CreateCamera(-2);
            var inFront = CreateCamera(1);

            RenderFrame(() =>
            {
                Assert.AreEqual(CameraRenderType.Overlay, cameraData.renderType);
                CollectionAssert.AreEqual(new[] { overlay, camera }, GetStack(behind));
                CollectionAssert.IsEmpty(GetStack(farBehind));
                CollectionAssert.IsEmpty(GetStack(inFront));
            });
        }

        // The UI camera has the depth 2 here. A lower one would not be in front.
        [Test]
        public void WithACameraInFront_ItIsRenderedAloneBefore()
        {
            var inFront = CreateCamera(3);

            RenderFrame(() =>
            {
                AssertRenderedAlone(Color.black);
                CollectionAssert.AreEqual(new[] { camera, inFront }, GetBaseCamerasInOrder());
            });
        }

        [Test]
        public void WithACameraBehind_ThatDoesNotShareItsOutput_ItIsRenderedAlone(
            [Values("off", "Overlay", "texture", "display")] string difference)
        {
            var other = CreateCamera(-1, difference == "Overlay" ? CameraRenderType.Overlay : CameraRenderType.Base);
            other.enabled = difference != "off";
            other.targetTexture = difference == "texture" ? CreateTexture() : null;
            other.targetDisplay = difference == "display" ? 1 : 0;

            RenderFrame(() => AssertRenderedAlone(Color.black));
        }

        // For example a camera for the black bars, when the others have a smaller rect.
        [Test]
        public void WithACameraBehind_ThatCannotHaveItInItsStack_ItIsRenderedAloneAfterIt(
            [Values] bool hasTheSameRect, [Values(-1f, 0f)] float depth)
        {
            var behind = CreateCamera(depth);
            if (hasTheSameRect)
            {
                Object.DestroyImmediate(behind.GetUniversalAdditionalCameraData());
            }
            else
            {
                camera.rect = new Rect(0, 0.1f, 1, 0.8f);
            }

            var farBehind = CreateCamera(-2);
            var inFront = CreateCamera(3);

            RenderFrame(() =>
            {
                AssertRenderedAlone(Color.black);
                CollectionAssert.AreEqual(new[] { farBehind, behind, camera, inFront }, GetBaseCamerasInOrder());
                CollectionAssert.IsEmpty(GetStack(farBehind));
            });
        }

        // URP would leave the UI camera out of the stack.
        [Test]
        public void WithACameraBehind_ThatHasAnotherTypeOfRenderer_ItIsRenderedAlone()
        {
            var asset = UniversalRenderPipeline.asset;
            var rendererDataList = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
            var original = (ScriptableRendererData[])rendererDataList.GetValue(asset);
            var otherData = ScriptableObject.CreateInstance<OtherRendererData>();
            objects.Add(otherData);
            rendererDataList.SetValue(asset, original.Append(otherData).ToArray());
            try
            {
                CreateCamera(-1).GetUniversalAdditionalCameraData().SetRenderer(original.Length);
                RenderFrame(() => AssertRenderedAlone(Color.black));
            }
            finally
            {
                rendererDataList.SetValue(asset, original);
            }
        }

        // For example with Camera.Render.
        [Test]
        public void TheRenderingOfAnotherCamera_ChangesNothing()
        {
            var other = new List<Camera> { CreateCamera(1) };
            FrameEvents.Begin(other);
            Assert.AreEqual(CameraRenderType.Overlay, cameraData.renderType);
            FrameEvents.End(other);

            RenderFrame(() =>
            {
                FrameEvents.Begin(other);
                AssertRenderedAlone(Color.black);
                FrameEvents.End(other);
                AssertRenderedAlone(Color.black);
            });
        }

        [Test]
        public void AfterARenderingWithoutAnEnd_TheCameraIsRestored()
        {
            var before = GetCameraStates();
            FrameEvents.Begin(Camera.allCameras.ToList());
            AssertRenderedAlone(Color.black);

            var behind = CreateCamera(0);
            FrameEvents.Begin(Camera.allCameras.ToList());
            CollectionAssert.AreEqual(new[] { camera }, GetStack(behind));
            Object.DestroyImmediate(behind.gameObject);
            FrameEvents.Begin(Camera.allCameras.ToList());
            AssertRenderedAlone(Color.black);
            FrameEvents.End(Camera.allCameras.ToList());

            CollectionAssert.AreEqual(before, GetCameraStates());
        }

        [Test]
        public void SwitchedOff_ItIsRestoredAndStaysAsItIs([Values] bool isOnlyTheComponent)
        {
            var before = GetCameraStates();
            FrameEvents.Begin(Camera.allCameras.ToList());
            fallback.enabled = !isOnlyTheComponent;
            camera.gameObject.SetActive(isOnlyTheComponent);

            camera.gameObject.SetActive(true);
            CollectionAssert.AreEqual(before, GetCameraStates());

            fallback.enabled = false;
            RenderFrame(AssertNothingHasChanged);
        }

        // With the real render pipeline.
        [Test]
        public void ItDrawsIntoItsTexture_OnlyWithTheFallback([Values] bool hasFallback)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Assert.Ignore("Without a graphics device, nothing is rendered.");
            }

            fallback.enabled = hasFallback;
            SetField(fallback, "backgroundColor", Color.green);
            var texture = CreateTexture();
            camera.targetTexture = texture;
            camera.orthographic = true;
            camera.orthographicSize = 1;

            // Covers the right half.
            var square = new GameObject("Square").AddComponent<SpriteRenderer>();
            objects.Add(square.gameObject);
            square.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0, 0.5f), 1);
            square.transform.position = Vector3.forward;

            Graphics.SetRenderTarget(texture);
            GL.Clear(true, true, Color.red);
            camera.Render();

            Assert.AreEqual(hasFallback ? Color.green : Color.red, GetPixel(texture, 0.25f));
            Assert.AreEqual(hasFallback ? Color.white : Color.red, GetPixel(texture, 0.75f));
        }

        [UnityTest]
        public IEnumerator InATransition_ItIsRenderedInEveryFrame(
            [Values(typeof(MainScene), typeof(LoadingMainScene))] Type sceneType,
            [Values(TransitionType.Exclusive, TransitionType.Cross)] TransitionType transitionType,
            [Values] bool hasCameraBehind) => UniTask.ToCoroutine(async () =>
        {
            RegisterScenesWithCameras(sceneType);
            if (hasCameraBehind)
            {
                CreateCamera(-1);
            }

            await TransitionTo(Home);

            // The first time with OnSetup, and then without it. Title has no camera of its own and is in another group.
            foreach (var mainSceneId in new[] { Shop, Home, Title, Shop })
            {
                await AssertRenderedInEveryFrame(sceneManager.TransitionScene(new TransitionData(mainSceneId), transitionType));
            }
        });

        [UnityTest]
        public IEnumerator InATransition_ItIsNotRenderedWithoutTheFallback() => UniTask.ToCoroutine(async () =>
        {
            RegisterScenesWithCameras(typeof(LoadingMainScene));
            await TransitionTo(Home);
            fallback.enabled = false;
            string[] camerasInOnEnter = null;
            Actions["Shop.LoadBeforeEnter"] = () => camerasInOnEnter = RenderFrame();

            await sceneManager.TransitionScene(new TransitionData(Shop), TransitionType.Exclusive);

            CollectionAssert.IsEmpty(camerasInOnEnter);
            CollectionAssert.AreEqual(new[] { "ShopCamera" }, RenderFrame());
        });

        [UnityTest]
        public IEnumerator AfterAFailedTransition_ItIsRendered(
            [Values("Shop.OnSetup", "Shop.LoadBeforeEnter", "Shop.OnEnter", "Title.OnSetup")] string failingCall,
            [Values(TransitionType.Exclusive, TransitionType.Cross)] TransitionType transitionType) => UniTask.ToCoroutine(async () =>
        {
            RegisterScenesWithCameras(typeof(LoadingMainScene));
            await TransitionTo(Home);
            Actions[failingCall] = () => throw new InvalidOperationException("From the test");
            LogAssert.Expect(LogType.Error, new Regex("From the test"));
            var transitionData = new TransitionData(MainSceneIds.Single(id => failingCall.StartsWith($"{id.Name}.")));

            Assert.IsNotNull(await CatchException(sceneManager.TransitionScene(transitionData, transitionType)));

            AssertRendered(RenderFrame());
        });

        void RegisterScenesWithCameras(Type sceneType)
        {
            foreach (var name in new[] { Home.Name, Shop.Name })
            {
                sceneApi.Register(name, root =>
                {
                    AddCamera(AddChild(root, $"{name}Camera"), SceneCameraType.Camera3D);
                    AddScene(root, sceneType);
                });
            }
        }

        async UniTask AssertRenderedInEveryFrame(UniTask transition)
        {
            // Every call takes a few frames.
            AfterCall = _ => UniTask.DelayFrame(2);
            transition = transition.Preserve();
            do
            {
                // After all scripts of the frame, before the rendering.
                await UniTask.Yield(PlayerLoopTiming.LastPreLateUpdate);
                AssertRendered(RenderFrame());
            }
            while (!transition.Status.IsCompleted());

            await transition;
        }

        // By one camera. Alone, the fallback would cover a scene that is still on the screen.
        void AssertRendered(string[] renderingCameras)
        {
            var message = $"after {Calls.Last()}: {string.Join(" ", renderingCameras)}, on: {string.Join(" ", Camera.allCameras.Select(x => x.name))}";
            Assert.AreEqual(1, renderingCameras.Length, message);
            if (cameraData.renderType == CameraRenderType.Overlay && renderingCameras.Contains(camera.name))
            {
                Assert.AreEqual(1, Camera.allCamerasCount, message);
            }
        }

        // The names of the Base cameras that render the UI camera in this frame.
        string[] RenderFrame()
        {
            string[] renderingCameras = null;
            RenderFrame(() => renderingCameras = Camera.allCameras
                .Where(x => x == camera ? cameraData.renderType == CameraRenderType.Base : IsBase(x) && GetStack(x).Contains(camera))
                .Select(x => x.name)
                .ToArray());
            return renderingCameras;
        }

        void RenderFrame(Action checkDuringTheRendering)
        {
            camerasOfTheFrame = Camera.allCameras.ToList();
            statesBeforeTheFrame = GetCameraStates();
            FrameEvents.Begin(camerasOfTheFrame);
            checkDuringTheRendering();
            FrameEvents.End(camerasOfTheFrame);
            AssertNothingHasChanged();
        }

        // URP sorts them like this after the event.
        Camera[] GetBaseCamerasInOrder()
        {
            camerasOfTheFrame.Sort((x, y) => (int)x.depth - (int)y.depth);
            return camerasOfTheFrame.Where(IsBase).ToArray();
        }

        void AssertNothingHasChanged()
        {
            CollectionAssert.AreEqual(statesBeforeTheFrame, GetCameraStates());
        }

        // A player leaves out the canvases of a camera when its depth is set during the rendering.
        void AssertRenderedAlone(Color backgroundColor)
        {
            Assert.AreEqual(2, camera.depth);
            Assert.AreEqual(CameraRenderType.Base, cameraData.renderType);
            Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
            Assert.AreEqual(backgroundColor, camera.backgroundColor);
        }

        static string[] GetCameraStates()
        {
            return Camera.allCameras
                .Select(x => $"{x.name} {IsBase(x)} {x.depth} {x.clearFlags} {x.backgroundColor}: {string.Join(" ", GetStack(x)?.Select(y => y == null ? "destroyed" : y.name) ?? Array.Empty<string>())}")
                .ToArray();
        }

        static bool IsBase(Camera target)
        {
            return !target.TryGetComponent<UniversalAdditionalCameraData>(out var data) || data.renderType == CameraRenderType.Base;
        }

        static List<Camera> GetStack(Camera target)
        {
            return IsBase(target) && target.TryGetComponent<UniversalAdditionalCameraData>(out var data) ? data.cameraStack : null;
        }

        Camera CreateCamera(float depth, CameraRenderType renderType = CameraRenderType.Base)
        {
            var other = new GameObject($"Camera{objects.Count}").AddComponent<Camera>();
            objects.Add(other.gameObject);
            other.depth = depth;
            other.GetUniversalAdditionalCameraData().renderType = renderType;
            return other;
        }

        RenderTexture CreateTexture()
        {
            var texture = new RenderTexture(16, 16, 24);
            objects.Add(texture);
            return texture;
        }

        static Color GetPixel(RenderTexture texture, float x)
        {
            RenderTexture.active = texture;
            var picture = new Texture2D(texture.width, texture.height);
            picture.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            RenderTexture.active = null;
            var color = picture.GetPixel((int)(texture.width * x), texture.height / 2);
            Object.DestroyImmediate(picture);
            return color;
        }

        // Loads something while the scene is still hidden.
        class LoadingMainScene : MainScene
        {
            protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken)
            {
                await Record(name, "LoadBeforeEnter");
                await base.OnEnter(context, cancelToken);
            }
        }

        class OtherRendererData : ScriptableRendererData
        {
            protected override ScriptableRenderer Create()
            {
                return new OtherRenderer(this);
            }
        }

        class OtherRenderer : ScriptableRenderer
        {
            public OtherRenderer(ScriptableRendererData data) : base(data)
            {
            }

            public override int SupportedCameraStackingTypes()
            {
                return 1 << (int)CameraRenderType.Base | 1 << (int)CameraRenderType.Overlay;
            }
        }

        // Only a render pipeline can raise these events.
        abstract class FrameEvents : RenderPipeline
        {
            public static void Begin(List<Camera> cameras)
            {
                BeginContextRendering(default, cameras);
            }

            public static void End(List<Camera> cameras)
            {
                EndContextRendering(default, cameras);
            }
        }
    }
}
