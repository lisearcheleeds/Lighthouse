using System;
using System.Collections.Generic;
using System.IO;
using LighthouseExtends.ScreenStack.Editor.ScriptGenerator;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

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

        // With a Managed Stripping Level above Minimal, a player can lack a constructor without [Inject].
        [Test]
        public void BuildContent_DefaultTemplate_KeepsTheConstructor()
        {
            var template = AssetDatabase.LoadAssetAtPath<TextAsset>(
                $"{ScreenStackEditorPaths.PackageBasePath}/Editor/Scripts/ScriptGenerator/ScreenStackEntityFactoryTemplate.txt").text;

            var content = ScreenStackEntityFactoryGenerator.BuildContent(template, "Factory", "Product", new List<(Type Data, Type ScreenStack)>());

            StringAssert.IsMatch(@"\[Inject\]\s+public Factory\(", content);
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
        public void FindScreenStackType_ForTheDataOfABaseClass_ReturnsTheBaseClass()
        {
            var types = new[] { typeof(DerivedDialog), typeof(NestedOwner.Dialog), typeof(BaseDialog) };

            Assert.AreEqual(typeof(BaseDialog), ScreenStackEntityFactoryGenerator.FindScreenStackType(types, typeof(Uri)));
            Assert.AreEqual(typeof(DerivedDialog), ScreenStackEntityFactoryGenerator.FindScreenStackType(types, typeof(Version)));
            Assert.IsNull(ScreenStackEntityFactoryGenerator.FindScreenStackType(types, typeof(Exception)));
        }

        // The generated code can name only the second one. The first one is still reported when there is no other.
        [Test]
        public void FindScreenStackType_PrefersATypeThatCanBeReferenced()
        {
            Assert.AreEqual(
                typeof(IntDialog),
                ScreenStackEntityFactoryGenerator.FindScreenStackType(new[] { typeof(GenericDialog<>), typeof(IntDialog) }, typeof(Uri)));
            Assert.AreEqual(
                typeof(GenericDialog<>),
                ScreenStackEntityFactoryGenerator.FindScreenStackType(new[] { typeof(GenericDialog<>) }, typeof(Uri)));
        }

        // The compiler refuses a case that an earlier case matches already.
        [Test]
        public void AddMapping_PutsADataClassBeforeItsBaseClass()
        {
            var mappings = new List<(Type Data, Type ScreenStack)>();
            foreach (var dataType in new[] { typeof(Uri), typeof(SystemException), typeof(ArgumentNullException), typeof(ArgumentException), typeof(Version) })
            {
                ScreenStackEntityFactoryGenerator.AddMapping(mappings, dataType, typeof(NestedOwner.Dialog));
            }

            CollectionAssert.AreEqual(
                new[] { typeof(Uri), typeof(ArgumentNullException), typeof(ArgumentException), typeof(SystemException), typeof(Version) },
                mappings.ConvertAll(m => m.Data));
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

        // These types do not implement IScreenStackData / IScreenStack, so the real generator never collects them.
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

        public class BaseDialog : IScreenStackSetup<Uri>
        {
            public void Setup(Uri screenStackData)
            {
            }
        }

        public class DerivedDialog : BaseDialog, IScreenStackSetup<Version>
        {
            public void Setup(Version screenStackData)
            {
            }
        }

        public class GenericDialog<T> : IScreenStackSetup<Uri>
        {
            public void Setup(Uri screenStackData)
            {
            }
        }

        public class IntDialog : GenericDialog<int>
        {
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
