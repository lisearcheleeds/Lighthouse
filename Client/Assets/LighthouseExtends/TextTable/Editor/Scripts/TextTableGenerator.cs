using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Editor tool that moves the texts of all TextData.CreateTextData calls under Assets to the TSV files,
    /// and rewrites each call to a plain new TextData(...) constructor. The key is the category followed by the textKey.
    /// Only calls with static string literals can be processed. The scripts are written after the TSV files, so a text is never lost.
    /// </summary>
    public static class TextTableGenerator
    {
        [MenuItem("Lighthouse/TextTable/Generate TextTable raw from scripts")]
        public static void Generate()
        {
            var settings = LoadSettings();
            if (settings == null)
            {
                Debug.LogError("[TextTableGenerator] TextTableEditorSettings not found. Open the TextTable Editor window first.");
                return;
            }

            var tsvFolder = settings.AbsoluteTextTableFolderPath;
            if (!Directory.Exists(tsvFolder))
            {
                Debug.LogError($"[TextTableGenerator] TSV folder not found: '{tsvFolder}'. Check TextTableEditorSettings.");
                return;
            }

            Generate(Directory.GetFiles(Application.dataPath, "*.cs", SearchOption.AllDirectories), tsvFolder);
            AssetDatabase.Refresh();
        }

        internal static void Generate(IEnumerable<string> scriptPaths, string tsvFolder)
        {
            var document = new TextTableDocument();
            document.Load(tsvFolder);
            if (0 < document.ReadErrors.Count)
            {
                Debug.LogError($"[TextTableGenerator] Nothing was changed, because these TSV files cannot be read:\n{string.Join("\n", document.ReadErrors)}");
                return;
            }

            if (document.Languages.Count == 0)
            {
                Debug.LogError($"[TextTableGenerator] Nothing was changed, because there is no language yet: no TSV file in '{tsvFolder}'. " +
                               "Press Add Language in the TextTable Editor window, then run this again.");
                return;
            }

            var skipped = 0;
            var errors = 0;
            var scripts = new List<(EncodedTextFile file, TextDataCallConverter.Result result)>();
            foreach (var path in scriptPaths)
            {
                try
                {
                    if (!File.ReadAllText(path).Contains("CreateTextData"))
                    {
                        continue;
                    }

                    var file = EncodedTextFile.Read(path);
                    var result = TextDataCallConverter.Convert(file.Text, (category, key, text) => AddText(document, category, key, text));
                    scripts.Add((file, result));
                    skipped += result.messages.Count(m => m.isDynamicText);
                    errors += result.messages.Count(m => !m.isDynamicText);
                    foreach (var message in result.messages)
                    {
                        var text = $"[TextTableGenerator] {GetDisplayPath(path)}:{message.line} — {message.text}";
                        if (message.isDynamicText)
                        {
                            Debug.LogWarning(text);
                        }
                        else
                        {
                            Debug.LogError(text);
                        }
                    }
                }
                catch (Exception e)
                {
                    errors++;
                    Debug.LogError($"[TextTableGenerator] {GetDisplayPath(path)} was not changed: {e.Message}");
                }
            }

            // The scripts keep their texts until the TSV files have them.
            if (!document.TrySave(out var error))
            {
                Debug.LogError($"[TextTableGenerator] No script was changed, because the TSV files could not be saved:\n{error}");
                return;
            }

            var replaced = 0;
            foreach (var (file, result) in scripts.Where(s => 0 < s.result.replaced))
            {
                try
                {
                    file.Write(result.source);
                    replaced += result.replaced;
                }
                catch (Exception e)
                {
                    errors++;
                    Debug.LogError($"[TextTableGenerator] {GetDisplayPath(file.Path)} was not changed: {e.Message}");
                }
            }

            Debug.Log($"[TextTableGenerator] Complete — Replaced: {replaced}, Skipped (dynamic text): {skipped}, Errors: {errors}");
        }

        /// <summary>
        /// Adds a text to the unsaved changes of the document. Returns the reason when it cannot be added.
        /// </summary>
        static string AddText(TextTableDocument document, string category, string key, string text)
        {
            if (category.Length == 0 || 0 <= category.IndexOfAny(Path.GetInvalidFileNameChars()))
            {
                return $"The category '{category}' cannot be used as a file name.";
            }

            if (!TextTableTsvFile.IsValidKey(key) || text.Length == 0)
            {
                return $"The key '{key}' cannot be used, or its text is empty.";
            }

            // The text is only the first version: it may have been translated since, but in one language it is still the same.
            var texts = document.GetScopes(key)
                .SelectMany(s => document.GetTexts(s, key), (s, t) => (scope: s, language: t.Key, text: t.Value))
                .Where(t => !string.IsNullOrEmpty(t.text))
                .OrderByDescending(t => TextTableNameComparer.Names.Equals(t.scope, category))
                .ToList();
            if (0 < texts.Count && texts.All(t => t.text != TextTableTsvFile.EscapeLineBreaks(text)))
            {
                return $"The key '{key}' already has another text in {texts[0].scope}: '{texts[0].text}'. Change the textKey, or use the same text.";
            }

            // A key that is already in another table stays there.
            var scope = 0 < texts.Count ? texts[0].scope : category;
            foreach (var language in document.Languages.Where(language => texts.All(t => t.language != language)))
            {
                document.SetText(scope, language, key, text);
            }

            return null;
        }

        static TextTableEditorSettings LoadSettings()
        {
            var guids = AssetDatabase.FindAssets($"t:{nameof(TextTableEditorSettings)}");
            if (guids.Length == 0) { return null; }
            return AssetDatabase.LoadAssetAtPath<TextTableEditorSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        static string GetDisplayPath(string path)
        {
            var assetPath = FileUtil.GetProjectRelativePath(path.Replace('\\', '/'));
            return string.IsNullOrEmpty(assetPath) ? path : assetPath;
        }
    }
}
