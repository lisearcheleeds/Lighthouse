using System;
using System.Collections;
using LighthouseExtends.UIComponent.Button;
using LighthouseExtends.UIComponent.ExclusiveInput;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace LighthouseExtends.UIComponent.Tests.PlayMode
{
    /// <summary>
    /// Sends pointer events in the order the uGUI input modules send them. ExecuteEvents skips inactive and destroyed objects,
    /// so a button that disappears while it is pressed gets neither the release nor the click, as with real input.
    /// </summary>
    public class LHButtonTest
    {
        const int FirstPointer = 0;
        const int SecondPointer = 1;

        GameObject root;
        ExclusiveInputService service;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject(nameof(LHButtonTest), typeof(EventSystem));
            service = new ExclusiveInputService();
            ((IInitializable)service).Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);

            // Instance is static: never let one test's service leak into the next.
            ((IDisposable)service).Dispose();
        }

        [Test]
        public void Click_FiresOnce_AndTheNextButtonReacts()
        {
            var first = CreateButton();
            var second = CreateButton();

            Click(first, FirstPointer);
            Click(second, FirstPointer);

            Assert.AreEqual(1, first.ClickCount);
            Assert.AreEqual(1, second.ClickCount);
        }

        [Test]
        public void SecondPointer_WhileTheFirstHoldsAButton_IsRejected()
        {
            var first = CreateButton();
            var second = CreateButton();

            var held = Press(first.gameObject, FirstPointer);
            Click(second, SecondPointer);
            Release(first.gameObject, held);

            Assert.AreEqual(1, first.ClickCount);
            Assert.AreEqual(0, second.ClickCount);
        }

        [Test]
        public void HiddenWhilePressed_AnotherButtonReactsToTheNextPress()
        {
            var first = CreateButton();
            var second = CreateButton();

            var held = Press(first.gameObject, FirstPointer);
            first.gameObject.SetActive(false);
            Release(first.gameObject, held);
            Click(second, FirstPointer);

            Assert.AreEqual(0, first.ClickCount);
            Assert.AreEqual(1, second.ClickCount);
        }

        [UnityTest]
        public IEnumerator DestroyedWhilePressed_AnotherButtonReactsToTheNextPress()
        {
            var firstObject = CreateButton().gameObject;
            var second = CreateButton();

            var held = Press(firstObject, FirstPointer);
            Object.Destroy(firstObject);
            yield return null;
            Release(firstObject, held);
            Click(second, FirstPointer);

            Assert.AreEqual(1, second.ClickCount);
        }

        [Test]
        public void PressTurnedIntoADrag_AnotherPointerCanPressAnotherButton()
        {
            var first = CreateButton();
            var second = CreateButton();

            // When a drag starts, the input modules send the release at once. No click follows,
            // and no exit while the dragged list keeps the button under the finger.
            var dragging = Press(first.gameObject, FirstPointer);
            ExecuteEvents.Execute(first.gameObject, dragging, ExecuteEvents.pointerUpHandler);
            Click(second, SecondPointer);

            Assert.AreEqual(0, first.ClickCount);
            Assert.AreEqual(1, second.ClickCount);
        }

        [Test]
        public void ReleasedOutsideTheButton_PressedStateIsCleared()
        {
            var button = CreateButton();

            var held = Press(button.gameObject, FirstPointer);
            Assert.IsTrue(button.IsPressedNow);

            ExecuteEvents.Execute(button.gameObject, held, ExecuteEvents.pointerExitHandler);
            ExecuteEvents.Execute(button.gameObject, held, ExecuteEvents.pointerUpHandler);

            Assert.IsFalse(button.IsPressedNow);
            Assert.AreEqual(0, button.ClickCount);
        }

        [TestCase("OnApplicationFocus", false)]
        [TestCase("OnApplicationPause", true)]
        public void FocusLostOrPausedWhilePressed_AnotherButtonReactsToTheNextPress(string message, bool value)
        {
            var first = CreateButton();
            var second = CreateButton();

            Press(first.gameObject, FirstPointer);
            first.gameObject.SendMessage(message, value, SendMessageOptions.RequireReceiver);
            Click(second, FirstPointer);

            Assert.IsFalse(first.IsPressedNow);
            Assert.AreEqual(1, second.ClickCount);
        }

        ProbeButton CreateButton()
        {
            var gameObject = new GameObject(nameof(ProbeButton), typeof(RectTransform));
            gameObject.transform.SetParent(root.transform, false);
            return gameObject.AddComponent<ProbeButton>();
        }

        static void Click(ProbeButton button, int pointerId)
        {
            Release(button.gameObject, Press(button.gameObject, pointerId));
        }

        static PointerEventData Press(GameObject target, int pointerId)
        {
            var eventData = new PointerEventData(EventSystem.current) { pointerId = pointerId };
            ExecuteEvents.Execute(target, eventData, ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(target, eventData, ExecuteEvents.pointerDownHandler);
            return eventData;
        }

        // Released over the button that was pressed: the release first, then the click.
        static void Release(GameObject target, PointerEventData eventData)
        {
            ExecuteEvents.Execute(target, eventData, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, eventData, ExecuteEvents.pointerClickHandler);
        }

        sealed class ProbeButton : LHButton
        {
            public int ClickCount { get; private set; }

            public bool IsPressedNow => IsPressed();

            protected override void Awake()
            {
                base.Awake();
                onClick.AddListener(() => ClickCount++);
            }
        }
    }
}
