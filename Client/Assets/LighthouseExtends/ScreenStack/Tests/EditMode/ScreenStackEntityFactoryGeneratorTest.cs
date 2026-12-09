using System;
using System.Collections.Generic;
using System.IO;
using LighthouseExtends.ScreenStack.Editor.ScriptGenerator;
using NUnit.Framework;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    public class ScreenStackEntityFactoryGeneratorTest
    {
        const string Template = "namespace {{NAMESPACE}} { class {{CLASS_NAME}} {{{EXTRA_USINGS}}\n{{SWITCH_CASES}}\n} }";

        [Test]
        public void BuildContent_NoMappings_ReferencesNoProductTypes()
        {
            var content = ScreenStackEntityFactoryGenerator.BuildContent(
                Template, "Factory", "Product", new List<(Type Data, Type ScreenStack)>());

            Assert.AreEqual("namespace Product { class Factory {\n\n} }", content);
        }

        [Test]
        public void BuildContent_WithMapping_WritesCaseAndUsing()
        {
            var content = ScreenStackEntityFactoryGenerator.BuildContent(
                Template, "Factory", "Product", new List<(Type Data, Type ScreenStack)> { (typeof(Uri), typeof(Version)) });

            StringAssert.Contains("using System;", content);
            StringAssert.Contains("Uri d => CreateScreenStackEntityAsync<Version, Uri>(\"Version\", d, ct),", content);
        }

        [Test]
        public void HasErrorInFile_ErrorInGeneratedFile_ReturnsTrue()
        {
            var generated = Path.GetFullPath("Assets/Product/ScreenStackEntityFactory.g.cs");

            Assert.IsTrue(ScreenStackEntityFactoryGenerator.HasErrorInFile(
                new[] { "Assets/Other.cs", "Assets\\Product\\ScreenStackEntityFactory.g.cs" }, generated));
        }

        [Test]
        public void HasErrorInFile_ErrorsElsewhere_ReturnsFalse()
        {
            var generated = Path.GetFullPath("Assets/Product/ScreenStackEntityFactory.g.cs");

            Assert.IsFalse(ScreenStackEntityFactoryGenerator.HasErrorInFile(
                new[] { "Assets/Other.cs", null, string.Empty }, generated));
        }
    }
}
