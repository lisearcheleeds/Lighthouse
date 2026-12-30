using System;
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
        /// <summary>
        /// Takes the title of a dialog and returns the number of the button. A test sets this, because a dialog waits for a user.
        /// </summary>
        public static Func<string, int> answer;

        public static void Tell(string title, string message)
        {
            if (answer != null)
            {
                answer(title);
            }
            else
            {
                EditorUtility.DisplayDialog(title, message, "OK");
            }
        }

        public static bool Confirm(string title, string message, string ok)
        {
            return answer != null ? answer(title) == 0 : EditorUtility.DisplayDialog(title, message, ok, "Cancel");
        }

        /// <summary>
        /// Returns 0 for the first button, 1 for Cancel and 2 for the alternative.
        /// </summary>
        public static int Choose(string title, string message, string ok, string alternative)
        {
            return answer != null ? answer(title) : EditorUtility.DisplayDialogComplex(title, message, ok, "Cancel", alternative);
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
            return answer != null ? answer("Save Open Scenes") == 0 : EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        }
    }
}
