using System;
using System.Collections.Generic;
using System.IO;
using LighthouseExtends.ScreenStack.Editor.ScriptGenerator;
using NUnit.Framework;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    public class ScreenStackEntityFactoryGeneratorTest
    {
        const string Template = "namespace {{NAMESPACE}} { class {{CLASS_NAME}} {\n{{SWITCH_CASES}}\n} }";

        [Test]
        public void BuildContent_NoMappings_ReferencesNoProductTypes()
        {
            var content = ScreenStackEntityFactoryGenerator.BuildContent(
                Template, "Factory", "Product", new List<(Type Data, Type ScreenStack)>());

            Assert.AreEqual("namespace Product { class Factory {\n\n} }", content);
        }

        [Test]
        public void BuildContent_WithMapping_WritesFullyQualifiedNamesWithoutUsings()
        {
            var content = ScreenStackEntityFactoryGenerator.BuildContent(
                Template, "Factory", "Product", new List<(Type Data, Type ScreenStack)> { (typeof(Uri), typeof(Version)) });

            StringAssert.DoesNotContain("using", content);
            StringAssert.Contains(
                "global::System.Uri d => CreateScreenStackEntityAsync<global::System.Version, global::System.Uri>(\"Version\", d, ct),",
                content);
        }

        [Test]
        public void BuildContent_NestedTypes_WritesDeclaringTypeInName()
        {
            var content = ScreenStackEntityFactoryGenerator.BuildContent(
                Template, "Factory", "Product",
                new List<(Type Data, Type ScreenStack)> { (typeof(NestedOwner.Data), typeof(NestedOwner.Dialog)) });

            StringAssert.Contains(
                "global::LighthouseExtends.ScreenStack.Tests.EditMode.ScreenStackEntityFactoryGeneratorTest.NestedOwner.Data d => " +
                "CreateScreenStackEntityAsync<global::LighthouseExtends.ScreenStack.Tests.EditMode.ScreenStackEntityFactoryGeneratorTest.NestedOwner.Dialog, " +
                "global::LighthouseExtends.ScreenStack.Tests.EditMode.ScreenStackEntityFactoryGeneratorTest.NestedOwner.Data>(\"Dialog\", d, ct),",
                content);
        }

        [Test]
        public void BuildContent_SameSimpleNameInTwoNamespaces_WritesDistinctNames()
        {
            var content = ScreenStackEntityFactoryGenerator.BuildContent(
                Template, "Factory", "Product", new List<(Type Data, Type ScreenStack)>
                {
                    (typeof(GeneratorTestFirst.SameNameData), typeof(GeneratorTestFirst.SameNameDialog)),
                    (typeof(GeneratorTestSecond.SameNameData), typeof(GeneratorTestSecond.SameNameDialog)),
                });

            StringAssert.Contains("global::LighthouseExtends.ScreenStack.Tests.EditMode.GeneratorTestFirst.SameNameData d =>", content);
            StringAssert.Contains("global::LighthouseExtends.ScreenStack.Tests.EditMode.GeneratorTestSecond.SameNameData d =>", content);
        }

        [Test]
        public void CanBeReferenced_PublicTypes_ReturnsTrue()
        {
            Assert.IsTrue(ScreenStackEntityFactoryGenerator.CanBeReferenced(typeof(Uri)));
            Assert.IsTrue(ScreenStackEntityFactoryGenerator.CanBeReferenced(typeof(NestedOwner.Data)));
        }

        [Test]
        public void CanBeReferenced_NestedInNonPublicType_ReturnsFalse()
        {
            Assert.IsFalse(ScreenStackEntityFactoryGenerator.CanBeReferenced(typeof(InternalOwner.Data)));
        }

        [Test]
        public void CanBeReferenced_GenericTypes_ReturnsFalse()
        {
            Assert.IsFalse(ScreenStackEntityFactoryGenerator.CanBeReferenced(typeof(GenericData<>)));
            Assert.IsFalse(ScreenStackEntityFactoryGenerator.CanBeReferenced(typeof(GenericOwner<>.Data)));
        }

        [Test]
        public void ComputeHash_SameContent_ReturnsSameHash()
        {
            Assert.AreEqual(
                ScreenStackEntityFactoryGenerator.ComputeHash("factory content"),
                ScreenStackEntityFactoryGenerator.ComputeHash("factory content"));
            Assert.AreNotEqual(
                ScreenStackEntityFactoryGenerator.ComputeHash("factory content"),
                ScreenStackEntityFactoryGenerator.ComputeHash("factory content 2"));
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

        // These types do not implement IScreenStackData / IScreenStackSetup, so the real generator never collects them.
        public class NestedOwner
        {
            public class Data
            {
            }

            public class Dialog
            {
            }
        }

        internal class InternalOwner
        {
            public class Data
            {
            }
        }

        public class GenericData<T>
        {
        }

        public class GenericOwner<T>
        {
            public class Data
            {
            }
        }
    }
}

namespace LighthouseExtends.ScreenStack.Tests.EditMode.GeneratorTestFirst
{
    public class SameNameData
    {
    }

    public class SameNameDialog
    {
    }
}

namespace LighthouseExtends.ScreenStack.Tests.EditMode.GeneratorTestSecond
{
    public class SameNameData
    {
    }

    public class SameNameDialog
    {
    }
}
