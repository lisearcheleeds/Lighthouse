using System.Linq;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    public class MissingTextTest
    {
        const string Header = "key\ttext\n";

        static readonly AssetEntry Home = new("Assets/Home.unity", "Home", "SceneHome", true);

        TextTableTestFolder folder;

        [SetUp]
        public void SetUp()
        {
            folder = new TextTableTestFolder(
                ("Global.en.tsv", Header + "Close\tClose\nCode\tCode\n"),
                ("Global.ja.tsv", Header + "Close\t閉じる\nCode\t\n"),
                ("SceneHome.en.tsv", Header + "Title\tHome\n"),
                ("SceneHome.ja.tsv", Header),
                ("SceneShop.en.tsv", Header + "Price\tPrice\n"),
                ("SceneShop.ja.tsv", Header + "Price\t価格\n"));
        }

        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        [Test]
        public void Find_ChecksEveryLanguage()
        {
            var missing = Find("Close", "Title", "Unknown", string.Empty);

            CollectionAssert.AreEqual(new[]
            {
                "Home|Root/Title|Title|ja|",
                "Home|Root/Unknown|Unknown|en, ja|",
                "Global||Code|ja|"
            }, missing);
        }

        [Test]
        public void Find_NamesTheOtherScope_ThatHasTheText()
        {
            CollectionAssert.Contains(Find("Price"), "Home|Root/Price|Price|en, ja|SceneShop");
        }

        [Test]
        public void Find_LooksAtTheUnsavedTexts()
        {
            var document = folder.LoadDocument();
            document.SetText("SceneHome", "ja", "Title", "ホーム");
            document.SetText("Global", "ja", "Code", "コード");

            Assert.IsEmpty(MissingText.Find(document, new[] { new MissingText.Reference(Home, "Root/Title", "Title") }));
        }

        string[] Find(params string[] textKeys)
        {
            var references = textKeys.Select(key => new MissingText.Reference(Home, $"Root/{key}", key)).ToList();
            return MissingText.Find(folder.LoadDocument(), references)
                .Select(m => $"{m.scope}|{m.hierarchyPath}|{m.textKey}|{m.languages}|{m.otherScopes}")
                .ToArray();
        }
    }
}
