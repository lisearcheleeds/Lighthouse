using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// A save must change the lines of the edited keys and nothing else.
    /// </summary>
    public class TextTableTsvFileTest
    {
        TextTableTestFolder folder;

        [SetUp]
        public void SetUp()
        {
            folder = new TextTableTestFolder();
        }

        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        [TestCase("key\ttext\nA\ta\nB\tb\n", "key\ttext\nA\tnew\nB\tb\n", TestName = "SetText_KeepsTheOrder")]
        [TestCase("key\ttext\r\nA\ta\r\nB\tb\r\n", "key\ttext\r\nA\tnew\r\nB\tb\r\n", TestName = "SetText_KeepsWindowsLineEnds")]
        [TestCase("key\ttext\nA\ta\r\nB\tb\n", "key\ttext\nA\tnew\r\nB\tb\n", TestName = "SetText_KeepsMixedLineEnds")]
        [TestCase("key\ttext\nA\ta", "key\ttext\nA\tnew", TestName = "SetText_KeepsAMissingLastLineEnd")]
        [TestCase("key\ttext\nno tab\n\n\tno key\nA\ta\n", "key\ttext\nno tab\n\n\tno key\nA\tnew\n", TestName = "SetText_KeepsLinesThatAreNoTexts")]
        [TestCase("key\ttext\nA\ta\twith a tab\n", "key\ttext\nA\tnew\n", TestName = "SetText_ReplacesTheWholeText")]
        [TestCase("key\ttext\nA\t1\nB\tb\nA\t2\n", "key\ttext\nB\tb\nA\tnew\n", TestName = "SetText_LeavesOneLineOfAKey")]
        [TestCase("key\ttext\nAA\taa\nB\tb\n", "key\ttext\nAA\taa\nB\tb\nA\tnew\n", TestName = "SetText_AddsANewKeyAtTheEnd")]
        [TestCase("key\ttext\r\nB\tb", "key\ttext\r\nB\tb\r\nA\tnew\r\n", TestName = "SetText_AddsAMissingLineEnd")]
        [TestCase("key\ttext\nB\tb\n\n\n", "key\ttext\nB\tb\nA\tnew\n\n\n", TestName = "SetText_AddsANewKeyBeforeEmptyLines")]
        [TestCase("", "key\ttext\nA\tnew\n", TestName = "SetText_AddsAMissingHeader")]
        public void SetText(string before, string after)
        {
            folder.Write("Global.en.tsv", before);
            var file = TextTableTsvFile.Read(folder.GetPath("Global.en.tsv"));

            file.SetText("A", "new");
            file.Write();

            Assert.AreEqual(after, folder.Read("Global.en.tsv"));
        }

        [Test]
        public void SetText_AKeyLikeTheHeader_LeavesTheHeader()
        {
            folder.Write("Global.en.tsv", "key\ttext\n");
            var file = TextTableTsvFile.Read(folder.GetPath("Global.en.tsv"));

            file.SetText("key", "Key");
            file.Write();

            Assert.AreEqual("key\ttext\nkey\tKey\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void Remove_TakesEveryLineOfTheKey()
        {
            folder.Write("Global.en.tsv", "key\ttext\nA\t1\nB\tb\nA\t2\n");
            var file = TextTableTsvFile.Read(folder.GetPath("Global.en.tsv"));

            file.Remove("A");
            file.Write();

            Assert.AreEqual("key\ttext\nB\tb\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void Texts_TheLastLineOfAKeyCounts()
        {
            folder.Write("Global.en.tsv", "key\ttext\nA\t1\nA\t2\n");

            Assert.AreEqual("2", TextTableTsvFile.Read(folder.GetPath("Global.en.tsv")).Texts["A"]);
        }

        static IEnumerable<Encoding> Encodings()
        {
            yield return new UTF8Encoding(false);
            yield return new UTF8Encoding(true);
            yield return new UnicodeEncoding(false, true);
        }

        [TestCaseSource(nameof(Encodings))]
        public void Write_KeepsTheEncoding(Encoding encoding)
        {
            var path = folder.GetPath("Global.ja.tsv");
            File.WriteAllText(path, "key\ttext\nClose\t閉じる\n", encoding);
            var file = TextTableTsvFile.Read(path);

            Assert.AreEqual("閉じる", file.Texts["Close"]);
            file.SetText("Open", "開く");
            file.Write();

            var expected = encoding.GetPreamble().Concat(encoding.GetBytes("key\ttext\nClose\t閉じる\nOpen\t開く\n"));
            CollectionAssert.AreEqual(expected, File.ReadAllBytes(path));
        }

        [Test]
        public void Read_RefusesAFileThatIsNotUtf8()
        {
            // A spreadsheet application on a Japanese system writes Shift-JIS. These are the bytes of 閉じる.
            var path = folder.GetPath("Global.ja.tsv");
            File.WriteAllBytes(path, Encoding.ASCII.GetBytes("key\ttext\nClose\t").Concat(new byte[] { 0x95, 0xC2, 0x82, 0xB6, 0x82, 0xE9 }).ToArray());

            var exception = Assert.Throws<InvalidDataException>(() => TextTableTsvFile.Read(path));

            StringAssert.Contains("UTF-8", exception.Message);
        }

        [Test]
        public void Write_BringsTheOldContentBack_WhenTheDiskIsFull([Values(0, 5)] int writtenBytes)
        {
            folder.Write("Global.en.tsv", "key\ttext\nA\ta\n");
            var file = TextTableTsvFile.Read(folder.GetPath("Global.en.tsv"));
            file.SetText("B", "b");

            EncodedTextFile.writeAllBytes = (path, bytes) =>
            {
                File.WriteAllBytes(path, bytes.Take(writtenBytes).ToArray());
                throw new IOException("Disk full");
            };

            try
            {
                Assert.Throws<IOException>(file.Write);
            }
            finally
            {
                EncodedTextFile.writeAllBytes = File.WriteAllBytes;
            }

            Assert.AreEqual("key\ttext\nA\ta\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void Write_ANewFile_NeverReplacesAnotherOne()
        {
            var file = TextTableTsvFile.Create(folder.GetPath("Global.en.tsv"));
            folder.Write("Global.en.tsv", "key\ttext\nA\ta\n");

            Assert.Throws<IOException>(file.Write);

            Assert.AreEqual("key\ttext\nA\ta\n", folder.Read("Global.en.tsv"));
        }
    }
}
