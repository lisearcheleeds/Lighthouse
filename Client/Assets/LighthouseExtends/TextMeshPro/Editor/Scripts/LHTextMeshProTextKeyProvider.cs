using System.Collections.Generic;
using LighthouseExtends.TextTable.Editor;
using UnityEditor;
using UnityEngine;

namespace LighthouseExtends.TextMeshPro.Editor
{
    /// <summary>
    /// Lists LHTextMeshPro components in the TextTable window.
    /// </summary>
    sealed class LHTextMeshProTextKeyProvider : ITextKeyComponentProvider
    {
        const string TextKeyProperty = "textKey";
        const string TextProperty = "m_text";

        public IEnumerable<Component> FindComponents(GameObject root)
        {
            return root.GetComponentsInChildren<LHTextMeshPro>(true);
        }

        public string GetTextKey(Component component)
        {
            using var serializedObject = new SerializedObject(component);
            return serializedObject.FindProperty(TextKeyProperty).stringValue;
        }

        public void SetTextKey(Component component, string textKey)
        {
            using var serializedObject = new SerializedObject(component);
            serializedObject.FindProperty(TextKeyProperty).stringValue = textKey;
            serializedObject.ApplyModifiedProperties();
        }

        public string GetPlaceholderText(Component component)
        {
            using var serializedObject = new SerializedObject(component);
            return serializedObject.FindProperty(TextProperty).stringValue;
        }
    }
}
