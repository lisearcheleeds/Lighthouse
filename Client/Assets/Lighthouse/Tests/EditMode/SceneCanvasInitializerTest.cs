using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lighthouse.Tests.EditMode
{
    public class SceneCanvasInitializerTest
    {
        GameObject root;
        ISceneCamera uiCamera;
        SceneCanvasInitializer canvasInitializer;
        Canvas first;
        Canvas second;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject(nameof(SceneCanvasInitializerTest));
            first = CreateChild<Canvas>();
            first.planeDistance = 30f;
            second = CreateChild<Canvas>();

            var sceneCamera = CreateChild<SceneCamera>();
            var serializedCamera = new SerializedObject(sceneCamera);
            serializedCamera.FindProperty("bindCamera").objectReferenceValue = sceneCamera.GetComponent<Camera>();
            serializedCamera.ApplyModifiedPropertiesWithoutUndo();
            uiCamera = sceneCamera;

            canvasInitializer = root.AddComponent<SceneCanvasInitializer>();
            var serializedInitializer = new SerializedObject(canvasInitializer);
            var canvasList = serializedInitializer.FindProperty("sceneCanvasList");
            canvasList.arraySize = 2;
            canvasList.GetArrayElementAtIndex(0).objectReferenceValue = first;
            canvasList.GetArrayElementAtIndex(1).objectReferenceValue = second;
            serializedInitializer.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        [Test]
        public void Initialize_KeepsThePlaneDistanceOfEachCanvas()
        {
            canvasInitializer.Initialize(uiCamera);

            foreach (var canvas in new[] { first, second })
            {
                Assert.AreEqual(RenderMode.ScreenSpaceCamera, canvas.renderMode);
                Assert.AreSame(uiCamera.GetCamera(), canvas.worldCamera);
            }

            Assert.AreEqual(30f, first.planeDistance);
            Assert.AreEqual(100f, second.planeDistance, "The default of Unity");
        }

        [Test]
        public void Initialize_WithAPlaneDistance_SetsItOnEachCanvas()
        {
            var serializedInitializer = new SerializedObject(canvasInitializer);
            serializedInitializer.FindProperty("planeDistance").floatValue = 5f;
            serializedInitializer.ApplyModifiedPropertiesWithoutUndo();

            canvasInitializer.Initialize(uiCamera);

            Assert.AreEqual(5f, first.planeDistance);
            Assert.AreEqual(5f, second.planeDistance);
        }

        T CreateChild<T>() where T : Component
        {
            var child = new GameObject(typeof(T).Name);
            child.transform.SetParent(root.transform);
            return child.AddComponent<T>();
        }
    }
}
