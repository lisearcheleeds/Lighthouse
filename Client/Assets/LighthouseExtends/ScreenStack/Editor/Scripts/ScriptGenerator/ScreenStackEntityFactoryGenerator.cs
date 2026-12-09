using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using LighthouseExtends.ScreenStack.Editor.ScriptableObject;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Compilation;
using UnityEngine;

namespace LighthouseExtends.ScreenStack.Editor.ScriptGenerator
{
    /// <summary>
    /// Generates the IScreenStackEntityFactory switch from IScreenStackData / IScreenStackSetup implementations after each script reload.
    /// If the generated file fails to compile (a referenced type was deleted, renamed or moved), it is reset to an empty factory
    /// so the project compiles again, and the next script reload regenerates it from the current types.
    /// </summary>
    public static class ScreenStackEntityFactoryGenerator
    {
        const string SettingsDefaultAssetPath = "Assets/Settings/ScreenStackGenerateSettings.asset";

        [DidReloadScripts]
        static void OnScriptsReloaded()
        {
            Generate();
        }

        // This editor assembly does not depend on the generated file, so it stays loaded while the product assembly fails to compile.
        [InitializeOnLoadMethod]
        static void RegisterCompilationHook()
        {
            CompilationPipeline.assemblyCompilationFinished -= OnAssemblyCompilationFinished;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompilationFinished;
        }

        [MenuItem("Lighthouse/Generate/Auto/Generate \"ScreenStackEntityFactory\" manually")]
        static void GenerateFromMenu()
        {
            Generate();
        }

        [MenuItem("Lighthouse/Generate/Auto/Reset \"ScreenStackEntityFactory\" to empty")]
        static void ResetFromMenu()
        {
            if (!ResetToEmpty())
            {
                Debug.LogWarning("[ScreenStackEntityFactoryGenerator] ScreenStackGenerateSettings is not configured. Nothing to reset.");
            }
        }

        static void OnAssemblyCompilationFinished(string assemblyPath, CompilerMessage[] messages)
        {
            var settings = LoadSettings();
            if (settings == null || string.IsNullOrEmpty(settings.ScreenStackEntityFactoryFilePath))
            {
                return;
            }

            var errorFiles = messages.Where(m => m.type == CompilerMessageType.Error).Select(m => m.file);
            if (!HasErrorInFile(errorFiles, settings.ScreenStackEntityFactoryFilePath))
            {
                return;
            }

            Debug.LogWarning(
                "[ScreenStackEntityFactoryGenerator] The generated factory refers to types that no longer exist. " +
                "It was reset to an empty factory and will be regenerated after the next successful compile.");
            ResetToEmpty();
        }

        // Writes the factory with no cases. It references only ScreenStack types, so it compiles regardless of product types.
        static bool ResetToEmpty()
        {
            var settings = LoadSettings();
            if (settings == null || string.IsNullOrEmpty(settings.ScreenStackEntityFactoryFilePath) || settings.ScreenStackEntityFactoryTemplate == null)
            {
                return false;
            }

            var content = BuildContent(settings.ScreenStackEntityFactoryTemplate.text,
                settings.ScreenStackEntityFactoryClassName, settings.ScreenStackEntityFactoryNamespace,
                new List<(Type Data, Type ScreenStack)>());
            if (!WriteFile(content, settings.ScreenStackEntityFactoryFilePath))
            {
                return true;
            }

            // Importing from inside a compilation callback is not allowed; refresh after it returns.
            EditorApplication.delayCall += AssetDatabase.Refresh;
            return true;
        }

        internal static bool HasErrorInFile(IEnumerable<string> errorFiles, string filePath)
        {
            var target = NormalizePath(filePath);
            return errorFiles.Any(f => !string.IsNullOrEmpty(f) && NormalizePath(f) == target);
        }

        static string NormalizePath(string path)
        {
            return Path.GetFullPath(path).Replace('\\', '/').ToLowerInvariant();
        }

        [MenuItem("Lighthouse/Settings/ScreenStackGenerateSettings")]
        static void ShowSettings()
        {
            var settings = LoadOrCreateSettings();
            if (settings != null)
            {
                Selection.activeObject = settings;
            }
        }

