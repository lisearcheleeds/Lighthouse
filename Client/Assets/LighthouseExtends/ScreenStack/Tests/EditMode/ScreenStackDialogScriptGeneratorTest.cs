using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LighthouseExtends.ScreenStack.Editor.ScriptableObject;
using LighthouseExtends.ScreenStack.Editor.ScriptGenerator;
using NUnit.Framework;
using Object = UnityEngine.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    /// <summary>
    /// The generated files are text files here: new scripts would make Unity compile during the tests.
    /// </summary>
    public class ScreenStackDialogScriptGeneratorTest
    {
        const string Folder = "Assets/ScreenStackDialogScriptGeneratorTest";
        const string FirstFile = Folder + "/Output/Sample/SampleFirst.txt";
        const string SecondFile = Folder + "/Output/Sample/SampleSecond.txt";

        static readonly ScreenStackDialogBaseClassInfo BaseClass = new() { TypeName = "Base", Namespace = "Product" };

        ScreenStackGenerateSettings settings;
        ScreenStackScriptTemplate template;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(Folder + "/Template");
            Directory.CreateDirectory(Folder + "/Output");
            File.WriteAllText(Folder + "/Template/First.txt", "#OUTPUT {{DIALOG_NAME}}First.txt\nFirst file of {{DIALOG_NAME}}\n");
            File.WriteAllText(Folder + "/Template/Second.txt", "#OUTPUT {{DIALOG_NAME}}Second.txt\nSecond file of {{DIALOG_NAME}}\n");
            AssetDatabase.Refresh();

            template = UnityEngine.ScriptableObject.CreateInstance<ScreenStackScriptTemplate>();
            template.InitializeDefaults("Test", Folder + "/Template");
            settings = UnityEngine.ScriptableObject.CreateInstance<ScreenStackGenerateSettings>();
            var serializedSettings = new SerializedObject(settings);
            serializedSettings.FindProperty("screenStackDialogScriptOutputDirectoryAsset").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<DefaultAsset>(Folder + "/Output");
            serializedSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(template);
            AssetDatabase.DeleteAsset(Folder);
        }

        // Only abstract ones. The dialogs of the product and of these tests inherit from the same class.
        [Test]
        public void BaseClasses_AreTheAbstractDialogClasses()
        {
            var baseClasses = ScreenStackDialogScriptGenerator.CollectBaseClasses();

            CollectionAssert.AreEqual(new[] { "ScreenStackBase" }, baseClasses.Where(x => x.Namespace.StartsWith("LighthouseExtends.")).Select(x => x.TypeName));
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

            ScreenStackDialogScriptGenerator.GenerateFiles("Sample", BaseClass, settings, template);

            Assert.AreEqual("First file of Sample\n", File.ReadAllText(FirstFile));
        }

        [TestCase("Product", "using UnityEngine;\nusing Product;\n")]
        [TestCase("UnityEngine", "using UnityEngine;\n")]
        [TestCase("", "using UnityEngine;\n")]
        public void GenerateFiles_WritesEveryUsingOnce(string baseClassNamespace, string expected)
        {
            File.WriteAllText(Folder + "/Template/First.txt", "#OUTPUT {{DIALOG_NAME}}First.txt\nusing UnityEngine;\nusing {{BASE_CLASS_NAMESPACE}};\n");
            var baseClass = new ScreenStackDialogBaseClassInfo { TypeName = "Base", Namespace = baseClassNamespace };

            ScreenStackDialogScriptGenerator.GenerateFiles("Sample", baseClass, settings, template);

            Assert.AreEqual(expected, File.ReadAllText(FirstFile));
        }

        // null: it must not ask.
        void Generate(Func<string[], bool> canOverwrite)
        {
            ScreenStackDialogScriptGenerator.GenerateFiles("Sample", BaseClass, settings, template, canOverwrite ?? (files =>
            {
                Assert.Fail($"Asked about {string.Join(", ", files)}");
                return false;
            }));
        }
    }
}
