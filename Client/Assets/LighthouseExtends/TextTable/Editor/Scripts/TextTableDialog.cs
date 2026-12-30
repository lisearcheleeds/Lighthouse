using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// The dialogs of the TextTable window.
    /// </summary>
    static class TextTableDialog
    {
        public static void Tell(string title, string message)
        {
            EditorUtility.DisplayDialog(title, message, "OK");
        }

        public static bool Confirm(string title, string message, string ok)
        {
            return EditorUtility.DisplayDialog(title, message, ok, "Cancel");
        }

        /// <summary>
        /// Returns 0 for the first button, 1 for Cancel and 2 for the alternative.
        /// </summary>
        public static int Choose(string title, string message, string ok, string alternative)
        {
            return EditorUtility.DisplayDialogComplex(title, message, ok, "Cancel", alternative);
        }

        /// <summary>
        /// A dialog with long texts may not fit on the screen.
        /// </summary>
        public static string Shorten(string text)
        {
            const int MaxLength = 60;
            return text.Length <= MaxLength ? text : text.Substring(0, MaxLength) + "…";
        }

        /// <summary>
        /// A dialog with many lines may not fit on the screen.
        /// </summary>
        public static string ToList(IReadOnlyCollection<string> items)
        {
            const int MaxLines = 10;
            var lines = items.Take(MaxLines).Select(item => $"  • {item}");
            return string.Join("\n", items.Count <= MaxLines ? lines : lines.Append($"  … and {items.Count - MaxLines} more"));
        }

        /// <summary>
        /// Unity asks here whether to save the open scenes with unsaved changes. Returns false when the user cancels.
        /// </summary>
        public static bool TrySaveOpenScenes()
        {
            return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }
    }
}