        static void Generate()
        {
            var settings = LoadSettings();
            if (settings == null || string.IsNullOrEmpty(settings.ScreenStackEntityFactoryFilePath))
            {
                return;
            }

            if (settings.ScreenStackEntityFactoryTemplate == null)
            {
                Debug.LogWarning(
                    "[ScreenStackEntityFactoryGenerator] Template is not assigned in ScreenStackGenerateSettings.");
                return;
            }

            var screenStackDataInterface = typeof(IScreenStackData);
            var screenStackSetupOpenType = typeof(IScreenStackSetup<>);

            var allTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(SafeGetTypes)
                .ToArray();

            var dataTypes = allTypes
                .Where(t => t.IsClass && !t.IsAbstract && (t.IsPublic || t.IsNestedPublic) && screenStackDataInterface.IsAssignableFrom(t))
                .ToArray();

            var mappings = new List<(Type Data, Type ScreenStack)>();

            foreach (var dataType in dataTypes)
            {
                var screenStackType = allTypes.FirstOrDefault(t =>
                    t.IsClass && !t.IsAbstract &&
                    t.GetInterfaces().Any(i =>
                        i.IsGenericType &&
                        i.GetGenericTypeDefinition() == screenStackSetupOpenType &&
                        i.GetGenericArguments()[0] == dataType));

                if (screenStackType == null)
                {
                    Debug.LogWarning(
                        $"[ScreenStackEntityFactoryGenerator] No IScreenStackSetup implementation found for {dataType.Name}. Skipped.");
                    continue;
                }

                mappings.Add((dataType, screenStackType));
            }

            // With no mappings, still rewrite an existing file so cases for deleted types are removed.
            if (mappings.Count == 0 && !File.Exists(settings.ScreenStackEntityFactoryFilePath))
            {
                return;
            }

            var content = BuildContent(settings.ScreenStackEntityFactoryTemplate.text,
                settings.ScreenStackEntityFactoryClassName, settings.ScreenStackEntityFactoryNamespace, mappings);
            WriteContent(content, settings.ScreenStackEntityFactoryFilePath);
        }

        internal static string BuildContent(string template, string className, string namespaceName,
            List<(Type Data, Type ScreenStack)> mappings)
        {
            var extraNamespaces = mappings
                .SelectMany(m => new[] { m.Data.Namespace, m.ScreenStack.Namespace })
                .Where(ns => !string.IsNullOrEmpty(ns) && ns != namespaceName)
                .Distinct()
                .OrderBy(ns => ns)
                .ToArray();

            var extraUsings = extraNamespaces.Length > 0
                ? "\n" + string.Join("\n", extraNamespaces.Select(ns => $"using {ns};"))
                : string.Empty;

            var switchCases = string.Join("\n", mappings.Select(m =>
                $"                {m.Data.Name} d => CreateScreenStackEntityAsync<{m.ScreenStack.Name}, {m.Data.Name}>(\"{m.ScreenStack.Name}\", d, ct),"));

            return template
                .Replace("{{NAMESPACE}}", namespaceName)
                .Replace("{{CLASS_NAME}}", className)
                .Replace("{{EXTRA_USINGS}}", extraUsings)
                .Replace("{{SWITCH_CASES}}", switchCases)
                .Replace("\r\n", "\n");
        }

        static void WriteContent(string content, string filePath)
        {
            if (!WriteFile(content, filePath))
            {
                return;
            }

            var assetPath = "Assets" + filePath.Substring(Application.dataPath.Length).Replace('\\', '/');
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();
            Debug.Log("[ScreenStackEntityFactoryGenerator] Generated.");
        }

        // Returns false when the file already has the same content.
        static bool WriteFile(string content, string filePath)
        {
            var directoryPath = Path.GetDirectoryName(filePath);
            if (!Directory.Exists(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            if (File.Exists(filePath))
            {
                var existing = File.ReadAllText(filePath, Encoding.UTF8);
                if (existing == content)
                {
                    return false;
                }
            }

            File.WriteAllText(filePath, content, new UTF8Encoding(false));
            return true;
        }

        static IEnumerable<Type> SafeGetTypes(System.Reflection.Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch
            {
                return Array.Empty<Type>();
            }
        }

        static ScreenStackGenerateSettings LoadOrCreateSettings()
        {
            var settings = LoadSettings();
            if (settings != null)
            {
                return settings;
            }

            var fsDirPath = Path.Combine(Application.dataPath, "Settings");
            if (!Directory.Exists(fsDirPath))
            {
                Directory.CreateDirectory(fsDirPath);
                AssetDatabase.Refresh();
            }

            settings = UnityEngine.ScriptableObject.CreateInstance<ScreenStackGenerateSettings>();
            AssetDatabase.CreateAsset(settings, SettingsDefaultAssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return settings;
        }

        static ScreenStackGenerateSettings LoadSettings()
        {
            var guids = AssetDatabase.FindAssets($"t:{nameof(ScreenStackGenerateSettings)}");
            if (guids.Length == 0)
            {
                return null;
            }

            if (guids.Length > 1)
            {
                Debug.LogWarning(
                    $"[ScreenStackEntityFactoryGenerator] Multiple {nameof(ScreenStackGenerateSettings)} found. Using the first one.");
            }

            var path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return (ScreenStackGenerateSettings)AssetDatabase.LoadAssetAtPath(path,
                typeof(ScreenStackGenerateSettings));
        }
    }
}
