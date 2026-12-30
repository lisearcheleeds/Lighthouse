using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lighthouse.Editor.Menu;
using Lighthouse.Editor.ScriptableObject;
using Lighthouse.Editor.ScriptGenerator;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace InstallCheck
{
    /// <summary>
    /// Follows the setup guide in an empty project: generates the settings, the scene ids and one scene
    /// for every base class that the scene script generator window offers.
    /// Generate and Verify run in separate Unity processes, because the generated scripts have to be compiled in between.
    /// </summary>
    public static class CoreCheck
    {
        const string ProductDir = "Assets/Product";
        const string ScriptDir = ProductDir + "/Scripts";
        const string GeneratedDir = ProductDir + "/LighthouseGenerated";
        const string ExpectedTypesFile = "InstallCheck.expected.txt";

        public static void Generate()
        {
            using var errors = new ErrorLogCheck();

            CreateFolder(ScriptDir);
            CreateFolder(GeneratedDir);

            var mainSceneBases = GetBaseClasses(SceneType.MainScene);
            var moduleSceneBases = GetBaseClasses(SceneType.ModuleScene);
            var mainSceneNames = mainSceneBases.Select((_, i) => $"Main{i}").ToArray();
            var moduleSceneNames = moduleSceneBases.Select((_, i) => $"Module{i}").ToArray();
            var launcher = new[] { CreateScene("Launcher") };
            var mainScenes = mainSceneNames.Select(name => CreateScene($"MainScene/{name}")).ToArray();
            var moduleScenes = moduleSceneNames.Select(name => CreateScene($"ModuleScene/{name}")).ToArray();

            // The scene list changes before the settings are filled in: nothing may be written then.
            EditorBuildSettings.scenes = launcher;
            var strayFiles = Directory.GetFiles("Assets", "*.g.cs", SearchOption.TopDirectoryOnly);
            Check(strayFiles.Length == 0, $"Scene ids were generated before GenerateSettings was filled in: {string.Join(", ", strayFiles)}");

            // Step 1 of the setup guide.
            var settings = LighthouseEditor.GetOrCreateSettings<GenerateSettings>();
            SetSettings(settings,
                ("productNameSpace", "Product"),
                ("mainSceneIdPrefix", "Product"),
                ("moduleSceneIdPrefix", "Product"),
                ("generatedFileDirectoryAsset", LoadFolder(GeneratedDir)),
                ("sceneScriptOutputDirectoryAsset", LoadFolder(ScriptDir)));

            // Step 6. Changing the scene list generates the scene ids. A project may have no module scenes.
            EditorBuildSettings.scenes = launcher.Concat(mainScenes).ToArray();
            EditorBuildSettings.scenes = launcher.Concat(mainScenes).Concat(moduleScenes).ToArray();
            Expect("Product.LighthouseGenerated.ProductMainSceneId");
            Expect("Product.LighthouseGenerated.ProductModuleSceneId");

            // Step 7. The scopes are checked too: VContainer writes an empty class without a namespace into new *LifetimeScope.cs files.
            Check(settings.SceneScriptTemplates.Length == 2, $"Two default scene templates expected, got {settings.SceneScriptTemplates.Length}.");
            for (var i = 0; i < mainSceneBases.Length; i++)
            {
                Debug.Log($"[InstallCheck] {mainSceneNames[i]}: {mainSceneBases[i].DropdownLabel}");
                SceneScriptGenerator.GenerateFiles(mainSceneNames[i], SceneType.MainScene, mainSceneBases[i], settings, settings.SceneScriptTemplates[0]);
                Expect($"Product.View.Scene.MainScene.{mainSceneNames[i]}.{mainSceneNames[i]}Scene");
                Expect($"Product.View.Scene.MainScene.{mainSceneNames[i]}.{mainSceneNames[i]}LifetimeScope");
            }

            for (var i = 0; i < moduleSceneBases.Length; i++)
            {
                Debug.Log($"[InstallCheck] {moduleSceneNames[i]}: {moduleSceneBases[i].DropdownLabel}");
                SceneScriptGenerator.GenerateFiles(moduleSceneNames[i], SceneType.ModuleScene, moduleSceneBases[i], settings, settings.SceneScriptTemplates[1]);
                Expect($"Product.View.Scene.ModuleScene.{moduleSceneNames[i]}.{moduleSceneNames[i]}ModuleScene");
                Expect($"Product.View.Scene.ModuleScene.{moduleSceneNames[i]}.{moduleSceneNames[i]}LifetimeScope");
            }

            AssetDatabase.SaveAssets();
        }

        public static void Verify()
        {
            using var errors = new ErrorLogCheck();

            // Unity does not call this method when the project has compile errors, so only the results are checked here.
            var product = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "Product");
            var missing = File.ReadAllLines(ExpectedTypesFile).Where(name => product.GetType(name) == null).ToArray();
            Check(missing.Length == 0, $"These types were not generated: {string.Join(", ", missing)}");

            CompileCheck.Verify();
        }

        public static void Expect(string typeName)
        {
            File.AppendAllLines(ExpectedTypesFile, new[] { typeName });
        }

        public static void Check(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception($"[InstallCheck] {message}");
            }
        }

        public static void CreateFolder(string path)
        {
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }

        public static DefaultAsset LoadFolder(string path)
        {
            return AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);
        }

        // Fills in the fields like the Inspector does.
        public static void SetSettings(UnityEngine.Object settings, params (string name, object value)[] values)
        {
            var serializedObject = new SerializedObject(settings);
            foreach (var (name, value) in values)
            {
                var property = serializedObject.FindProperty(name);
                Check(property != null, $"{settings.GetType().Name} has no field '{name}'.");
                if (value is string text)
                {
                    property.stringValue = text;
                }
                else
                {
                    property.objectReferenceValue = (UnityEngine.Object)value;
                }
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // The classes of Lighthouse itself, as listed by the window.
        static GenerateBaseClassInfo[] GetBaseClasses(SceneType sceneType)
        {
            var baseClasses = SceneScriptGenerator.CollectBaseClasses(sceneType);
            Check(baseClasses.Length > 0, $"No base class found for {sceneType}.");
            return baseClasses;
        }

        static EditorBuildSettingsScene CreateScene(string name)
        {
            var path = $"{ProductDir}/Scene/{name}.unity";
            CreateFolder(Path.GetDirectoryName(path));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Check(EditorSceneManager.SaveScene(scene, path), $"Could not save {path}.");
            return new EditorBuildSettingsScene(path, true);
        }

        // Error logs of the generators do not stop them, so they are collected here.
        public sealed class ErrorLogCheck : IDisposable
        {
            readonly List<string> errors = new();

            public ErrorLogCheck()
            {
                Application.logMessageReceived += OnLog;
            }

            public void Dispose()
            {
                Application.logMessageReceived -= OnLog;
                Check(errors.Count == 0, $"Errors were logged:\n{string.Join("\n", errors)}");
            }

            void OnLog(string condition, string stackTrace, LogType type)
            {
                if (type != LogType.Log && type != LogType.Warning)
                {
                    errors.Add(condition);
                }
            }
        }
    }
}
