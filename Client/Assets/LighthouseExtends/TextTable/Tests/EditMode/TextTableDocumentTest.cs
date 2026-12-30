using System.Linq;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;
using UnityEngine;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    public class TextTableDocumentTest
    {
        const string Global = TextTableDocument.GlobalScope;
        const string Header = "key\ttext\n";

        TextTableTestFolder folder;

        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        [Test]
        public void TrySave_WritesTheChanges_OnTopOfWhatOthersWroteSince()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\nB\tb\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "new");
            folder.Write("Global.en.tsv", Header + "A\ta\nB\tother\nC\tc\n");

            Assert.IsTrue(document.TrySave(out _));

            Assert.AreEqual(Header + "A\tnew\nB\tother\nC\tc\n", folder.Read("Global.en.tsv"));
            Assert.IsFalse(document.HasChanges);
            Assert.AreEqual("other", document.GetText(Global, "en", "B"));
        }

        [Test]
        public void TrySave_ATextThatSomebodyElseChangedToo_NeedsADecision([Values] bool replace, [Values] bool isReadAgain)
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\nB\tb\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "mine");
            document.SetText(Global, "en", "B", "new");
            folder.Write("Global.en.tsv", Header + "A\ttheirs\nB\tb\n");
            if (isReadAgain)
            {
                document.Load(folder.path);
            }

            Assert.IsFalse(document.TrySave(out _));
            Assert.AreEqual(("A", "mine", "theirs"), document.Conflicts.Select(c => (c.target.key, c.text, c.savedText)).Single());
            Assert.AreEqual(Header + "A\ttheirs\nB\tb\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual("mine", document.GetText(Global, "en", "A"));

            document.ResolveConflicts(replace);
            Assert.IsTrue(document.TrySave(out _));

            var text = replace ? "mine" : "theirs";
            Assert.AreEqual(Header + $"A\t{text}\nB\tnew\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(text, document.GetText(Global, "en", "A"));
        }

        [Test]
        public void TrySave_ARemovedText_ThatSomebodyElseChanged_NeedsADecision([Values] bool isMoved)
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header), ("SceneHome.en.tsv", Header + "A\ta\n"));
            var document = folder.LoadDocument();
            document.RemoveKey("SceneHome", "A");
            if (isMoved)
            {
                document.SetText(Global, "en", "A", "a");
            }

            folder.Write("SceneHome.en.tsv", Header + "A\ttheirs\n");

            Assert.IsFalse(document.TrySave(out _));
            Assert.AreEqual("theirs", document.Conflicts.Single().savedText);
            Assert.AreEqual(Header + "A\ttheirs\n", folder.Read("SceneHome.en.tsv"));
        }

        [TestCase("A\tnew\n", TestName = "TrySave_NeedsNoDecision_WhenSomebodyElseMadeTheSameChange")]
        [TestCase("", TestName = "TrySave_NeedsNoDecision_WhenSomebodyElseRemovedTheText")]
        public void TrySave_NeedsNoDecision(string content)
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "new");
            folder.Write("Global.en.tsv", Header + content);

            Assert.IsTrue(document.TrySave(out _));

            Assert.AreEqual(Header + "A\tnew\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void TrySave_LeavesATextOfSomebodyElse_InACellThatWasOnlyClearedAgain([Values] bool isReadAgain)
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header), ("Global.ja.tsv", Header));
            var document = folder.LoadDocument();
            document.SetText(Global, "ja", "A", "あ");
            document.SetText(Global, "ja", "A", string.Empty);
            folder.Write("Global.ja.tsv", Header + "A\tア\n");
            if (isReadAgain)
            {
                document.Load(folder.path);
                Assert.IsFalse(document.HasChanges);
                Assert.AreEqual("ア", document.GetText(Global, "ja", "A"));
            }

            document.SetText(Global, "en", "B", "b");
            Assert.IsTrue(document.TrySave(out _));

            Assert.AreEqual(Header + "A\tア\n", folder.Read("Global.ja.tsv"));
            Assert.AreEqual("ア", document.GetText(Global, "ja", "A"));
        }

        [Test]
        public void Load_AnotherFolder_TakesTheChangesAlong()
        {
            using var other = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\nB\tb\n"), ("Global.ja.tsv", Header));
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "new");

            document.Load(other.path);

            CollectionAssert.AreEqual(new[] { "en", "ja" }, document.Languages);
            Assert.AreEqual("b", document.GetText(Global, "en", "B"));
            Assert.AreEqual("new", document.GetText(Global, "en", "A"));
            Assert.IsTrue(document.TrySave(out _));
            Assert.AreEqual(Header + "A\tnew\nB\tb\n", other.Read("Global.en.tsv"));
            Assert.AreEqual(Header + "A\ta\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void Load_KeepsARemovedKey_WhileThePathOfTheFolderIsBeingTyped()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\nB\tb\n"));
            var document = folder.LoadDocument();
            document.RemoveKey(Global, "A");

            document.Load(folder.GetPath("NoFolder"));
            document.Load(folder.path);

            Assert.IsNull(document.GetText(Global, "en", "A"));
            Assert.IsTrue(document.TrySave(out _));
            Assert.AreEqual(Header + "B\tb\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void Load_KeepsARemovedKey_WhileItsFileCannotBeRead()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\nB\tb\n"));
            var document = folder.LoadDocument();
            document.RemoveKey(Global, "A");

            using (folder.Lock("Global.en.tsv"))
            {
                document.Load(folder.path);
            }

            Assert.IsTrue(document.HasChanges);
            Assert.IsTrue(document.TrySave(out _));
            Assert.AreEqual(Header + "B\tb\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void TrySave_AScopeInAnotherCase_SharesTheFile()
        {
            // Windows and macOS would take home.en.tsv for the same file.
            folder = new TextTableTestFolder(("Home.en.tsv", Header + "A\ta\n"));
            var document = folder.LoadDocument();
            document.SetText("home", "en", "B", "b");

            Assert.IsTrue(document.TrySave(out _));

            CollectionAssert.AreEqual(new[] { "Home.en.tsv" }, folder.FileNames);
            Assert.AreEqual(Header + "A\ta\nB\tb\n", folder.Read("Home.en.tsv"));
        }

        [Test]
        public void TrySave_FilesInDifferentCase_AreOneTable()
        {
            folder = new TextTableTestFolder(("Scenehome.en.tsv", Header + "A\ta\n"), ("SceneHome.ko.tsv", Header));
            var document = folder.LoadDocument();
            document.SetText("SceneHome", "en", "B", "b");

            Assert.IsTrue(document.TrySave(out var error), error);

            CollectionAssert.AreEqual(new[] { "SceneHome.ko.tsv", "Scenehome.en.tsv" }, folder.FileNames);
            Assert.AreEqual(Header + "A\ta\nB\tb\n", folder.Read("Scenehome.en.tsv"));

            Assert.IsTrue(document.TryAddLanguage("ja", out error), error);
            Assert.IsTrue(document.TrySave(out error), error);
        }

        [Test]
        public void SetText_KeepsTheText_WhenTheFilesHaveNamesInDifferentCase()
        {
            // The scene home was renamed to Home before the language ko was added. 1.1.0 wrote the line without a text.
            folder = new TextTableTestFolder(
                ("Scenehome.en.tsv", Header + "A\ta\n"), ("Scenehome.ja.tsv", Header + "A\t\n"), ("SceneHome.ko.tsv", Header + "A\t가\n"));
            var document = folder.LoadDocument();

            document.SetText(document.FindScope("SceneHome", "ja", "A"), "ja", "A", "あ");
            Assert.IsTrue(document.TrySave(out _));

            Assert.AreEqual(Header + "A\tあ\n", folder.Read("Scenehome.ja.tsv"));
        }

        [Test]
        public void NamesInAnotherCase_AreTheSameScopeAndLanguage()
        {
            folder = new TextTableTestFolder(
                ("global.en.tsv", Header + "A\ta\n"), ("Scenehome.EN.tsv", Header + "B\tb\n"), ("SceneHome.ja.tsv", Header + "B\tび\n"));
            var document = folder.LoadDocument();

            Assert.AreEqual(2, document.Languages.Count);
            Assert.AreEqual(2, document.Scopes.Count());
            Assert.AreEqual(1, document.GetScopes("B").Count());
            CollectionAssert.AreEqual(new[] { "B" }, document.GetKeys("SCENEHOME"));
            Assert.AreEqual(Global, document.FindScope("SceneHome", "en", "A"));
            Assert.AreEqual("SceneHome", document.FindScope("SceneHome", "en", "B"));
            document.SetText("SceneHome", "en", "B", string.Empty);
            Assert.AreEqual(string.Empty, document.GetText("SceneHome", "en", "B"));
            document.SetText("SceneHome", "en", "B", "b");

            // Between two names of one table, a text does not move.
            document.RemoveKey("global", "A");
            document.SetText(Global, "en", "A", "a");
            Assert.IsFalse(document.HasChanges);
        }

        [Test]
        public void TrySave_ANewScope_GetsAFileForEveryLanguage_WithoutEmptyTexts()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header), ("Global.ja.tsv", Header));
            var document = folder.LoadDocument();
            document.SetText("SceneHome", "en", "Title", "Home");
            document.SetText("SceneHome", "ja", "Title", string.Empty);
            document.SetText("SceneShop", "en", "Shop", string.Empty);

            Assert.IsTrue(document.TrySave(out _));

            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ja.tsv", "SceneHome.en.tsv", "SceneHome.ja.tsv" }, folder.FileNames);
            Assert.AreEqual(Header + "Title\tHome\n", folder.Read("SceneHome.en.tsv"));
            Assert.AreEqual(Header, folder.Read("SceneHome.ja.tsv"));
        }

        [Test]
        public void TrySave_AClearedText_LeavesNoLine()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\nB\tb\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", string.Empty);

            Assert.AreEqual(string.Empty, document.GetText(Global, "en", "A"));
            Assert.IsTrue(document.TrySave(out _));

            Assert.AreEqual(Header + "B\tb\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void TrySave_WritesNothing_WhileAFileCannotBeRead()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"), ("Global.ja.tsv", Header + "A\tあ\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "new");

            using (folder.Lock("Global.ja.tsv"))
            {
                Assert.IsFalse(document.TrySave(out var error));
                StringAssert.Contains("Global.ja.tsv", error);
                Assert.AreEqual(Header + "A\ta\n", folder.Read("Global.en.tsv"));
            }

            Assert.AreEqual("new", document.GetText(Global, "en", "A"));
            Assert.IsTrue(document.HasChanges);
            Assert.IsTrue(document.TrySave(out _));
            Assert.AreEqual(Header + "A\tnew\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(Header + "A\tあ\n", folder.Read("Global.ja.tsv"));
        }

        [Test]
        public void Load_ReportsAFileThatCannotBeRead()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"), ("Global.ja.tsv", Header + "A\tあ\n"));
            TextTableDocument document;
            using (folder.Lock("Global.ja.tsv"))
            {
                document = folder.LoadDocument();
            }

            StringAssert.Contains("Global.ja.tsv", document.ReadErrors.Single());
            CollectionAssert.AreEqual(new[] { "en", "ja" }, document.Languages);

            document.Load(folder.path);

            Assert.IsEmpty(document.ReadErrors);
            Assert.AreEqual("あ", document.GetText(Global, "ja", "A"));
        }

        [Test]
        public void TrySave_AMovedText_IsNeverInNoFile()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header), ("SceneHome.en.tsv", Header + "A\ta\n"));
            var document = folder.LoadDocument();
            document.RemoveKey("SceneHome", "A");
            document.SetText(Global, "en", "A", "a");

            folder.RefuseWrites("Global.en.tsv");
            Assert.IsFalse(document.TrySave(out _));
            folder.AllowWrites("Global.en.tsv");

            Assert.AreEqual(Header + "A\ta\n", folder.Read("SceneHome.en.tsv"));
            Assert.IsTrue(document.TrySave(out _));
            Assert.AreEqual(Header + "A\ta\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(Header, folder.Read("SceneHome.en.tsv"));
        }

        [Test]
        public void TrySave_AfterAFailure_ATextCanBeTakenBack()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"), ("SceneHome.en.tsv", Header + "B\tb\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "new");
            document.RemoveKey("SceneHome", "B");

            folder.RefuseWrites("SceneHome.en.tsv");
            Assert.IsFalse(document.TrySave(out _));
            folder.AllowWrites("SceneHome.en.tsv");

            Assert.AreEqual(Header + "A\tnew\n", folder.Read("Global.en.tsv"));
            document.SetText(Global, "en", "A", "a");
            Assert.IsTrue(document.TrySave(out _));
            Assert.AreEqual(Header + "A\ta\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(Header, folder.Read("SceneHome.en.tsv"));
        }

        // Own scope: SceneHome. The files have these texts:
        //                 en      ja
        //   Global        G,Both  -       (Old is empty in SceneHome.ja: 1.1.0 wrote such lines)
        //   SceneHome     H,Both  Old
        //   SceneShop     S       Split
        [TestCase("H", "en", "SceneHome")]
        [TestCase("H", "ja", "SceneHome")]
        [TestCase("G", "en", "Global")]
        [TestCase("G", "ja", "Global")]
        [TestCase("S", "en", "SceneShop")]
        [TestCase("S", "ja", "SceneShop")]
        [TestCase("Both", "en", "SceneHome")]
        [TestCase("Split", "en", "Global")]
        [TestCase("Split", "ja", "SceneShop")]
        [TestCase("Old", "ja", "Global")]
        [TestCase("New", "en", "SceneHome")]
        public void FindScope(string key, string language, string expected)
        {
            folder = new TextTableTestFolder(
                ("Global.en.tsv", Header + "G\tg\nBoth\tg\nSplit\tg\nOld\tg\n"),
                ("Global.ja.tsv", Header),
                ("SceneHome.en.tsv", Header + "H\th\nBoth\th\n"),
                ("SceneHome.ja.tsv", Header + "Old\t\n"),
                ("SceneShop.en.tsv", Header + "S\ts\n"),
                ("SceneShop.ja.tsv", Header + "Split\ts\n"));

            Assert.AreEqual(expected, folder.LoadDocument().FindScope("SceneHome", language, key));
        }

        [Test]
        public void FindScope_AClearedText_StaysInItsScope()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\tglobal\nB\tglobal\n"), ("SceneHome.en.tsv", Header + "A\thome\n"));
            var document = folder.LoadDocument();

            document.SetText("SceneHome", "en", "A", string.Empty);
            document.SetText(Global, "en", "B", string.Empty);

            Assert.AreEqual("SceneHome", document.FindScope("SceneHome", "en", "A"));
            Assert.AreEqual(Global, document.FindScope("SceneHome", "en", "B"));
        }

        [Test]
        public void SetText_RemovesTheEmptyLineOfAnotherScope()
        {
            folder = new TextTableTestFolder(
                ("Global.en.tsv", Header + "A\ta\n"), ("Global.ja.tsv", Header),
                ("SceneHome.en.tsv", Header), ("SceneHome.ja.tsv", Header + "A\t\nB\t\n"));
            var document = folder.LoadDocument();

            document.SetText(Global, "ja", "A", "あ");
            Assert.IsTrue(document.TrySave(out _));

            Assert.AreEqual(Header + "A\tあ\n", folder.Read("Global.ja.tsv"));
            Assert.AreEqual(Header + "B\t\n", folder.Read("SceneHome.ja.tsv"));
        }

        [Test]
        public void SetText_WritesALineBreakAsTwoCharacters()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header));
            var document = folder.LoadDocument();

            document.SetText(Global, "en", "A", "1\r\n2\n3");
            Assert.IsTrue(document.TrySave(out _));

            Assert.AreEqual(Header + "A\t1\\n2\\n3\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void HasChanges_IsFalseAgain_WhenAChangeIsTakenBack()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"));
            var document = folder.LoadDocument();

            document.SetText(Global, "en", "A", "new");
            document.SetText(Global, "en", "B", "new");
            Assert.IsTrue(document.HasChanges);

            document.SetText(Global, "en", "A", "a");
            document.SetText(Global, "en", "B", string.Empty);
            Assert.IsFalse(document.HasChanges);
        }

        [Test]
        public void TryAddLanguage_CreatesAFileForEveryScope_AndKeepsTheChanges()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"), ("SceneHome.en.tsv", Header + "H\th\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "new");

            Assert.IsTrue(document.TryAddLanguage("ja", out _));

            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ja.tsv", "SceneHome.en.tsv", "SceneHome.ja.tsv" }, folder.FileNames);
            Assert.AreEqual(Header, folder.Read("Global.ja.tsv"));
            CollectionAssert.AreEqual(new[] { "en", "ja" }, document.Languages);
            Assert.AreEqual("new", document.GetText(Global, "en", "A"));
            Assert.AreEqual(Header + "A\ta\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void TryAddLanguage_TheFirstOne_CreatesTheGlobalFile()
        {
            folder = new TextTableTestFolder();
            var document = folder.LoadDocument();

            Assert.IsTrue(document.TryAddLanguage("en", out _));

            CollectionAssert.AreEqual(new[] { "Global.en.tsv" }, folder.FileNames);
        }

        [TestCase("")]
        [TestCase("en")]
        [TestCase("EN")]
        [TestCase("zh.hant")]
        [TestCase("../ja")]
        public void TryAddLanguage_RefusesACodeThatDoesNotWork(string language)
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\n"));
            var document = folder.LoadDocument();

            Assert.IsFalse(document.TryAddLanguage(language, out var error));

            Assert.IsNotEmpty(error);
            CollectionAssert.AreEqual(new[] { "Global.en.tsv" }, folder.FileNames);
            Assert.AreEqual(Header + "A\ta\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void Changes_SurviveAReloadOfTheScripts()
        {
            folder = new TextTableTestFolder(("Global.en.tsv", Header + "A\ta\nB\tb\nC\tc\n"));
            var document = folder.LoadDocument();
            document.SetText(Global, "en", "A", "new");
            document.SetText(Global, "en", "B", string.Empty);
            document.RemoveKey(Global, "C");

            // Unity serializes the document in the same way when it reloads the scripts.
            var restored = JsonUtility.FromJson<TextTableDocument>(JsonUtility.ToJson(document));
            restored.Load(folder.path);

            Assert.IsTrue(restored.HasChanges);
            Assert.AreEqual("new", restored.GetText(Global, "en", "A"));
            Assert.AreEqual(string.Empty, restored.GetText(Global, "en", "B"));
            Assert.IsNull(restored.GetText(Global, "en", "C"));
            Assert.IsTrue(restored.TrySave(out _));
            Assert.AreEqual(Header + "A\tnew\n", folder.Read("Global.en.tsv"));
        }
    }
}
