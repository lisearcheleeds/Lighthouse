using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEditor;
using UnityEngine;

namespace Lighthouse.Editor.ScriptGenerator
{
    /// <summary>
    /// Writes one script for every *.txt template of a folder. Shared by the generators for scenes and for ScreenStack dialogs.
    /// The first line of a template is "#OUTPUT " and the name of the file.
    /// </summary>
    static class ScriptTemplateWriter
    {
        const string OutputDirective = "#OUTPUT ";

        /// <summary>
        /// canOverwrite is called with the paths of the files that exist with another content. When it returns false, nothing is written.
        /// </summary>
        public static bool Write(
            string templateAssetDir,
            string outputAssetDir,
            IReadOnlyDictionary<string, string> replacements,
            Func<string[], bool> canOverwrite)
        {
            var files = ReadTemplates(templateAssetDir, outputAssetDir, replacements);
            var changedFiles = files.Where(file => HasOtherContent(file.AssetPath, file.Content)).Select(file => file.AssetPath).ToArray();
            if (0 < changedFiles.Length && !canOverwrite(changedFiles))
            {
                return false;
            }

            Directory.CreateDirectory(AssetPathToFsPath(outputAssetDir));
            foreach (var (assetPath, content) in files)
            {
                WriteFile(content, assetPath);
            }

            return true;
        }

        public static string AssetPathToFsPath(string assetPath)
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

        static List<(string AssetPath, string Content)> ReadTemplates(
            string templateAssetDir,
            string outputAssetDir,
            IReadOnlyDictionary<string, string> replacements)
        {
            var files = new List<(string AssetPath, string Content)>();
            foreach (var templatePath in Directory.GetFiles(AssetPathToFsPath(templateAssetDir), "*.txt", SearchOption.TopDirectoryOnly))
            {
                var allText = File.ReadAllText(templatePath, Encoding.UTF8);
                var firstNewlineIndex = allText.IndexOf('\n');
                if (firstNewlineIndex < 0)
                {
                    LHLogger.LogWarning($"[ScriptTemplateWriter] Template '{Path.GetFileName(templatePath)}' is empty or has no newline. Skipping.");
                    continue;
                }

                var firstLine = allText.Substring(0, firstNewlineIndex).TrimEnd('\r');
                if (!firstLine.StartsWith(OutputDirective))
                {
                    LHLogger.LogWarning($"[ScriptTemplateWriter] Template '{Path.GetFileName(templatePath)}' is missing '{OutputDirective}' directive on the first line. Skipping.");
                    continue;
                }

                var templateContent = allText.Substring(firstNewlineIndex + 1);
                if (templateContent.Length == 0)
                {
                    continue;
                }

                var outputFileName = Replace(firstLine.Substring(OutputDirective.Length).Trim(), replacements);
                files.Add(($"{outputAssetDir}/{outputFileName}", RemoveNeedlessUsings(Replace(templateContent, replacements))));
            }

            return files;
        }

        static string Replace(string text, IReadOnlyDictionary<string, string> replacements)
        {
            return replacements.Aggregate(text, (current, pair) => current.Replace(pair.Key, pair.Value));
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
                LHLogger.LogWarning($"[ScriptTemplateWriter] Overwriting: {Path.GetFileName(fsPath)}");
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
    }
}
