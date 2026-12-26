using System;
using System.Linq;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LighthouseExtends.TextMeshPro.Tests.EditMode
{
    /// <summary>
    /// The TextTable window knows LHTextMeshPro only through ITextKeyComponentProvider.
    /// </summary>
    public class TextKeyComponentProviderTest
    {
        GameObject root;
        ITextKeyComponentProvider provider;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Root", typeof(Canvas));

            // Found the same way as in the window.
            provider = TypeCache.GetTypesDerivedFrom<ITextKeyComponentProvider>()
                .Where(t => !t.IsAbstract)
                .Select(t => (ITextKeyComponentProvider)Activator.CreateInstance(t))
                .Single(p => p.GetType().Assembly.GetName().Name == "LighthouseExtends.TextMeshPro.Editor");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        [Test]
        public void FindComponents_ReturnsAllChildren_IncludingInactiveOnes()
        {
            var active = CreateText("Active");
            var inactive = CreateText("Inactive");
            inactive.gameObject.SetActive(false);

            CollectionAssert.AreEquivalent(new[] { active, inactive }, provider.FindComponents(root));
        }

        [Test]
        public void SetTextKey_IsSerialized()
        {
            var component = CreateText("Text");
            Assert.AreEqual(string.Empty, provider.GetTextKey(component));

            provider.SetTextKey(component, "HomeTitle");

            Assert.AreEqual("HomeTitle", provider.GetTextKey(component));
            Assert.AreEqual("HomeTitle", new SerializedObject(component).FindProperty("textKey").stringValue);
        }

        [Test]
        public void GetPlaceholderText_ReturnsTheTextOfTheInspector()
        {
            var component = CreateText("Text");
            component.text = "Title";

            Assert.AreEqual("Title", provider.GetPlaceholderText(component));
        }

        LHTextMeshPro CreateText(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform);
            return child.AddComponent<LHTextMeshPro>();
        }
    }
}
