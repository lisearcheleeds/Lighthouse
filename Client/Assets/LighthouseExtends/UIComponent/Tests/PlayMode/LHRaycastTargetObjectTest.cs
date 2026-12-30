using System.Collections;
using System.Collections.Generic;
using LighthouseExtends.UIComponent.RaycastTargetObject;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LighthouseExtends.UIComponent.Tests.PlayMode
{
    public class LHRaycastTargetObjectTest
    {
        GameObject root;
        TestTarget target;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject(nameof(LHRaycastTargetObjectTest), typeof(Canvas), typeof(GraphicRaycaster), typeof(EventSystem));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var child = new GameObject("Target");
            child.transform.SetParent(root.transform, false);
            target = child.AddComponent<TestTarget>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        [Test]
        public void DrawsNothing()
        {
            Assert.AreEqual(0, target.CountVertices());
        }

        [UnityTest]
        public IEnumerator ReceivesRaycasts()
        {
            // uGUI ignores a graphic that the canvas has not processed yet.
            yield return null;
            yield return null;

            var eventData = new PointerEventData(root.GetComponent<EventSystem>())
            {
                position = RectTransformUtility.WorldToScreenPoint(null, target.transform.position)
            };
            var results = new List<RaycastResult>();
            root.GetComponent<GraphicRaycaster>().Raycast(eventData, results);

            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(target.gameObject, results[0].gameObject);
        }

        sealed class TestTarget : LHRaycastTargetObject
        {
            public int CountVertices()
            {
                using var vertexHelper = new VertexHelper();
                OnPopulateMesh(vertexHelper);
                return vertexHelper.currentVertCount;
            }
        }
    }
}
