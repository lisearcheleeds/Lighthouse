using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lighthouse.Editor.ScriptGenerator;
using LighthouseExtends.ScreenStack.Editor.ScriptableObject;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace LighthouseExtends.ScreenStack.Editor.ScriptGenerator
{
    public class ScreenStackDialogBaseClassInfo
    {
        public string TypeName { get; set; }
        public string Namespace { get; set; }

        public string DropdownLabel => $"{TypeName}  ({Namespace})";
    }

    /// <summary>
    /// This is an EditorScript that generates the ScreenStack dialog script.
    ///
    /// Placeholders available in template files and #OUTPUT directives:
    /// {{NAMESPACE}}            - Namespace of the output file
    /// {{DIALOG_NAME}}          - Dialog name (e.g. Sample)
    /// {{DIALOG_NAME_CAMEL}}    - Dialog name in camelCase (e.g. sample)
    /// {{BASE_CLASS}}           - Base class name
    /// {{BASE_CLASS_NAMESPACE}} - Namespace of the base class
    /// </summary>
    public static class ScreenStackDialogScriptGenerator
    {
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

            var loadedNames =
                new HashSet<string>(AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name));

            return compiledNames.Any(name => !loadedNames.Contains(name));
        }

        public static ScreenStackDialogBaseClassInfo[] CollectBaseClasses()
        {
            var rootType = typeof(ScreenStackBase);

            return TypeCache.GetTypesDerivedFrom(rootType)
                .Append(rootType)
                .Where(t => t.IsAbstract)
                .Select(t => new ScreenStackDialogBaseClassInfo
                {
                    TypeName = t.Name,
                    Namespace = t.Namespace ?? string.Empty
                })
                .OrderBy(b => b.Namespace)
                .ThenBy(b => b.TypeName)
                .ToArray();
        }

        public static void GenerateFiles(string dialogName, ScreenStackDialogBaseClassInfo baseClass,
            ScreenStackGenerateSettings settings, ScreenStackScriptTemplate template)
        {
            GenerateFiles(dialogName, baseClass, settings, template, _ => true);
        }

        // canOverwrite is called with the paths of the files that exist with another content. When it returns false, nothing is written.
        internal static void GenerateFiles(string dialogName, ScreenStackDialogBaseClassInfo baseClass,
            ScreenStackGenerateSettings settings, ScreenStackScriptTemplate template, Func<string[], bool> canOverwrite)
        {
            if (settings == null)
            {
                Debug.LogError("[ScreenStackDialogScriptGenerator] ScreenStackGenerateSettings is null.");
                return;
            }

            if (template == null)
            {
                Debug.LogError("[ScreenStackDialogScriptGenerator] ScreenStackScriptTemplate is null.");
                return;
            }

            var outputRoot = settings.ScreenStackDialogScriptOutputDirectory;
            if (string.IsNullOrEmpty(outputRoot))
            {
                Debug.LogError(
                    "[ScreenStackDialogScriptGenerator] Output directory is not configured in ScreenStackGenerateSettings.");
                return;
            }

            var templateDirPath = template.TemplateDirectoryPath;
            if (string.IsNullOrEmpty(templateDirPath))
            {
                Debug.LogError("[ScreenStackDialogScriptGenerator] Template directory is not configured in ScreenStackScriptTemplate.");
                return;
            }

            var namespaceName = string.IsNullOrEmpty(settings.ScreenStackDialogScriptNamespace)
                ? dialogName
                : $"{settings.ScreenStackDialogScriptNamespace}.{dialogName}";

            // Placeholders available in template files and #OUTPUT directives:
            // {{NAMESPACE}}            - Namespace of the output file
            // {{DIALOG_NAME}}          - Dialog name (e.g. Sample)
            // {{DIALOG_NAME_CAMEL}}    - Dialog name in camelCase (e.g. sample)
            // {{BASE_CLASS}}           - Base class name
            // {{BASE_CLASS_NAMESPACE}} - Namespace of the base class
            var replacements = new Dictionary<string, string>
            {
                { "{{NAMESPACE}}", namespaceName },
                { "{{DIALOG_NAME}}", dialogName },
                { "{{DIALOG_NAME_CAMEL}}", ToCamelCase(dialogName) },
                { "{{BASE_CLASS}}", baseClass.TypeName },
                { "{{BASE_CLASS_NAMESPACE}}", baseClass.Namespace }
            };

            var outputAssetDir = $"{outputRoot}/{dialogName}";
            if (ScriptTemplateWriter.Write(templateDirPath, outputAssetDir, replacements, canOverwrite))
            {
                Debug.Log($"[ScreenStackDialogScriptGenerator] Generated dialog scripts for '{dialogName}' at {outputAssetDir}");
            }
        }

        public static string GetTemplateValidationError(ScreenStackGenerateSettings settings)
        {
            if (settings.ScreenStackScriptTemplates == null || settings.ScreenStackScriptTemplates.Length == 0)
            {
                return "No script templates are configured in ScreenStackGenerateSettings.\n"
                       + "Please add at least one ScreenStackScriptTemplate under \"ScreenStack Dialog Script Templates\".";
            }

            return null;
        }

        public static string GetTemplateValidationError(ScreenStackScriptTemplate template)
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

            var fsDirPath = ScriptTemplateWriter.AssetPathToFsPath(dirPath);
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
