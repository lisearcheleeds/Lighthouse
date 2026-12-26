using System.IO;
using Lighthouse.Editor.PostProcess.PlayModeStart;
using Lighthouse.Editor.ScriptableObject;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lighthouse.Tests.EditMode
{
    public class PlayModeStartSceneProcessorTest
    {
        const string Folder = "Assets/PlayModeStartSceneProcessorTest";

        SceneAsset previousStartScene;
        string previousWrittenPath;

        SceneAsset lighthouseScene;
        SceneAsset otherScene;
        PlayModeStartSceneSettings settings;

        [SetUp]
        public void SetUp()
        {
            previousStartScene = EditorSceneManager.playModeStartScene;
            previousWrittenPath = SessionState.GetString(PlayModeStartSceneProcessor.WrittenStartSceneKey, string.Empty);
            SessionState.EraseString(PlayModeStartSceneProcessor.WrittenStartSceneKey);
            EditorSceneManager.playModeStartScene = null;

            Directory.CreateDirectory(Folder);
            lighthouseScene = CreateSceneAsset("Lighthouse");
            otherScene = CreateSceneAsset("Other");
            settings = UnityEngine.ScriptableObject.CreateInstance<PlayModeStartSceneSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
            AssetDatabase.DeleteAsset(Folder);

            EditorSceneManager.playModeStartScene = previousStartScene;
            SessionState.SetString(PlayModeStartSceneProcessor.WrittenStartSceneKey, previousWrittenPath);
        }

        [Test]
        public void Enabled_WritesTheStartScene()
        {
            Configure(true);

            Apply();

            Assert.AreEqual(lighthouseScene, EditorSceneManager.playModeStartScene);
        }

        [Test]
        public void Enabled_DuringATestRun_ClearsTheStartScene()
        {
            Configure(true);
            Apply();

            PlayModeStartSceneProcessor.Apply(settings, true, true);

            Assert.IsNull(EditorSceneManager.playModeStartScene);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Disabled_KeepsTheStartSceneOfAnotherTool(bool isTestRunActive)
        {
            Configure(false);
            EditorSceneManager.playModeStartScene = otherScene;

            PlayModeStartSceneProcessor.Apply(settings, isTestRunActive, true);

            Assert.AreEqual(otherScene, EditorSceneManager.playModeStartScene);
        }

        [Test]
        public void TurnedOff_TakesBackItsOwnStartScene()
        {
            Configure(true);
            Apply();
            Configure(false);

            Apply();

            Assert.IsNull(EditorSceneManager.playModeStartScene);
        }

        [Test]
        public void TurnedOff_KeepsTheStartSceneThatAnotherToolWroteLater()
        {
            Configure(true);
            Apply();
            EditorSceneManager.playModeStartScene = otherScene;
            Configure(false);

            Apply();

            Assert.AreEqual(otherScene, EditorSceneManager.playModeStartScene);
        }

        void Apply()
        {
            PlayModeStartSceneProcessor.Apply(settings, false, true);
        }

        void Configure(bool isEnabled)
        {
            var serializedSettings = new SerializedObject(settings);
            serializedSettings.FindProperty("enablePlayModeStartScene").boolValue = isEnabled;
            serializedSettings.FindProperty("startScene").objectReferenceValue = lighthouseScene;
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        // Written as a file: creating a scene through EditorSceneManager would touch the scenes that are open.
        static SceneAsset CreateSceneAsset(string name)
        {
            var path = $"{Folder}/{name}.unity";
            File.WriteAllText(path, "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }
    }
}
