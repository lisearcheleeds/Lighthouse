using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// A text is either in the script or in the TSV files, whatever fails in between.
    /// </summary>
    public class TextTableGeneratorTest
    {
        const string Header = "key\ttext\n";
        const string Script = "a = TextData.CreateTextData(\"Home\", \"Title\", \"Welcome\");\r\n";
        const string Converted = "a = new TextData(\"HomeTitle\");\r\n";

        TextTableTestFolder scripts;
        TextTableTestFolder tables;

        [SetUp]
        public void SetUp()
        {
            scripts = new TextTableTestFolder(("Home.cs", Script));
            tables = new TextTableTestFolder(("Global.en.tsv", Header), ("Global.ja.tsv", Header));
        }

        [TearDown]
        public void TearDown()
        {
            scripts.Dispose();
            tables.Dispose();
        }

        [Test]
        public void Generate_MovesTheTextToTheFilesOfAllLanguages()
        {
            Generate("Replaced: 1, Skipped (dynamic text): 0, Errors: 0");

            Assert.AreEqual(Converted, scripts.Read("Home.cs"));
            Assert.AreEqual(Header + "HomeTitle\tWelcome\n", tables.Read("Home.en.tsv"));
            Assert.AreEqual(Header + "HomeTitle\tWelcome\n", tables.Read("Home.ja.tsv"));
        }

        [Test]
        public void CreateTextData_ReturnsTheKeyThatGenerateWrites()
        {
            // Without parentheses behind the name, because the menu command also reads this file and would find a call.
            Func<string, string, string, IReadOnlyDictionary<string, object>, TextData> create = TextData.CreateTextData;

            Generate("Replaced: 1");

            var key = create("Home", "Title", "Welcome", null).TextKey;
            StringAssert.Contains($"new TextData(\"{key}\")", scripts.Read("Home.cs"));
        }

        [Test]
        public void Generate_AddsToAFileOfTheCategory_AndCreatesTheOthers()
        {
            tables.Write("Home.en.tsv", Header + "HomeBack\tBack\n");

            Generate("Replaced: 1");

            Assert.AreEqual(Header + "HomeBack\tBack\nHomeTitle\tWelcome\n", tables.Read("Home.en.tsv"));
            Assert.AreEqual(Header + "HomeTitle\tWelcome\n", tables.Read("Home.ja.tsv"));
        }

        [Test]
        public void Generate_ChangesNothing_WithoutALanguage()
        {
            File.Delete(tables.GetPath("Global.en.tsv"));
            File.Delete(tables.GetPath("Global.ja.tsv"));
            LogAssert.Expect(LogType.Error, new Regex("no language yet"));

            Generate(null);

            Assert.AreEqual(Script, scripts.Read("Home.cs"));
            Assert.IsEmpty(tables.FileNames);
        }

        [Test]
        public void Generate_ChangesNothing_WhileATableCannotBeRead()
        {
            LogAssert.Expect(LogType.Error, new Regex("cannot be read:\nGlobal.ja.tsv"));

            using (tables.Lock("Global.ja.tsv"))
            {
                Generate(null);
            }

            Assert.AreEqual(Script, scripts.Read("Home.cs"));
            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ja.tsv" }, tables.FileNames);
        }

        [Test]
        public void Generate_ChangesNoScript_WhenATableCannotBeWritten()
        {
            tables.Write("Home.en.tsv", Header);
            LogAssert.Expect(LogType.Error, new Regex("No script was changed"));

            tables.RefuseWrites("Home.en.tsv");
            Generate(null);
            tables.AllowWrites("Home.en.tsv");

            Assert.AreEqual(Script, scripts.Read("Home.cs"));
        }

        [Test]
        public void Generate_LeavesACall_WhenTheKeyHasAnotherText()
        {
            tables.Write("Home.en.tsv", Header + "HomeTitle\tHello\n");
            LogAssert.Expect(LogType.Error, new Regex("Home.cs:1 — The key 'HomeTitle' already has another text in Home: 'Hello'"));

            Generate("Replaced: 0, Skipped (dynamic text): 0, Errors: 1");

            Assert.AreEqual(Script, scripts.Read("Home.cs"));
            Assert.AreEqual(Header + "HomeTitle\tHello\n", tables.Read("Home.en.tsv"));
        }

        [Test]
        public void Generate_LeavesTheSecondCall_WithTheSameKeyAndAnotherText()
        {
            scripts.Write("Shop.cs", "b = TextData.CreateTextData(\"Home\", \"Title\", \"Hello\");");
            LogAssert.Expect(LogType.Error, new Regex("Shop.cs:1 — .*'Welcome'"));

            Generate("Replaced: 1, Skipped (dynamic text): 0, Errors: 1");

            Assert.AreEqual(Converted, scripts.Read("Home.cs"));
            StringAssert.Contains("\"Hello\"", scripts.Read("Shop.cs"));
        }

        [Test]
        public void Generate_ReplacesTheCall_WhenTheTableHasTheTextAlready()
        {
            tables.Write("Global.en.tsv", Header + "HomeTitle\tWelcome\n");
            tables.Write("Global.ja.tsv", Header + "HomeTitle\tようこそ\n");

            Generate("Replaced: 1, Skipped (dynamic text): 0, Errors: 0");

            Assert.AreEqual(Converted, scripts.Read("Home.cs"));
            Assert.AreEqual(Header + "HomeTitle\tようこそ\n", tables.Read("Global.ja.tsv"));
            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ja.tsv" }, tables.FileNames);
        }

        [Test]
        public void Generate_LeavesATranslation_ThatIsInAnotherTable()
        {
            tables.Write("Home.en.tsv", Header + "HomeTitle\tWelcome\n");
            tables.Write("Global.ja.tsv", Header + "HomeTitle\tようこそ\n");

            Generate("Replaced: 1, Skipped (dynamic text): 0, Errors: 0");

            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ja.tsv", "Home.en.tsv" }, tables.FileNames);
            Assert.AreEqual(Header + "HomeTitle\tようこそ\n", tables.Read("Global.ja.tsv"));
        }

        [Test]
        public void Generate_AddsATextToTheTableOfTheCategory_AlsoWhenItsNameIsInAnotherCase()
        {
            tables.Write("Global.en.tsv", Header + "HomeTitle\tWelcome\n");
            tables.Write("home.en.tsv", Header + "HomeTitle\tWelcome\n");

            Generate("Replaced: 1");

            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ja.tsv", "home.en.tsv", "home.ja.tsv" }, tables.FileNames);
            Assert.AreEqual(Header, tables.Read("Global.ja.tsv"));
            Assert.AreEqual(Header + "HomeTitle\tWelcome\n", tables.Read("home.ja.tsv"));
        }

        [Test]
        public void Generate_KeepsTheTextInTheTable_WhenTheScriptCannotBeWritten()
        {
            scripts.Write("Shop.cs", "b = TextData.CreateTextData(\"Shop\", \"Title\", \"Shop\");");
            LogAssert.Expect(LogType.Error, new Regex("Home.cs was not changed"));

            scripts.RefuseWrites("Home.cs");
            Generate("Replaced: 1, Skipped (dynamic text): 0, Errors: 1");
            scripts.AllowWrites("Home.cs");

            Assert.AreEqual(Script, scripts.Read("Home.cs"));
            Assert.AreEqual("b = new TextData(\"ShopTitle\");", scripts.Read("Shop.cs"));
            Assert.AreEqual(Header + "HomeTitle\tWelcome\n", tables.Read("Home.en.tsv"));

            // The next run finds the text and only replaces the call.
            Generate("Replaced: 1, Skipped (dynamic text): 0, Errors: 0");
            Assert.AreEqual(Converted, scripts.Read("Home.cs"));
        }

        [Test]
        public void Generate_LeavesAScriptThatIsNotUtf8()
        {
            // The comment is 閉じる in Shift-JIS.
            var bytes = Encoding.ASCII.GetBytes("// ").Concat(new byte[] { 0x95, 0xC2, 0x82, 0xB6, 0x82, 0xE9, 0x0A }).Concat(Encoding.ASCII.GetBytes(Script)).ToArray();
            File.WriteAllBytes(scripts.GetPath("Home.cs"), bytes);
            LogAssert.Expect(LogType.Error, new Regex("Home.cs was not changed: The file is not encoded as UTF-8"));

            Generate("Replaced: 0, Skipped (dynamic text): 0, Errors: 1");

            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(scripts.GetPath("Home.cs")));
        }

        [TestCase("\"A/B\", \"C\", \"D\"")]
        [TestCase("\"\", \"C\", \"D\"")]
        [TestCase("\"A\", \"B\\t\", \"D\"")]
        [TestCase("\"A\", \"B\", \"\"")]
        public void Generate_LeavesACall_ThatDoesNotFitIntoATable(string arguments)
        {
            var script = $"a = TextData.CreateTextData({arguments});";
            scripts.Write("Home.cs", script);
            LogAssert.Expect(LogType.Error, new Regex("Home.cs:1"));

            Generate("Replaced: 0, Skipped (dynamic text): 0, Errors: 1");

            Assert.AreEqual(script, scripts.Read("Home.cs"));
            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ja.tsv" }, tables.FileNames);
        }

        void Generate(string expectedResult)
        {
            if (expectedResult != null)
            {
                LogAssert.Expect(LogType.Log, new Regex(Regex.Escape(expectedResult)));
            }

            TextTableGenerator.Generate(scripts.FileNames.Select(scripts.GetPath), tables.path);
        }
    }
}
