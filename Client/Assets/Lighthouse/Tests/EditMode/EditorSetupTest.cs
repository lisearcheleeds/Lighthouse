using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Lighthouse.Editor.Menu;
using Lighthouse.Editor.ScriptableObject;
using Lighthouse.Editor.ScriptGenerator;
using Lighthouse.Scene.SceneBase;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Lighthouse.Tests.EditMode
{
    /// <summary>
    /// The state of a project between the installation and the first generated scene.
    /// </summary>
    public class EditorSetupTest
    {
        GenerateSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = UnityEngine.ScriptableObject.CreateInstance<GenerateSettings>();
            settings.InitializeDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
        }

        // For example after a merge conflict. Default settings must not replace what can still be repaired.
        [Test]
        public void SettingsFile_ThatCannotBeRead_IsNotReplaced()
        {
            const string AssetPath = "Assets/Settings/Lighthouse/UnreadableSettings.asset";
            const string Content = "<<<<<<< HEAD";
            File.WriteAllText(AssetPath, Content);
            LogAssert.Expect(LogType.Error, new Regex($"Unity cannot read {AssetPath}"));
            try
            {
                Assert.IsNull(LighthouseEditor.GetOrCreateSettings<UnreadableSettings>());

                Assert.AreEqual(Content, File.ReadAllText(AssetPath));
            }
            finally
            {
                File.Delete(AssetPath);
                File.Delete($"{AssetPath}.meta");
            }
        }

        // Importing the package must not change how Play Mode starts.
        [Test]
        public void PlayModeStartSettings_AreOffByDefault()
        {
            var playModeSettings = UnityEngine.ScriptableObject.CreateInstance<PlayModeStartSceneSettings>();
            try
            {
                Assert.IsFalse(playModeSettings.EnablePlayModeStartScene);
                Assert.IsFalse(playModeSettings.EnablePlayModeCompileGuard);
            }
            finally
            {
                Object.DestroyImmediate(playModeSettings);
            }
        }

        // GetOrCreateSettings has logged the reason.
        [Test]
        public void SceneIds_AreNotGenerated_WithoutSettings()
        {
            Assert.DoesNotThrow(() => SceneIdGenerator.Generate(null, SceneType.MainScene, SceneType.ModuleScene));
        }

        [Test]
        public void SceneIds_AreNotGenerated_BeforeTheOutputFolderIsSet()
        {
            // A prefix of its own, so that the test cannot touch files of the project.
            SetField("mainSceneIdPrefix", nameof(EditorSetupTest));
            SetField("moduleSceneIdPrefix", nameof(EditorSetupTest));

            SceneIdGenerator.Generate(settings, SceneType.MainScene, SceneType.ModuleScene);

            FileAssert.DoesNotExist(settings.MainSceneIdFilePath);
            FileAssert.DoesNotExist(settings.SceneModuleIdIdFilePath);
        }

        [Test]
        public void OutputFolder_IsRelativeToAssets()
        {
            Assert.IsFalse(settings.HasGeneratedFileDirectory);

            SetField("generatedFileDirectoryAsset", AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets/Settings"));
            Assert.IsTrue(settings.HasGeneratedFileDirectory);
            Assert.AreEqual("Settings", settings.GeneratedFileDirectory);

            SetField("generatedFileDirectoryAsset", AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets"));
            Assert.IsTrue(settings.HasGeneratedFileDirectory);
            Assert.AreEqual(Path.GetFullPath(Application.dataPath), Path.GetFullPath(Path.GetDirectoryName(settings.MainSceneIdFilePath)));
        }

        [Test]
        public void DefaultTemplates_BelongToTheirSceneType()
        {
            Assert.IsNotNull(settings.MainSceneIdTemplate);
            Assert.IsNotNull(settings.ModuleSceneIdTemplate);

            var mainTemplate = settings.SceneScriptTemplates[SceneScriptGenerator.FindDefaultTemplateIndex(settings, SceneType.MainScene)];
            var moduleTemplate = settings.SceneScriptTemplates[SceneScriptGenerator.FindDefaultTemplateIndex(settings, SceneType.ModuleScene)];

            Assert.AreEqual("DefaultMainSceneTemplate", mainTemplate.TemplateName);
            Assert.AreEqual("DefaultModuleSceneTemplate", moduleTemplate.TemplateName);
        }

        [Test]
        public void FindDefaultTemplateIndex_IsMinusOne_WithoutDefaultTemplates()
        {
            var serializedSettings = new SerializedObject(settings);
            var templates = serializedSettings.FindProperty("sceneScriptTemplates");
            templates.arraySize = 1;
            templates.GetArrayElementAtIndex(0).objectReferenceValue = null;
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreEqual(-1, SceneScriptGenerator.FindDefaultTemplateIndex(settings, SceneType.MainScene));
        }

        // Only abstract ones. The scenes of the product and of these tests inherit from the same classes.
        [TestCase(SceneType.MainScene, "MainSceneBase", "CanvasMainSceneBase")]
        [TestCase(SceneType.ModuleScene, "ModuleSceneBase", "CanvasModuleSceneBase")]
        public void BaseClasses_AreTheAbstractSceneClasses(SceneType sceneType, params string[] expected)
        {
            var baseClasses = SceneScriptGenerator.CollectBaseClasses(sceneType);

            CollectionAssert.AreEquivalent(expected, baseClasses.Where(x => x.Namespace.StartsWith("Lighthouse.")).Select(x => x.TypeName));
        }

        [Test]
        public void BaseClasses_OfMainScenes_AllTakeTransitionData()
        {
            var baseClasses = SceneScriptGenerator.CollectBaseClasses(SceneType.MainScene)
                .Where(x => x.Namespace == typeof(MainSceneBase).Namespace)
                .ToArray();

            CollectionAssert.AreEquivalent(new[] { "MainSceneBase", "CanvasMainSceneBase" }, baseClasses.Select(x => x.TypeName));
            Assert.IsTrue(baseClasses.All(x => x.IsGeneric));
        }

        void SetField(string name, object value)
        {
            var serializedObject = new SerializedObject(settings);
            var property = serializedObject.FindProperty(name);
            if (value is string text)
            {
                property.stringValue = text;
            }
            else
            {
                property.objectReferenceValue = (Object)value;
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        class UnreadableSettings : UnityEngine.ScriptableObject
        {
        }
    }
}
