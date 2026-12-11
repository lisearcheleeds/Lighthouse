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
        const string FailedContentHashKey = "LighthouseExtends.ScreenStack.ScreenStackEntityFactoryGenerator.FailedContentHash";
        const string RemovedPlaceholder = "{{EXTRA_USINGS}}";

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
            SessionState.EraseString(FailedContentHashKey);
            Generate();
        }

        [MenuItem("Lighthouse/Generate/Auto/Reset \"ScreenStackEntityFactory\" to empty")]
        static void ResetFromMenu()
        {
            SessionState.EraseString(FailedContentHashKey);
            if (!ResetToEmpty())
            {
                Debug.LogWarning("[ScreenStackEntityFactoryGenerator] ScreenStackGenerateSettings is not configured. Nothing to reset.");
            }
        }

        static void OnAssemblyCompilationFinished(string assemblyPath, CompilerMessage[] messages)
        {
            var settings = LoadSettings();
            if (settings == null || string.IsNullOrEmpty(settings.ScreenStackEntityFactoryFilePath) || settings.ScreenStackEntityFactoryTemplate == null)
            {
                return;
            }

            var errorFiles = messages.Where(m => m.type == CompilerMessageType.Error).Select(m => m.file);
            if (!HasErrorInFile(errorFiles, settings.ScreenStackEntityFactoryFilePath))
            {
                return;
            }

            var failedContent = File.ReadAllText(settings.ScreenStackEntityFactoryFilePath, Encoding.UTF8);
            if (failedContent == BuildEmptyContent(settings))
            {
                Debug.LogError(
                    "[ScreenStackEntityFactoryGenerator] The empty factory does not compile. " +
                    "Check ScreenStackEntityFactoryTemplate in ScreenStackGenerateSettings.");
                return;
            }

            // Remember what failed, so that Generate does not write the same content again and loop
            // reset -> regenerate -> fail when the content itself cannot compile (not only when a type is gone).
            SessionState.SetString(FailedContentHashKey, ComputeHash(failedContent));

            Debug.LogWarning(
                "[ScreenStackEntityFactoryGenerator] The generated factory failed to compile (a referenced type may have been deleted, renamed or moved). " +
                "It was reset to an empty factory and will be regenerated after the next successful compile.");
            ResetToEmpty();
        }

        internal static string ComputeHash(string content)
        {
            return Hash128.Compute(content).ToString();
        }

        // Reads the template file itself, not TextAsset.text. Right after a package update the scripts reload before
        // the changed template is reimported, so TextAsset.text can still hold the previous template's content.
        static string ReadTemplate(ScreenStackGenerateSettings settings)
        {
            var assetPath = AssetDatabase.GetAssetPath(settings.ScreenStackEntityFactoryTemplate);
            return File.ReadAllText(FileUtil.GetPhysicalPath(assetPath), Encoding.UTF8);
        }

        static string BuildEmptyContent(ScreenStackGenerateSettings settings)
        {
            return BuildContent(ReadTemplate(settings),
                settings.ScreenStackEntityFactoryClassName, settings.ScreenStackEntityFactoryNamespace,
                new List<(Type Data, Type ScreenStack)>());
        }

        // Writes the factory with no cases. It references only ScreenStack types, so it compiles regardless of product types.
        static bool ResetToEmpty()
        {
            var settings = LoadSettings();
            if (settings == null || string.IsNullOrEmpty(settings.ScreenStackEntityFactoryFilePath) || settings.ScreenStackEntityFactoryTemplate == null)
            {
                return false;
            }

            if (!WriteFile(BuildEmptyContent(settings), settings.ScreenStackEntityFactoryFilePath))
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

            var template = ReadTemplate(settings);
            if (template.Contains(RemovedPlaceholder))
            {
                Debug.LogError(
                    $"[ScreenStackEntityFactoryGenerator] The template still contains {RemovedPlaceholder}. " +
                    "Generated code now writes fully qualified type names, so remove the placeholder from the template.");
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
                if (!CanBeReferenced(dataType))
                {
                    Debug.LogWarning(
                        $"[ScreenStackEntityFactoryGenerator] {dataType.FullName} cannot be referenced from the generated factory " +
                        "(it is generic or declared inside a non-public type). Skipped.");
                    continue;
                }

                var screenStackType = allTypes.FirstOrDefault(t =>
                    t.IsClass && !t.IsAbstract &&
                    t.GetInterfaces().Any(i =>
                        i.IsGenericType &&
                        i.GetGenericTypeDefinition() == screenStackSetupOpenType &&
                        i.GetGenericArguments()[0] == dataType));

                if (screenStackType == null)
                {
                    Debug.LogWarning(
                        $"[ScreenStackEntityFactoryGenerator] No IScreenStackSetup implementation found for {dataType.FullName}. Skipped.");
                    continue;
                }

                if (!CanBeReferenced(screenStackType))
                {
                    Debug.LogWarning(
                        $"[ScreenStackEntityFactoryGenerator] {screenStackType.FullName} cannot be referenced from the generated factory " +
                        "(it is not public, is generic or is declared inside a non-public type). Skipped.");
                    continue;
                }

                mappings.Add((dataType, screenStackType));
            }

            // With no mappings, still rewrite an existing file so cases for deleted types are removed.
            if (mappings.Count == 0 && !File.Exists(settings.ScreenStackEntityFactoryFilePath))
            {
                return;
            }

            var content = BuildContent(template,
                settings.ScreenStackEntityFactoryClassName, settings.ScreenStackEntityFactoryNamespace, mappings);

            var failedContentHash = SessionState.GetString(FailedContentHashKey, string.Empty);
            if (failedContentHash == ComputeHash(content))
            {
                Debug.LogError(
                    "[ScreenStackEntityFactoryGenerator] The factory generated from the current types failed to compile last time, " +
                    "so it was not written again. Fix the types listed in the earlier compile errors; " +
                    "the factory is regenerated once the generated content changes.");
                return;
            }

            SessionState.EraseString(FailedContentHashKey);
            WriteContent(content, settings.ScreenStackEntityFactoryFilePath);
        }

        // A type can be named from the generated file when it and every declaring type are public, and it is not generic.
        internal static bool CanBeReferenced(Type type)
        {
            return type.IsVisible && !type.ContainsGenericParameters;
        }

        // global:: plus the full name, so nested types, types with the same simple name and moved namespaces all resolve without usings.
        internal static string ToSourceName(Type type)
        {
            return "global::" + type.FullName.Replace('+', '.');
        }

        internal static string BuildContent(string template, string className, string namespaceName,
            List<(Type Data, Type ScreenStack)> mappings)
        {
            var switchCases = string.Join("\n", mappings.Select(m =>
            {
                var dataName = ToSourceName(m.Data);
                var screenStackName = ToSourceName(m.ScreenStack);
                return $"                {dataName} d => CreateScreenStackEntityAsync<{screenStackName}, {dataName}>(\"{m.ScreenStack.Name}\", d, ct),";
            }));

            return template
                .Replace("{{NAMESPACE}}", namespaceName)
                .Replace("{{CLASS_NAME}}", className)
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
