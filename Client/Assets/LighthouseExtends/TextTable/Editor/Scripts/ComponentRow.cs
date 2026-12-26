using System;
using System.Collections.Generic;
using UnityEngine;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Represents one row in the TextTableEditorWindow table, corresponding to a single component with a text key.
    /// Holds the hierarchy path, text key, per-language text data, and tracks unsaved key changes via IsTextKeyDirty.
    /// </summary>
    [Obsolete("The TextTable window does not use this class any more. It will be removed in 2.0.0.")]
    public class ComponentRow
    {
        public readonly Component component;
        public readonly string hierarchyPath;
        public readonly Dictionary<string, string> langData;
        public readonly string placeholderText;
        public readonly ITextKeyComponentProvider provider;
        string savedTextKey;
        public string textKey;

        public ComponentRow(string hierarchyPath, string textKey, string placeholderText,
            Component component, ITextKeyComponentProvider provider, Dictionary<string, string> langData)
        {
            this.hierarchyPath = hierarchyPath;
            this.textKey = textKey;
            savedTextKey = textKey;
            this.placeholderText = placeholderText;
            this.component = component;
            this.provider = provider;
            this.langData = langData;
        }

        public bool IsTextKeyDirty => textKey != savedTextKey;

        public void MarkSaved()
        {
            savedTextKey = textKey;
        }
    }
}
