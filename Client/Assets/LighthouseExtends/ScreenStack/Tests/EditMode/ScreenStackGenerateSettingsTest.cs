using System.IO;
using LighthouseExtends.ScreenStack.Editor.ScriptableObject;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    public class ScreenStackGenerateSettingsTest
    {
        ScreenStackGenerateSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = UnityEngine.ScriptableObject.CreateInstance<ScreenStackGenerateSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void InitializeDefaults_AssignsTheTemplatesOfThePackage()
        {
            settings.InitializeDefaults();

            Assert.IsNotNull(settings.ScreenStackEntityFactoryTemplate);
            Assert.AreEqual(1, settings.ScreenStackScriptTemplates.Length);
            Assert.IsNotNull(settings.ScreenStackScriptTemplates[0]);
        }

        [TestCase("Assets")]
        [TestCase("Assets/Settings")]
        public void EntityFactoryFile_IsInTheSelectedFolder(string folder)
        {
            Assert.IsEmpty(settings.ScreenStackEntityFactoryFilePath);

            var serializedObject = new SerializedObject(settings);
            serializedObject.FindProperty("screenStackEntityFactoryDirectoryAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<DefaultAsset>(folder);
            serializedObject.ApplyModifiedPropertiesWithoutUndo();

            Assert.AreEqual(Path.GetFullPath($"{folder}/ScreenStackEntityFactory.g.cs"), settings.ScreenStackEntityFactoryFilePath);
        }
    }
}
