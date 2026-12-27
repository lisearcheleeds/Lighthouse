using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Lighthouse.Input;
using LighthouseExtends.UIComponent.Button;
using LighthouseExtends.UIComponent.InputBlocker;
using LighthouseExtends.UIComponent.RaycastTargetObject;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace LighthouseExtends.UIComponent.Tests.PlayMode
{
    /// <summary>
    /// Presses a button without a pointer: with the submit of a key or a gamepad, and with LHButtonHitChecker.
    /// </summary>
    public class LHButtonHitCheckerTest
    {
        public enum Unreachable
        {
            OutsideOfTheMask,
            OutsideOfTheRectMask2D,
            OutsideOfTheScreen,
            WithoutARaycastTarget
        }

        public enum DialogCanvas
        {
            WithoutACamera,
            WithTheSameOrder,
            WithAHigherOrder,
            Nearer,
            WithACameraInFront
        }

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

        [UnityTest]
        public IEnumerator Button_BehindARaycastTargetObject_IsNotPressed([Values] bool isInOwnCanvas)
        {
            Cover<LHRaycastTargetObject>(isInOwnCanvas ? CreateCanvas("Dialog", 1) : button.transform.parent);

            yield return AssertPressed(submit: false, tryClick: false);
        }

        // A card with a button of its own in the middle. A pointer can press the card beside that button.
        [UnityTest]
        public IEnumerator Button_WithTheHitAreaOfASmallerButtonInFront_IsPressed_UntilTheRestIsBlockedToo([Values] bool isInOwnCanvas)
        {
            var canvas = isInOwnCanvas ? CreateCanvas("Dialog", 1) : button.transform.parent;
            CreateGraphic<LHRaycastTargetObject>("HitArea", canvas).rectTransform.sizeDelta = new Vector2(60, 60);
            yield return AssertPressed(submit: true, tryClick: false);

            Cover<LHRaycastTargetObject>(canvas);
            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_WithTheHitAreasOfSmallerButtonsAtBothEnds_IsPressed()
        {
            foreach (var x in new[] { -35, 35 })
            {
                var end = CreateGraphic<LHRaycastTargetObject>("HitArea", button.transform.parent).rectTransform;
                end.sizeDelta = new Vector2(30, 100);
                end.anchoredPosition = new Vector2(x, 0);
            }

            yield return AssertPressed(submit: true, tryClick: true);
        }

        // Like the four parts of a cover that leaves out another button.
        [UnityTest]
        public IEnumerator Button_BehindSeveralBlockers_IsNotPressed()
        {
            foreach (var x in new[] { -50, 50 })
            {
                var part = CreateGraphic<LHRaycastTargetObject>("Part", button.transform.parent).rectTransform;
                part.sizeDelta = new Vector2(100, 200);
                part.anchoredPosition = new Vector2(x, 0);
            }

            yield return AssertPressed(submit: false, tryClick: false);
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
        public IEnumerator Button_InFrontOfAnInputBlocker_IsPressed()
        {
            button.GetComponentInParent<Canvas>().sortingOrder = 2;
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

        // The screen stack covers what is behind the new dialog when its animation has ended, and then lets the input through again.
        [UnityTest]
        public IEnumerator Button_BehindADialog_IsNotPressedInTheFrameInWhichTheDialogHasOpened([Values] bool isCoverMoved)
        {
            var inputBlocker = CreateInputBlocker();
            var cover = Cover<LHRaycastTargetObject>(button.transform.parent);
            cover.transform.SetAsFirstSibling();
            cover.gameObject.SetActive(isCoverMoved);
            var block = inputBlocker.Block<LHButtonHitCheckerTest>();
            yield return null;
            yield return null;

            // A script that has waited for the end of the block can still click in this frame.
            cover.gameObject.SetActive(true);
            cover.transform.SetAsLastSibling();
            block.Dispose();
            AssertPressedNow(submit: false, tryClick: true);

            yield return AssertPressed(submit: false, tryClick: false);
        }

        // For example, a tutorial waits for a transition, and then clicks a button of the new scene.
        [UnityTest]
        public IEnumerator Button_IsHittableAsSoonAsTheLastBlockEnds([Values] bool isCovered, [Values] bool isBlockerAboveTheUI)
        {
            var inputBlocker = CreateInputBlocker(isBlockerAboveTheUI ? root : null);
            if (isCovered)
            {
                Cover<Image>(CreateCanvas("Dialog", 1));
            }

            var block = inputBlocker.Block<LHButtonHitCheckerTest>();
            yield return AssertPressed(submit: false, tryClick: false);

            block.Dispose();
            Assert.AreEqual(!isCovered, LHButtonHitChecker.TryClick(button));
        }

        // The blocker of a product can be a component of an object that the whole UI belongs to.
        [UnityTest]
        public IEnumerator Button_BehindAnImage_WithAnInputBlockerAbove_IsPressedWithSubmitUntilItBlocks()
        {
            var inputBlocker = root.AddComponent<TestInputBlocker>();
            Cover<Image>(button.transform.parent);
            yield return AssertPressed(submit: true, tryClick: false);

            inputBlocker.IsBlocked = true;
            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_OnAnotherDisplay_IsPressedWithSubmit([Values] bool hasCamera)
        {
            var canvas = button.GetComponentInParent<Canvas>();
            if (hasCamera)
            {
                SetCamera(canvas, CreateCamera()).worldCamera.targetDisplay = 1;
            }
            else
            {
                canvas.targetDisplay = 1;
            }

            MakeUnreachable(Unreachable.OutsideOfTheMask);
            Cover<LHRaycastTargetObject>(CreateCanvas("Dialog", 1));

            yield return AssertPressed(submit: true, tryClick: false);
        }

        // A pointer does not reach the button behind an image, but keys and gamepads do: the image may only be there to be seen.
        [UnityTest]
        public IEnumerator Button_BehindAnImage_IsPressedOnlyWithSubmit()
        {
            Cover<Image>(button.transform.parent);

            yield return AssertPressed(submit: true, tryClick: false);
        }

        // Like a collider that a PhysicsRaycaster finds in front of a Canvas in the world.
        [UnityTest]
        public IEnumerator Button_BehindAnObjectThatIsNoGraphic_IsPressedOnlyWithSubmit()
        {
            var raycaster = new GameObject("Object").AddComponent<FrontRaycaster>();
            raycaster.transform.SetParent(root.transform);
            raycaster.Target = raycaster.gameObject;
            yield return AssertPressed(submit: true, tryClick: false);

            raycaster.Target = null;
            yield return AssertPressed(submit: true, tryClick: true);
        }

        // A pointer does not reach such a button at all.
        // It is hidden when a key or a script has scrolled the list, and it has no raycast target for example in a game without pointers.
        [UnityTest]
        public IEnumerator Button_ThatNoRaycastFinds_IsPressedWithSubmit_UntilTheWholeScreenIsBlocked(
            [Values] Unreachable reason, [Values] bool isInOwnCanvas)
        {
            var canvas = button.transform.parent;
            MakeUnreachable(reason);
            yield return AssertPressed(submit: true, tryClick: false);

            var cover = Cover<LHRaycastTargetObject>(isInOwnCanvas ? canvas : CreateCanvas("Dialog", 1));
            yield return AssertPressed(submit: false, tryClick: false);

            // Like a button in the dialog itself.
            if (isInOwnCanvas)
            {
                cover.transform.SetAsFirstSibling();
            }
            else
            {
                cover.canvas.sortingOrder = -1;
            }

            yield return AssertPressed(submit: true, tryClick: false);
        }

        // Of another item of the list, for example.
        [UnityTest]
        public IEnumerator Button_ThatIsHidden_IsPressedAlthoughAPartOfTheScreenIsBlocked([Values] bool isAtTheTop)
        {
            MakeUnreachable(Unreachable.OutsideOfTheMask);
            var hitArea = Cover<LHRaycastTargetObject>(CreateCanvas("Dialog", 1)).rectTransform;
            hitArea.anchorMin = new Vector2(0, isAtTheTop ? 0.5f : 0);
            hitArea.anchorMax = new Vector2(1, isAtTheTop ? 1 : 0.5f);

            yield return AssertPressed(submit: true, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_WithoutARaycaster_IsNotPressedBehindADialog()
        {
            yield return AssertPressed(submit: true, tryClick: true);

            Object.DestroyImmediate(button.GetComponentInParent<GraphicRaycaster>());
            yield return AssertPressed(submit: true, tryClick: false);

            Cover<LHRaycastTargetObject>(CreateCanvas("Dialog", 1));
            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_ThatIsHidden_IsNotPressedBehindANestedCanvasWithAHigherOrder([Values] bool isInOwnCanvas)
        {
            var canvas = button.GetComponentInParent<Canvas>();
            canvas.sortingOrder = 1;
            MakeUnreachable(Unreachable.OutsideOfTheMask);
            var nested = CreateNestedCanvas(isInOwnCanvas ? canvas.transform : CreateCanvas("Behind", 0), 2);
            ((RectTransform)nested.transform).sizeDelta = new Vector2(5000, 5000);
            Cover<LHRaycastTargetObject>(nested.transform);

            yield return AssertPressed(submit: false, tryClick: false);

            nested.sortingOrder = -1;
            yield return AssertPressed(submit: true, tryClick: false);
        }

        // The Canvas of a scene is drawn by a camera, and only a part of the window can belong to it.
        [UnityTest]
        public IEnumerator Button_ThatIsHidden_InACanvasWithACamera_IsNotPressedBehindADialog([Values] DialogCanvas dialogCanvas)
        {
            var camera = CreateCamera();
            camera.rect = new Rect(0.4f, 0, 0.2f, 1);
            var canvas = SetCamera(button.GetComponentInParent<Canvas>(), camera);
            MakeUnreachable(Unreachable.OutsideOfTheMask);

            var dialog = CreateCanvas("Dialog", 0).GetComponent<Canvas>();
            SetCamera(dialog, camera);
            var cover = Cover<LHRaycastTargetObject>(dialog.transform);
            switch (dialogCanvas)
            {
                case DialogCanvas.WithoutACamera:
                    // It still knows the camera, but does not use it.
                    dialog.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 1;
                    break;
                case DialogCanvas.WithAHigherOrder:
                    dialog.sortingOrder = 1;
                    break;
                case DialogCanvas.Nearer:
                    dialog.planeDistance = 50;
                    break;
                case DialogCanvas.WithACameraInFront:
                    dialog.worldCamera = CreateCamera();
                    dialog.worldCamera.rect = camera.rect;
                    dialog.worldCamera.depth = 1;
                    canvas.sortingOrder = 1;
                    break;
            }

            yield return AssertPressed(submit: false, tryClick: false);

            // Now the button is in front. When nothing tells which Canvas is in front, the dialog counts.
            button.transform.parent.SetParent(dialog.transform, false);
            cover.transform.SetParent(canvas.transform, false);
            yield return AssertPressed(submit: dialogCanvas != DialogCanvas.WithTheSameOrder, tryClick: false);
        }

        // Like the list of a dropdown, which is not cut off by the masks around the dropdown.
        [UnityTest]
        public IEnumerator Button_InANestedCanvasWithItsOwnOrder_IsNotCutOffByTheMasksAbove()
        {
            var viewport = MoveIntoMask(typeof(RectMask2D), Vector2.zero).transform;
            var nested = CreateNestedCanvas(viewport, 1);
            ((RectTransform)nested.transform).anchoredPosition = new Vector2(0, -110);
            button.transform.SetParent(nested.transform, false);
            MovePivotOutOfTheButton();

            yield return AssertPressed(submit: true, tryClick: true);

            Cover<LHRaycastTargetObject>(CreateCanvas("Dialog", 2));
            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_WithAHitAreaOfItsOwn_IsPressed()
        {
            button.GetComponent<Image>().raycastTarget = false;
            Cover<LHRaycastTargetObject>(button.transform);

            yield return AssertPressed(submit: true, tryClick: true);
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
        public IEnumerator Button_WithSomethingInFrontOfItsCenter_IsHittableAtItsPivot()
        {
            var rectTransform = (RectTransform)button.transform;
            rectTransform.pivot = new Vector2(0.1f, 0.1f);
            CreateGraphic<LHRaycastTargetObject>("Center", rectTransform.parent).rectTransform.anchoredPosition = rectTransform.rect.center;
            yield return AssertPressed(submit: false, tryClick: false);

            ((RectTransform)rectTransform.parent.Find("Center")).sizeDelta = new Vector2(20, 20);
            yield return AssertPressed(submit: true, tryClick: true);
        }

        // Like the last item of a list that is not scrolled down. A click on the visible part selects it, although its center is hidden.
        [UnityTest]
        public IEnumerator Button_CutOffByAMask_IsCheckedWhereItIsVisible(
            [Values(typeof(Mask), typeof(RectMask2D))] Type maskType, [Values] bool isInANestedCanvas)
        {
            var viewport = MoveIntoMask(maskType, new Vector2(0, -80)).transform;
            if (isInANestedCanvas)
            {
                button.transform.SetParent(CreateNestedCanvas(viewport).transform, false);
            }

            yield return AssertPressed(submit: true, tryClick: true);

            Cover<LHRaycastTargetObject>(CreateCanvas("Dialog", 1));
            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_OutsideOfADisabledMask_IsPressed()
        {
            MoveIntoMask(typeof(RectMask2D), new Vector2(0, -120)).enabled = false;
            MovePivotOutOfTheButton();

            yield return AssertPressed(submit: true, tryClick: true);
        }

        [UnityTest]
        public IEnumerator Button_AtTheEdgeOfTheScreen_IsCheckedWhereItIsVisible()
        {
            var rectTransform = (RectTransform)button.transform;
            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0, 0.5f);
            rectTransform.anchoredPosition = new Vector2(-30, 0);

            yield return AssertPressed(submit: true, tryClick: true);

            Cover<LHRaycastTargetObject>(CreateCanvas("Dialog", 1));
            yield return AssertPressed(submit: false, tryClick: false);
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
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = CreateCamera();
            var nested = CreateNestedCanvas(canvas.transform);
            button.transform.SetParent(nested.transform, false);

            yield return AssertPressed(submit: true, tryClick: true);

            Cover<LHRaycastTargetObject>(nested.transform);
            yield return AssertPressed(submit: false, tryClick: false);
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

            // The size of such a Canvas does not matter for what is visible.
            ((RectTransform)canvas.transform).sizeDelta = Vector2.one;
            ((RectTransform)button.transform).anchoredPosition = new Vector2(100, 0);

            yield return AssertPressed(submit: true, tryClick: true);

            Cover<LHRaycastTargetObject>(button.transform.parent).rectTransform.sizeDelta = new Vector2(400, 400);
            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_WithoutARectTransform_IsHittableWithAChildAtItsPosition()
        {
            var canvas = button.transform.parent;
            Object.DestroyImmediate(button.gameObject);
            button = new GameObject("Button").AddComponent<LHButton>();
            button.transform.SetParent(canvas, false);
            button.onClick.AddListener(() => clickCount++);
            yield return AssertPressed(submit: true, tryClick: false);

            CreateGraphic<Image>("Image", button.transform);
            yield return AssertPressed(submit: true, tryClick: true);

            CreateGraphic<LHRaycastTargetObject>("Dialog", canvas);
            yield return AssertPressed(submit: false, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_WithoutACanvas_IsPressedWithSubmit()
        {
            button.transform.SetParent(root.transform);

            yield return AssertPressed(submit: true, tryClick: false);
        }

        [UnityTest]
        public IEnumerator Button_WithoutAnEventSystem_IsNotHittable()
        {
            yield return AssertPressed(submit: true, tryClick: true);

            root.GetComponent<EventSystem>().enabled = false;
            yield return null;

            Assert.IsFalse(LHButtonHitChecker.TryClick(button));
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

        void MakeUnreachable(Unreachable reason)
        {
            switch (reason)
            {
                case Unreachable.OutsideOfTheMask:
                    MoveIntoMask(typeof(Mask), new Vector2(0, -120));
                    break;
                case Unreachable.OutsideOfTheRectMask2D:
                    MoveIntoMask(typeof(RectMask2D), new Vector2(0, -120));
                    break;
                case Unreachable.OutsideOfTheScreen:
                    ((RectTransform)button.transform).anchoredPosition = new Vector2(0, 5000);
                    break;
                case Unreachable.WithoutARaycastTarget:
                    button.GetComponent<Image>().raycastTarget = false;
                    break;
            }
        }

        // So that only the center counts. The button moves to the right.
        void MovePivotOutOfTheButton()
        {
            ((RectTransform)button.transform).pivot = new Vector2(-1, 0.5f);
        }

        static Canvas SetCamera(Canvas canvas, Camera camera)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            return canvas;
        }

        // The mask is at the center of the screen, 100 x 100 like the button.
        Behaviour MoveIntoMask(Type maskType, Vector2 position)
        {
            var viewport = CreateGraphic<Image>("Viewport", button.transform.parent);
            button.transform.SetParent(viewport.transform, false);
            ((RectTransform)button.transform).anchoredPosition = position;
            return (Behaviour)viewport.gameObject.AddComponent(maskType);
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

        static Canvas CreateNestedCanvas(Transform parent, int? sortingOrder = null)
        {
            var canvas = new GameObject("Nested", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            canvas.transform.SetParent(parent, false);
            if (sortingOrder != null)
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = sortingOrder.Value;
            }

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

        IInputBlocker CreateInputBlocker(GameObject owner = null)
        {
            var canvas = CreateCanvas("InputBlocker", 0);
            var inputBlocker = (owner == null ? canvas.gameObject : owner).AddComponent<LHInputBlocker>();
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

        // Finds its target in front of everything.
        sealed class FrontRaycaster : BaseRaycaster
        {
            public GameObject Target { get; set; }
            public override Camera eventCamera => null;
            public override int sortOrderPriority => int.MaxValue;

            public override void Raycast(PointerEventData eventData, List<RaycastResult> results)
            {
                results.Add(new RaycastResult { gameObject = Target, module = this });
            }
        }

        sealed class TestInputBlocker : MonoBehaviour, IInputBlocker
        {
            public bool IsBlocked { get; set; }

            IDisposable IInputBlocker.Block<T>(bool isSystemLayer)
            {
                throw new NotSupportedException();
            }

            void IInputBlocker.UnBlock<T>(bool isSystemLayer)
            {
                throw new NotSupportedException();
            }
        }
    }
}
