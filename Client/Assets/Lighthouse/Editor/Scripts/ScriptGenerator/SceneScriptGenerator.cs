using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Lighthouse.Editor.ScriptableObject;
using Lighthouse.Scene.SceneBase;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEngine;
using Lighthouse;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Lighthouse.Editor.ScriptGenerator
{
    /// <summary>
    /// This is an EditorScript that generates the scene's script.
    ///
    /// Placeholders available in template files and #OUTPUT directives:
    /// {{NAMESPACE}}                    - Namespace of the output file
    /// {{SCENE_NAME}}                   - Scene name (e.g. Sample)
    /// {{SCENE_NAME_CAMEL}}             - Scene name in camelCase (e.g. sample)
    /// {{SCENE_FILE_NAME}}              - Scene file name (e.g. SampleScene / SampleModuleScene)
    /// {{SCENE_FILE_NAME_CAMEL}}        - Scene file name in camelCase (e.g. sampleScene)
    /// {{BASE_CLASS}}                   - Base class name
    /// {{BASE_CLASS_NAMESPACE}}         - Namespace of the base class
    /// {{SCENE_ID_TYPE}}               - SceneId type name (MainSceneId / ModuleSceneId)
    /// {{SCENE_ID_CLASS}}               - Generated SceneId class name
    /// {{GENERATED_SCENE_ID_NAMESPACE}} - Namespace of the generated SceneId class
    /// </summary>
    public static class SceneScriptGenerator
    {
        const string OutputDirective = "#OUTPUT ";

        public static bool IsCompiling => EditorApplication.isCompiling;

        public static bool HasCompileErrors()
        {
            if (EditorApplication.isCompiling)
            {
                return false;
            }

            var compiledNames = new HashSet<string>(
                CompilationPipeline.GetAssemblies(AssembliesType.Editor)
                    .Concat(CompilationPipeline.GetAssemblies(AssembliesType.Player))
                    .Select(a => a.name));

            var loadedNames = new HashSet<string>(AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name));

            return compiledNames.Any(name => !loadedNames.Contains(name));
        }

        public static GenerateBaseClassInfo[] CollectBaseClasses(SceneType sceneType)
        {
            var rootType = sceneType == SceneType.MainScene
                ? typeof(MainSceneBase)
                : typeof(ModuleSceneBase);

            return TypeCache.GetTypesDerivedFrom(rootType)
                .Append(rootType)
                .Where(t => t.IsAbstract)
                // Main scenes inherit MainSceneBase<TTransitionData>. The class without transition data is only its root.
                .Where(t => t != typeof(MainSceneBase))
                .Select(t => new GenerateBaseClassInfo
                {
                    TypeName = CleanTypeName(t.Name),
                    Namespace = t.Namespace ?? string.Empty,
                    IsGeneric = t.IsGenericTypeDefinition
                })
                .OrderBy(b => b.Namespace)
                .ThenBy(b => b.TypeName)
                .ToArray();
        }

        // The template that comes with the package for this type of scene, or -1 when the project uses only its own templates.
        internal static int FindDefaultTemplateIndex(GenerateSettings settings, SceneType sceneType)
        {
            var defaultPath = sceneType == SceneType.MainScene
                ? GenerateSettings.DefaultMainSceneTemplatePath
                : GenerateSettings.DefaultModuleSceneTemplatePath;

            return Array.FindIndex(settings.SceneScriptTemplates, t => t != null && AssetDatabase.GetAssetPath(t) == defaultPath);
        }

        public static void GenerateFiles(string sceneName, SceneType sceneType, GenerateBaseClassInfo generateBaseClass, GenerateSettings settings, SceneScriptTemplate template)
        {
            GenerateFiles(sceneName, sceneType, generateBaseClass, settings, template, _ => true);
        }

        // canOverwrite is called with the paths of the files that exist with another content. When it returns false, nothing is written.
        internal static void GenerateFiles(string sceneName, SceneType sceneType, GenerateBaseClassInfo generateBaseClass, GenerateSettings settings, SceneScriptTemplate template,
            Func<string[], bool> canOverwrite)
        {
            if (settings == null)
            {
                LHLogger.LogError("[SceneScriptGenerator] GenerateSettings is null.");
                return;
            }

            if (template == null)
            {
                LHLogger.LogError("[SceneScriptGenerator] SceneScriptTemplate is null.");
                return;
            }

            var outputRoot = settings.SceneScriptOutputDirectory;
            if (string.IsNullOrEmpty(outputRoot))
            {
                LHLogger.LogError("[SceneScriptGenerator] Output directory is not configured in GenerateSettings.");
                return;
            }

            var templateDirPath = template.TemplateDirectoryPath;
            if (string.IsNullOrEmpty(templateDirPath))
            {
                LHLogger.LogError("[SceneScriptGenerator] Template directory is not configured in SceneScriptTemplate.");
                return;
            }

            var sceneTypeName = sceneType == SceneType.MainScene ? "MainScene" : "ModuleScene";
            var sceneFileName = sceneType == SceneType.MainScene ? $"{sceneName}Scene" : $"{sceneName}ModuleScene";

            // Placeholders available in template files and #OUTPUT directives:
            // {{NAMESPACE}}                    - Namespace of the output file
            // {{SCENE_NAME}}                   - Scene name (e.g. Sample)
            // {{SCENE_NAME_CAMEL}}             - Scene name in camelCase (e.g. sample)
            // {{SCENE_FILE_NAME}}              - Scene file name (e.g. SampleScene / SampleModuleScene)
            // {{SCENE_FILE_NAME_CAMEL}}        - Scene file name in camelCase (e.g. sampleScene)
            // {{BASE_CLASS}}                   - Base class name
            // {{BASE_CLASS_NAMESPACE}}         - Namespace of the base class
            // {{SCENE_ID_TYPE}}               - SceneId type name (MainSceneId / ModuleSceneId)
            // {{SCENE_ID_CLASS}}               - Generated SceneId class name
            // {{GENERATED_SCENE_ID_NAMESPACE}} - Namespace of the generated SceneId class
            var replacements = new Dictionary<string, string>
            {
                { "{{NAMESPACE}}", $"{settings.ProductNameSpace}.View.Scene.{sceneTypeName}.{sceneName}" },
                { "{{SCENE_NAME}}", sceneName },
                { "{{SCENE_NAME_CAMEL}}", ToCamelCase(sceneName) },
                { "{{SCENE_FILE_NAME}}", sceneFileName },
                { "{{SCENE_FILE_NAME_CAMEL}}", ToCamelCase(sceneFileName) },
                { "{{BASE_CLASS}}", generateBaseClass.GetBaseClassExpression(sceneFileName, sceneName) },
                { "{{BASE_CLASS_NAMESPACE}}", generateBaseClass.Namespace },
                { "{{SCENE_ID_TYPE}}", sceneType == SceneType.MainScene ? "MainSceneId" : "ModuleSceneId" },
                {
                    "{{SCENE_ID_CLASS}}",
                    sceneType == SceneType.MainScene
                        ? settings.GeneratedMainSceneIdClassName
                        : settings.GeneratedModuleSceneIdClassName
                },
                { "{{GENERATED_SCENE_ID_NAMESPACE}}", settings.GeneratedSceneIdNamespace }
            };

            var outputAssetDir = $"{outputRoot}/{sceneTypeName}/{sceneName}";
            var templateFsDir = AssetPathToFsPath(templateDirPath);
            var txtFiles = Directory.GetFiles(templateFsDir, "*.txt", SearchOption.TopDirectoryOnly);
            var files = new List<(string AssetPath, string Content)>();

            foreach (var txtFilePath in txtFiles)
            {
                var allText = File.ReadAllText(txtFilePath, Encoding.UTF8);
                var firstNewlineIndex = allText.IndexOf('\n');
                if (firstNewlineIndex < 0)
                {
                    LHLogger.LogWarning($"[SceneScriptGenerator] Template '{Path.GetFileName(txtFilePath)}' is empty or has no newline. Skipping.");
                    continue;
                }

                var firstLine = allText.Substring(0, firstNewlineIndex).TrimEnd('\r');
                if (!firstLine.StartsWith(OutputDirective))
                {
                    LHLogger.LogWarning($"[SceneScriptGenerator] Template '{Path.GetFileName(txtFilePath)}' is missing '{OutputDirective}' directive on the first line. Skipping.");
                    continue;
                }

                var outputFileNamePattern = firstLine.Substring(OutputDirective.Length).Trim();
                var outputFileName = replacements.Aggregate(outputFileNamePattern, (current, pair) => current.Replace(pair.Key, pair.Value));
                var templateContent = allText.Substring(firstNewlineIndex + 1);
                if (templateContent.Length == 0)
                {
                    continue;
                }

                var content = replacements.Aggregate(templateContent, (current, pair) => current.Replace(pair.Key, pair.Value));
                files.Add(($"{outputAssetDir}/{outputFileName}", RemoveNeedlessUsings(content)));
            }

            var changedFiles = files.Where(file => HasOtherContent(file.AssetPath, file.Content)).Select(file => file.AssetPath).ToArray();
            if (0 < changedFiles.Length && !canOverwrite(changedFiles))
            {
                return;
            }

            Directory.CreateDirectory(AssetPathToFsPath(outputAssetDir));
            foreach (var (assetPath, content) in files)
            {
                WriteFile(content, assetPath);
            }

            LHLogger.Log($"[SceneScriptGenerator] Generated scene scripts for '{sceneName}' at {outputAssetDir}");
        }

        public static string GetTemplateValidationError(GenerateSettings settings)
        {
            if (settings.SceneScriptTemplates == null || settings.SceneScriptTemplates.Length == 0)
            {
                return "No scene script templates are configured in GenerateSettings.\n"
                       + "Please add at least one SceneScriptTemplate under \"Scene Script Templates\".";
            }

            return null;
        }

        public static string GetTemplateValidationError(SceneScriptTemplate template)
        {
            if (template == null)
            {
                return "Selected template is null.";
            }

            var dirPath = template.TemplateDirectoryPath;
            if (string.IsNullOrEmpty(dirPath))
            {
                return $"Template directory is not configured in \"{template.TemplateName}\".";
            }

            var fsDirPath = AssetPathToFsPath(dirPath);
            if (!Directory.Exists(fsDirPath))
            {
                return $"Template directory does not exist: {dirPath}";
            }

            var txtFiles = Directory.GetFiles(fsDirPath, "*.txt", SearchOption.TopDirectoryOnly);
            if (txtFiles.Length == 0)
            {
                return $"No .txt template files found in \"{dirPath}\".";
            }

            return null;
        }

        // A base class without a namespace, or in a namespace that the template uses anyway, leaves a line that the compiler rejects or warns about.
        static string RemoveNeedlessUsings(string content)
        {
            var usings = new HashSet<string> { "using ;" };
            return string.Join("\n", content.Split('\n').Where(line => !line.StartsWith("using ") || usings.Add(line.TrimEnd())));
        }

        static bool HasOtherContent(string assetPath, string content)
        {
            var fsPath = AssetPathToFsPath(assetPath);
            return File.Exists(fsPath) && File.ReadAllText(fsPath, Encoding.UTF8) != content;
        }

        static void WriteFile(string content, string assetPath)
        {
            var fsPath = AssetPathToFsPath(assetPath);
            if (HasOtherContent(assetPath, content))
            {
                LHLogger.LogWarning($"[SceneScriptGenerator] Overwriting: {Path.GetFileName(fsPath)}");
            }
            else if (File.Exists(fsPath))
            {
                return;
            }

            WriteAndImport(content, fsPath, assetPath);

            // While a new *LifetimeScope.cs is imported, VContainer replaces its content with an empty class
            // (see VContainerSettings.DisableScriptModifier). Put the generated code back.
            if (File.ReadAllText(fsPath, Encoding.UTF8) != content)
            {
                WriteAndImport(content, fsPath, assetPath);
            }
        }

        static void WriteAndImport(string content, string fsPath, string assetPath)
        {
            File.WriteAllText(fsPath, content, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        }

        static string AssetPathToFsPath(string assetPath)
        {
            if (assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                return Path.GetFullPath(Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length)));
            }

            if (assetPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
            {
                var info = PackageInfo.FindForAssetPath(assetPath);
                if (info != null)
                {
                    var relative = assetPath.Substring($"Packages/{info.name}/".Length);
                    return Path.GetFullPath(Path.Combine(info.resolvedPath, relative));
                }
            }

            return Path.GetFullPath(Path.Combine(Application.dataPath, assetPath));
        }

        // Remove generic arity suffix (e.g. "MainSceneBase`1" -> "MainSceneBase")
        static string CleanTypeName(string name)
        {
            var backtick = name.IndexOf('`');
            return backtick >= 0 ? name.Substring(0, backtick) : name;
        }

        static string ToCamelCase(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return s;
            }

            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }
    }
}
