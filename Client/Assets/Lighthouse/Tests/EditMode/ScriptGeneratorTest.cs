using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Lighthouse.Editor.ScriptableObject;
using Lighthouse.Editor.ScriptGenerator;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Lighthouse.Tests.EditMode
{
    /// <summary>
    /// The generated files are text files here: new scripts would make Unity compile during the tests.
    /// </summary>
    public class ScriptGeneratorTest
    {
        const string Folder = "Assets/ScriptGeneratorTest";
        const string FirstFile = Folder + "/Output/MainScene/Sample/SampleFirst.txt";
        const string SecondFile = Folder + "/Output/MainScene/Sample/SampleSecond.txt";

        static readonly GenerateBaseClassInfo BaseClass = new() { TypeName = "Base", Namespace = "Product" };

        GenerateSettings settings;
        SceneScriptTemplate template;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(Folder + "/Template");
            Directory.CreateDirectory(Folder + "/Output");
            File.WriteAllText(Folder + "/Template/First.txt", "#OUTPUT {{SCENE_NAME}}First.txt\nFirst file of {{SCENE_NAME}}\n");
            File.WriteAllText(Folder + "/Template/Second.txt", "#OUTPUT {{SCENE_NAME}}Second.txt\nSecond file of {{SCENE_NAME}}\n");
            AssetDatabase.Refresh();

            template = UnityEngine.ScriptableObject.CreateInstance<SceneScriptTemplate>();
            template.InitializeDefaults("Test", Folder + "/Template");
            settings = UnityEngine.ScriptableObject.CreateInstance<GenerateSettings>();
            var serializedSettings = new SerializedObject(settings);
            serializedSettings.FindProperty("sceneScriptOutputDirectoryAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<DefaultAsset>(Folder + "/Output");
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(template);
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void GenerateFiles_DoesNotAsk_WhenNoFileChanges()
        {
            Generate(null);
            Generate(null);

            Assert.AreEqual("First file of Sample\n", File.ReadAllText(FirstFile));
            Assert.AreEqual("Second file of Sample\n", File.ReadAllText(SecondFile));
        }

        [Test]
        public void GenerateFiles_AsksBeforeItOverwrites([Values] bool canOverwrite)
        {
            Generate(null);
            File.WriteAllText(FirstFile, "Changed by hand");
            AssetDatabase.DeleteAsset(SecondFile);
            if (canOverwrite)
            {
                LogAssert.Expect(LogType.Warning, new Regex("Overwriting: SampleFirst.txt"));
            }

            string[] askedFiles = null;
            Generate(files =>
            {
                askedFiles = files;
                return canOverwrite;
            });

            CollectionAssert.AreEqual(new[] { FirstFile }, askedFiles);
            Assert.AreEqual(canOverwrite ? "First file of Sample\n" : "Changed by hand", File.ReadAllText(FirstFile));
            Assert.AreEqual(canOverwrite, File.Exists(SecondFile), "All files are written, or none.");
        }

        // For scripts of the product that call the generator.
        [Test]
        public void GenerateFiles_WithoutAQuestion_Overwrites()
        {
            Generate(null);
            File.WriteAllText(FirstFile, "Changed by hand");
            LogAssert.Expect(LogType.Warning, new Regex("Overwriting: SampleFirst.txt"));

            SceneScriptGenerator.GenerateFiles("Sample", SceneType.MainScene, BaseClass, settings, template);

            Assert.AreEqual("First file of Sample\n", File.ReadAllText(FirstFile));
        }

        [TestCase("Product", "using Product;\nusing UnityEngine;\n")]
        [TestCase("UnityEngine", "using UnityEngine;\n")]
        [TestCase("", "using UnityEngine;\n")]
        public void GenerateFiles_WritesEveryUsingOnce(string baseClassNamespace, string expected)
        {
            File.WriteAllText(Folder + "/Template/First.txt", "#OUTPUT {{SCENE_NAME}}First.txt\nusing {{BASE_CLASS_NAMESPACE}};\nusing UnityEngine;\n");
            var baseClass = new GenerateBaseClassInfo { TypeName = "Base", Namespace = baseClassNamespace };

            SceneScriptGenerator.GenerateFiles("Sample", SceneType.MainScene, baseClass, settings, template);

            Assert.AreEqual(expected, File.ReadAllText(FirstFile));
        }

        [Test]
        public void Window_KeepsTheSelectedBaseClass_WhenItGetsTheFocus()
        {
            var window = UnityEngine.ScriptableObject.CreateInstance<SceneScriptGeneratorWindow>();
            try
            {
                var labels = (string[])GetField("baseClassLabels").GetValue(window);
                var selectedIndex = GetField("selectedBaseClassIndex");
                StringAssert.StartsWith("CanvasMainSceneBase<T>", labels[(int)selectedIndex.GetValue(window)]);

                var index = Array.FindIndex(labels, x => x.StartsWith("MainSceneBase<T>"));
                selectedIndex.SetValue(window, index);
                typeof(SceneScriptGeneratorWindow).GetMethod("OnFocus", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);

                Assert.AreEqual(index, selectedIndex.GetValue(window));
            }
            finally
            {
                Object.DestroyImmediate(window);
            }
        }

        // null: it must not ask.
        void Generate(Func<string[], bool> canOverwrite)
        {
            SceneScriptGenerator.GenerateFiles("Sample", SceneType.MainScene, BaseClass, settings, template, canOverwrite ?? (files =>
            {
                Assert.Fail($"Asked about {string.Join(", ", files)}");
                return false;
            }));
        }

        static FieldInfo GetField(string name)
        {
            return typeof(SceneScriptGeneratorWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }
    }
}
