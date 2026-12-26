using System;
using System.IO;
using System.Linq;
using Lighthouse.Editor.PostProcess.SceneEditor;
using Lighthouse.Editor.ScriptableObject;
using Lighthouse.EditorTool;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Lighthouse.Tests.EditMode
{
    /// <summary>
    /// Unity keeps an object with HideFlags.DontSave when its scene is closed and when Play Mode starts.
    /// </summary>
    public class SceneEditProcessorTest
    {
        const string Folder = "Assets/SceneEditProcessorTest";
        const string EmptyScenePath = Folder + "/Empty.unity";

        SceneEditSettings previousSettings;
        SceneEditSettings settings;
        TestCanvasScene canvasScene;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(EmptyScenePath, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            AssetDatabase.ImportAsset(EmptyScenePath);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            canvasScene = new GameObject("CanvasScene").AddComponent<TestCanvasScene>();

            // The template has a parent, so that it is not taken for an object that was placed.
            var template = new GameObject("Template", typeof(TestEditorOnlyObject));
            template.transform.SetParent(new GameObject("Holder").transform);

            settings = UnityEngine.ScriptableObject.CreateInstance<SceneEditSettings>();
            var serializedSettings = new SerializedObject(settings);
            serializedSettings.FindProperty("canvasSceneEditorOnlyObject").objectReferenceValue = template;
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();

            previousSettings = SceneEditProcessor.Settings;
            SceneEditProcessor.Setup(settings);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            SceneEditProcessor.Setup(previousSettings);
            Object.DestroyImmediate(settings);
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void OpenedScenes_ShareOneObject()
        {
            var first = EditorSceneManager.OpenScene(EmptyScenePath, OpenSceneMode.Additive);
            Assert.AreEqual(1, CountPlacedObjects());

            EditorSceneManager.CloseScene(first, true);
            EditorSceneManager.OpenScene(EmptyScenePath, OpenSceneMode.Additive);

            Assert.AreEqual(1, CountPlacedObjects());
        }

        [Test]
        public void ClosingTheScene_RemovesTheObject()
        {
            EditorSceneManager.OpenScene(EmptyScenePath, OpenSceneMode.Additive);
            Assert.AreEqual(1, CountPlacedObjects());

            EditorSceneManager.OpenScene(EmptyScenePath);

            Assert.AreEqual(0, CountPlacedObjects());
        }

        [Test]
        public void ClosingAnotherScene_KeepsTheObject()
        {
            var other = EditorSceneManager.OpenScene(EmptyScenePath, OpenSceneMode.Additive);

            EditorSceneManager.CloseScene(other, true);

            Assert.AreEqual(1, CountPlacedObjects());
            Assert.IsTrue(canvasScene.LastPlacedObject != null);
        }

        [Test]
        public void ClosingTheActiveScene_KeepsTheObjectForTheOtherScene()
        {
            var other = EditorSceneManager.OpenScene(EmptyScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(other);

            EditorSceneManager.CloseScene(other, true);

            Assert.AreEqual(1, CountPlacedObjects());
            Assert.AreEqual(canvasScene.gameObject.scene, canvasScene.LastPlacedObject.gameObject.scene);
        }

        [Test]
        public void ObjectInPrefabMode_IsNotTouched()
        {
            var previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var edited = new GameObject("Edited", typeof(TestEditorOnlyObject));
                SceneManager.MoveGameObjectToScene(edited, previewScene);

                EditorSceneManager.OpenScene(EmptyScenePath, OpenSceneMode.Additive);

                Assert.IsTrue(edited != null);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }

        [Test]
        public void PlayMode_HasNoObject()
        {
            EditorSceneManager.OpenScene(EmptyScenePath, OpenSceneMode.Additive);
            Assert.AreEqual(1, CountPlacedObjects());

            SceneEditProcessor.UpdateEditorOnlyObject(true);
            Assert.AreEqual(0, CountPlacedObjects());

            SceneEditProcessor.UpdateEditorOnlyObject(false);
            Assert.AreEqual(1, CountPlacedObjects());
        }

        // Not only in the loaded scenes: an object that lost its scene is what these tests look for.
        static int CountPlacedObjects()
        {
            return Resources.FindObjectsOfTypeAll<TestEditorOnlyObject>().Count(x => x.transform.parent == null && !EditorSceneManager.IsPreviewSceneObject(x));
        }

        class TestCanvasScene : MonoBehaviour, ICanvasSceneBase
        {
            public TestEditorOnlyObject LastPlacedObject { get; set; }

            public ISceneCamera[] GetSceneCameraList()
            {
                return Array.Empty<ISceneCamera>();
            }

            public void InitializeCanvas(ISceneCamera canvasCamera)
            {
            }
        }

        class TestEditorOnlyObject : MonoBehaviour, IEditorOnlyObjectCanvasScene
        {
            public void Apply(ICanvasSceneBase[] canvasSceneBaseList)
            {
                foreach (var canvasScene in canvasSceneBaseList.OfType<TestCanvasScene>())
                {
                    canvasScene.LastPlacedObject = this;
                }
            }

            public void Revoke()
            {
            }
        }
    }
}
