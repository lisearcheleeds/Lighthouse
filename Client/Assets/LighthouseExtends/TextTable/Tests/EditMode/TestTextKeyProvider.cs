using System.Collections.Generic;
using LighthouseExtends.TextTable.Editor;
using UnityEditor;
using UnityEngine;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// Makes TextMesh a component with a text key, because this package has no such component of its own.
    /// The constructor has a parameter, so the window does not find this class in the projects that have these tests.
    /// Returns null instead of an empty string, because other providers may do that too.
    /// </summary>
    sealed class TestTextKeyProvider : ITextKeyComponentProvider
    {
        readonly string textKeyProperty;

        public TestTextKeyProvider(string textKeyProperty)
        {
            this.textKeyProperty = textKeyProperty;
        }

        public IEnumerable<Component> FindComponents(GameObject root)
        {
            return root.GetComponentsInChildren<TextMesh>(true);
        }

        public string GetTextKey(Component component)
        {
            var textKey = new SerializedObject(component).FindProperty(textKeyProperty).stringValue;
            return textKey.Length == 0 ? null : textKey;
        }

        public void SetTextKey(Component component, string textKey)
        {
            var serializedObject = new SerializedObject(component);
            serializedObject.FindProperty(textKeyProperty).stringValue = textKey;
            serializedObject.ApplyModifiedProperties();
        }

        public string GetPlaceholderText(Component component)
        {
            return component.name.StartsWith("Shop") ? null : component.name;
        }
    }
}
