using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// EditorWindow that lists the text keys without a text, and the languages in which the text is missing.
    /// Opened by the Check Missing button in TextTableEditorWindow.
    /// </summary>
    public class MissingKeysWindow : EditorWindow
    {
        [SerializeField] List<MissingText> missingTexts = new();
        Vector2 scroll;

        void OnGUI()
        {
            EditorGUILayout.LabelField($"{missingTexts.Count} text key(s) without a text found:", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            scroll = EditorGUILayout.BeginScrollView(scroll);

            foreach (var missing in missingTexts)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField($"Scope: {missing.scope}", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField($"Path:  {(string.IsNullOrEmpty(missing.hierarchyPath) ? "(not used by a component)" : missing.hierarchyPath)}", EditorStyles.miniLabel);
                    EditorGUILayout.LabelField($"Key:   {missing.textKey}", EditorStyles.miniLabel);
                    EditorGUILayout.LabelField($"No text in: {(string.IsNullOrEmpty(missing.languages) ? "any language" : missing.languages)}", EditorStyles.miniLabel);

                    if (!string.IsNullOrEmpty(missing.otherScopes))
                    {
                        EditorGUILayout.LabelField($"Has a text in another scope: {missing.otherScopes}", EditorStyles.miniLabel);
                    }
                }

                EditorGUILayout.Space(2);
            }

            EditorGUILayout.EndScrollView();
        }

        public static void Show(List<(string, string, string)> missingRefs)
        {
            Show(missingRefs.Select(m => new MissingText { scope = m.Item1, hierarchyPath = m.Item2, textKey = m.Item3 }).ToList());
        }

        internal static void Show(List<MissingText> missingTexts)
        {
            var window = GetWindow<MissingKeysWindow>(true, "Missing Texts", true);
            window.missingTexts = missingTexts;
            window.minSize = new Vector2(520, 300);
        }
    }
}
