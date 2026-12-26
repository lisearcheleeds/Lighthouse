using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Finds the components with a text key in a scene or prefab, through every ITextKeyComponentProvider of the project.
    /// Never opens, closes or changes the scenes that are open in the editor.
    /// </summary>
    static class TextKeyComponentFinder
    {
        /// <summary>
        /// One of every type that can be created without arguments. A test sets its own.
        /// </summary>
        public static IReadOnlyList<ITextKeyComponentProvider> Providers { get; set; } =
            TypeCache.GetTypesDerivedFrom<ITextKeyComponentProvider>()
                .Where(t => !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
                .Select(t => (ITextKeyComponentProvider)Activator.CreateInstance(t))
                .ToArray();

        public static bool HasProvider => 0 < Providers.Count;

        public static bool IsOpen(AssetEntry entry)
        {
            return !entry.isScene || SceneManager.GetSceneByPath(entry.assetPath).isLoaded;
        }

        /// <summary>
        /// Returns the components of a prefab, or of a scene that is open.
        /// </summary>
        public static List<TextKeyRow> FindRows(AssetEntry entry)
        {
            return FindRows(entry.isScene
                ? SceneManager.GetSceneByPath(entry.assetPath).GetRootGameObjects()
                : LoadPrefab(entry));
        }

        /// <summary>
        /// Reads the text keys of a scene or prefab. A scene that is not open is loaded in the background for it.
        /// </summary>
        public static List<(string hierarchyPath, string textKey)> ReadTextKeys(AssetEntry entry)
        {
            if (IsOpen(entry))
            {
                return ToTextKeys(FindRows(entry));
            }

            var scene = EditorSceneManager.OpenPreviewScene(entry.assetPath);
            try
            {
                return ToTextKeys(FindRows(scene.GetRootGameObjects()));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        static GameObject[] LoadPrefab(AssetEntry entry)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.assetPath);
            return prefab != null ? new[] { prefab } : throw new FileNotFoundException($"The prefab {entry.assetPath} cannot be loaded.");
        }

        static List<TextKeyRow> FindRows(GameObject[] roots)
        {
            return Providers
                .SelectMany(provider => roots
                    .SelectMany(provider.FindComponents)
                    .Select(c => new TextKeyRow(c, provider, GetHierarchyPath(c.transform))))
                .ToList();
        }

        static List<(string hierarchyPath, string textKey)> ToTextKeys(List<TextKeyRow> rows)
        {
            return rows.Select(r => (r.hierarchyPath, r.textKey)).ToList();
        }

        static string GetHierarchyPath(Transform transform)
        {
            return transform.parent == null ? transform.name : $"{GetHierarchyPath(transform.parent)}/{transform.name}";
        }
    }
}
