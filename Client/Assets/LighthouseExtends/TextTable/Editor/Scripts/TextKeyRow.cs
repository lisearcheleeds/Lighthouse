using System.Collections.Generic;
using UnityEngine;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// One component with a text key, as the TextTable window shows it.
    /// </summary>
    sealed class TextKeyRow
    {
        public readonly Component component;
        public readonly string hierarchyPath;
        public readonly string placeholderText;
        public readonly ITextKeyComponentProvider provider;

        /// <summary>
        /// The last key that the component had before its key was changed.
        /// </summary>
        public string typedKey;

        /// <summary>
        /// Texts that were typed for a key that is not saved yet, while the component has the key of other texts.
        /// </summary>
        public List<(string scope, string language, string text)> typedTexts = new();

        public string savedTextKey;
        public string textKey;

        public TextKeyRow(Component component, ITextKeyComponentProvider provider, string hierarchyPath)
        {
            this.component = component;
            this.provider = provider;
            this.hierarchyPath = hierarchyPath;
            placeholderText = provider.GetPlaceholderText(component) ?? string.Empty;
            savedTextKey = ReadTextKey();
            textKey = savedTextKey;
        }

        public bool IsTextKeyChanged => textKey != savedTextKey;

        /// <summary>
        /// Returns the key that the component has now. The provider may return null when there is none.
        /// </summary>
        public string ReadTextKey()
        {
            return provider.GetTextKey(component) ?? string.Empty;
        }
    }
}
