using System.Collections;
using System.Reflection;
using Lighthouse.Input;
using LighthouseExtends.UIComponent.Button;
using LighthouseExtends.UIComponent.InputBlocker;
using LighthouseExtends.UIComponent.RaycastTargetObject;
using NUnit.Framework;
using Object = UnityEngine.Object;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LighthouseExtends.UIComponent.Tests.PlayMode
{
    /// <summary>
    /// Presses a button without a pointer: with the submit of a key or a gamepad, and with LHButtonHitChecker.
    /// </summary>
    public class LHButtonHitCheckerTest
    {
        GameObject root;
        LHButton button;
        int clickCount;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject(nameof(LHButtonHitCheckerTest), typeof(EventSystem));
            button = CreateGraphic<Image>("Button", CreateCanvas("Scene", 0)).gameObject.AddComponent<LHButton>();
            clickCount = 0;
            button.onClick.AddListener(() => clickCount++);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator Button_IsPressedWithAKey()
        {
            yield return AssertPressed(submit: true, tryClick: true);
        }

        // Selecting a button of the dialog is the job of the dialog. TryClick asks for what a pointer can reach.
        [UnityTest]
        public IEnumerator Button_BehindADialog_IsPressedOnlyWithSubmit([Values] bool isInOwnCanvas)
        {
            Cover<LHRaycastTargetObject>(isInOwnCanvas ? CreateCanvas("Dialog", 1) : button.transform.parent);

            yield return AssertPressed(submit: true, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_InFrontOfARaycastTargetObject_IsPressed([Values] bool isInOwnCanvas)
        {
            var cover = Cover<LHRaycastTargetObject>(isInOwnCanvas ? CreateCanvas("Behind", -1) : button.transform.parent);
            cover.transform.SetAsFirstSibling();

            yield return AssertPressed(submit: true, tryClick: true);
        }

        [UnityTest]
        public IEnumerator Button_BehindAnInputBlocker_IsNotPressedUntilItEnds()
        {
            var inputBlocker = CreateInputBlocker();
            var block = inputBlocker.Block<LHButtonHitCheckerTest>();
            yield return AssertPressed(submit: false, tryClick: false);

            block.Dispose();
            yield return AssertPressed(submit: true, tryClick: true);
        }

        // One key can start a transition with an input layer and press the selected button in the same frame.
        [UnityTest]
        public IEnumerator Button_BehindAnInputBlocker_IsNotPressedInTheFrameInWhichTheBlockBegins()
        {
            var inputBlocker = CreateInputBlocker();
            yield return AssertPressed(submit: true, tryClick: true);

            using (inputBlocker.Block<LHButtonHitCheckerTest>())
            {
                AssertPressedNow(submit: false, tryClick: false);
            }
        }

        // Nobody can say which of them is in front.
        [UnityTest]
        public IEnumerator Button_WithTheSameOrderAsAnInputBlocker_IsNotPressed()
        {
            var inputBlocker = CreateInputBlocker();
            var camera = CreateCamera();
            SetCamera(button.GetComponentInParent<Canvas>(), camera).sortingOrder = 1;
            SetCamera(((LHInputBlocker)inputBlocker).GetComponent<Canvas>(), camera);
            using (inputBlocker.Block<LHButtonHitCheckerTest>())
            {
                yield return AssertPressed(submit: false, tryClick: false);
            }
        }

        [UnityTest]
        public IEnumerator Button_InFrontOfAnInputBlocker_IsPressed([Values] bool isInANestedCanvas)
        {
            var canvas = button.GetComponentInParent<Canvas>();
            canvas.sortingOrder = 2;
            if (isInANestedCanvas)
            {
                button.transform.SetParent(CreateNestedCanvas(canvas.transform).transform, false);
            }

            using (CreateInputBlocker().Block<LHButtonHitCheckerTest>())
            {
                yield return AssertPressed(submit: true, tryClick: true);
            }
        }

        // Nothing covers the screen then, not even in the frame in which the block begins.
        [UnityTest]
        public IEnumerator Button_IsPressed_WhenTheInputBlockerIsSwitchedOffOrGone([Values] bool isDestroyed)
        {
            var inputBlocker = CreateInputBlocker();
            using (inputBlocker.Block<LHButtonHitCheckerTest>())
            {
                yield return AssertPressed(submit: false, tryClick: false);

                var owner = ((LHInputBlocker)inputBlocker).gameObject;
                if (isDestroyed)
                {
                    Object.Destroy(owner);
                }
                else
                {
                    owner.SetActive(false);
                }

                yield return AssertPressed(submit: true, tryClick: true);
            }
        }

        // For example, a button that cancels what the user is waiting for.
        [UnityTest]
        public IEnumerator Button_InTheCoverOfAnInputBlocker_IsPressed()
        {
            var inputBlocker = CreateInputBlocker();
            button.transform.SetParent(((LHInputBlocker)inputBlocker).transform.Find("Cover"), false);
            using (inputBlocker.Block<LHButtonHitCheckerTest>())
            {
                yield return AssertPressed(submit: true, tryClick: true);
            }
        }

        // For example, a tutorial waits for a transition, and then clicks a button of the new scene.
        [UnityTest]
        public IEnumerator Button_IsHittableAsSoonAsTheLastBlockEnds([Values] bool isCovered)
        {
            var inputBlocker = CreateInputBlocker();
            if (isCovered)
            {
                Cover<Image>(CreateCanvas("Dialog", 1));
            }

            var block = inputBlocker.Block<LHButtonHitCheckerTest>();
            yield return AssertPressed(submit: false, tryClick: false);

            block.Dispose();
            Assert.AreEqual(!isCovered, LHButtonHitChecker.TryClick(button));
        }

        [UnityTest]
        public IEnumerator Button_IsCheckedAtItsCenter()
        {
            // The pivot is at the lower left corner, and something covers only that corner.
            var rectTransform = (RectTransform)button.transform;
            rectTransform.pivot = Vector2.zero;
            rectTransform.anchoredPosition = Vector2.zero;
            CreateGraphic<LHRaycastTargetObject>("Corner", button.transform.parent).rectTransform.sizeDelta = new Vector2(20, 20);

            yield return AssertPressed(submit: true, tryClick: true);
        }

        [UnityTest]
        public IEnumerator Button_ThatIsNotInteractable_IsNotPressed()
        {
            button.interactable = false;

            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_InANestedCanvas_IsCheckedWithTheCameraOfTheRootCanvas()
        {
            var canvas = button.GetComponentInParent<Canvas>();
            SetCamera(canvas, CreateCamera());
            var nested = CreateNestedCanvas(canvas.transform);
            button.transform.SetParent(nested.transform, false);

            yield return AssertPressed(submit: true, tryClick: true);

            Cover<LHRaycastTargetObject>(nested.transform);
            yield return AssertPressed(submit: true, tryClick: false);
        }

        // uGUI uses the main camera for such a Canvas when no camera is assigned.
        [UnityTest]
        public IEnumerator Button_InAWorldSpaceCanvas_IsCheckedWithTheMainCamera()
        {
            CreateCamera().tag = "MainCamera";
            var canvas = button.GetComponentInParent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.localPosition = new Vector3(0, 0, 10);
            canvas.transform.localScale = Vector3.one * 0.01f;

            yield return AssertPressed(submit: true, tryClick: true);

            Cover<LHRaycastTargetObject>(button.transform.parent).rectTransform.sizeDelta = new Vector2(400, 400);
            yield return AssertPressed(submit: true, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_WithoutACanvas_IsPressedWithSubmit()
        {
            button.transform.SetParent(root.transform);

            yield return AssertPressed(submit: true, tryClick: false);
        }

        IEnumerator AssertPressed(bool submit, bool tryClick)
        {
            // uGUI ignores a graphic that the canvas has not processed yet.
            yield return null;
            yield return null;

            AssertPressedNow(submit, tryClick);
        }

        void AssertPressedNow(bool submit, bool tryClick)
        {
            clickCount = 0;
            ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            Assert.AreEqual(submit ? 1 : 0, clickCount, "submit");

            clickCount = 0;
            Assert.AreEqual(tryClick, LHButtonHitChecker.IsHittable(button));
            Assert.AreEqual(tryClick, LHButtonHitChecker.TryClick(button));
            Assert.AreEqual(tryClick ? 1 : 0, clickCount, "TryClick");
        }

        static Canvas SetCamera(Canvas canvas, Camera camera)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            return canvas;
        }

        Camera CreateCamera()
        {
            var camera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(root.transform);
            return camera;
        }

        Transform CreateCanvas(string name, int sortingOrder)
        {
            var canvas = new GameObject(name, typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(root.transform);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            return canvas.transform;
        }

        static Canvas CreateNestedCanvas(Transform parent)
        {
            var canvas = new GameObject("Nested", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(parent, false);
            return canvas;
        }

        static T Cover<T>(Transform parent) where T : Graphic
        {
            var graphic = CreateGraphic<T>("Cover", parent);
            graphic.rectTransform.anchorMin = Vector2.zero;
            graphic.rectTransform.anchorMax = Vector2.one;
            graphic.rectTransform.sizeDelta = Vector2.zero;
            return graphic;
        }

        // At the center of the parent, 100 x 100.
        static T CreateGraphic<T>(string name, Transform parent) where T : Graphic
        {
            var graphic = new GameObject(name).AddComponent<T>();
            graphic.transform.SetParent(parent, false);
            return graphic;
        }

        IInputBlocker CreateInputBlocker()
        {
            var canvas = CreateCanvas("InputBlocker", 0);
            var inputBlocker = canvas.gameObject.AddComponent<LHInputBlocker>();
            SetField(inputBlocker, "blockerCanvas", canvas.GetComponent<Canvas>());
            SetField(inputBlocker, "blockSortingOrder", 1);

            // Any graphic can cover the screen for the blocker.
            var cover = Cover<Image>(canvas).gameObject;
            cover.SetActive(false);
            SetField(inputBlocker, "blockerObject", cover);
            return inputBlocker;
        }

        static void SetField(LHInputBlocker target, string name, object value)
        {
            typeof(LHInputBlocker).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        }
    }
}
