using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// EditorWindow that lists TextKeys duplicated across multiple TSV scopes.
    /// Opened by the Check Duplicates button in TextTableEditorWindow.
    /// </summary>
    public class DuplicateKeysWindow : EditorWindow
    {
        [SerializeField] List<DuplicateKey> duplicates = new();
        Vector2 scroll;

        void OnGUI()
        {
            EditorGUILayout.LabelField(
                $"{duplicates.Count} duplicate key(s) found across scopes:",
                EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            scroll = EditorGUILayout.BeginScrollView(scroll);

            foreach (var duplicate in duplicates)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(duplicate.key, EditorStyles.boldLabel);
                    EditorGUILayout.LabelField($"Scopes: {duplicate.scopes}", EditorStyles.miniLabel);
                }

                EditorGUILayout.Space(2);
            }

            EditorGUILayout.EndScrollView();
        }

        public static void Show(List<(string, HashSet<string>)> duplicates)
        {
            var window = GetWindow<DuplicateKeysWindow>(true, "Duplicate TextKeys", true);
            window.duplicates = duplicates
                .Select(d => new DuplicateKey { key = d.Item1, scopes = string.Join(", ", d.Item2.OrderBy(s => s)) })
                .ToList();
            window.minSize = new Vector2(440, 300);
        }

        [Serializable]
        class DuplicateKey
        {
            public string key;
            public string scopes;
        }
    }
}
