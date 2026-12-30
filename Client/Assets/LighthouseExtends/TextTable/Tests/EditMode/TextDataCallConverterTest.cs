using System.Collections.Generic;
using System.Linq;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// The converter rewrites source code of the user. It has to leave everything alone that it does not understand completely.
    /// </summary>
    public class TextDataCallConverterTest
    {
        readonly List<(string category, string key, string text)> texts = new();

        [SetUp]
        public void SetUp()
        {
            texts.Clear();
        }

        [Test]
        public void Convert_WritesTheKeyAndHandsOverTheText()
        {
            var result = Convert("var a = TextData.CreateTextData(\"Home\", \"Title\", \"Welcome\"); // TextData.CreateTextData(\"a\", \"b\", \"c\")");

            Assert.AreEqual("var a = new TextData(\"HomeTitle\"); // TextData.CreateTextData(\"a\", \"b\", \"c\")", result.source);
            Assert.AreEqual(1, result.replaced);
            Assert.IsEmpty(result.messages);
            CollectionAssert.AreEqual(new[] { ("Home", "HomeTitle", "Welcome") }, texts);
        }

        [TestCase("\"plain\"", "plain")]
        [TestCase("\"\"", "")]
        [TestCase("\"\\\"quoted\\\" \\\\ \\'\"", "\"quoted\" \\ '")]
        [TestCase("\"a\\nb\\tc\\r\\0\\a\\b\\f\\v\"", "a\nb\tc\r\0\a\b\f\v")]
        [TestCase("\"\\u00e9\\U0001F600\\x41\\x00e9!\"", "\u00e9\U0001F600A\u00e9!")]
        [TestCase("@\"C:\\dir \"\"x\"\"\"", "C:\\dir \"x\"")]
        [TestCase("$\"{{count}} left\"", "{count} left")]
        [TestCase("$@\"{{count}} \\ \"\"left\"\"\"", "{count} \\ \"left\"")]
        [TestCase("@$\"plain\"", "plain")]
        public void Convert_ReadsEveryKindOfLiteral(string literal, string expected)
        {
            var result = Convert($"x = TextData.CreateTextData(\"A\", \"B\", {literal});");

            Assert.AreEqual("x = new TextData(\"AB\");", result.source);
            Assert.AreEqual(expected, texts.Single().text);
        }

        [TestCase("\"Price: \" + price")]
        [TestCase("prefix + \"Price\"")]
        [TestCase("\"One \" + \"two\"")]
        [TestCase("string.Format(\"Price: {0}\", price)")]
        [TestCase("isOpen ? \"Open\" : \"Closed\"")]
        [TestCase("(\"Price\")")]
        [TestCase("\"Price\".ToUpper()")]
        [TestCase("/* note */ \"Price\"")]
        [TestCase("$\"Price: {price}\"")]
        [TestCase("$@\"Price: {price}\"")]
        [TestCase("Text")]
        [TestCase("null")]
        [TestCase("\"\"\"raw\"\"\"")]
        [TestCase("$\"\"\"{price}\"\"\"")]
        [TestCase("\"bad \\q escape\"")]
        public void Convert_LeavesACallWithAnotherText(string expression)
        {
            var source = $"\nx = TextData.CreateTextData(\"A\", \"B\", {expression}, null);";

            var result = Convert(source);

            Assert.AreEqual(source, result.source);
            Assert.AreEqual(0, result.replaced);
            Assert.IsEmpty(texts);
            Assert.AreEqual(2, result.messages.Single().line);
            Assert.IsTrue(result.messages.Single().isDynamicText);
            StringAssert.Contains(expression, result.messages.Single().text);
        }

        [TestCase("TextData.CreateTextData(Category, \"B\", \"C\")")]
        [TestCase("TextData.CreateTextData(\"A\", nameof(B), \"C\")")]
        [TestCase("TextData.CreateTextData(\"A\" + x, \"B\", \"C\")")]
        [TestCase("TextData.CreateTextData(\"A\", \"B\")")]
        [TestCase("TextData.CreateTextData()")]
        [TestCase("TextData.CreateTextData(\"A\", \"B\", \"C\", null, null)")]
        [TestCase("TextData.CreateTextData(\"A\", \"B\", \"C\"")]
        [TestCase("TextData.CreateTextData(category: \"A\", category: \"B\", text: \"C\")")]
        public void Convert_LeavesACallThatItCannotRead(string call)
        {
            var result = Convert($"x = {call};");

            Assert.AreEqual($"x = {call};", result.source);
            Assert.IsEmpty(texts);
            Assert.IsFalse(result.messages.Single().isDynamicText);
        }

        [TestCase("MyTextData.CreateTextData(\"A\", \"B\", \"C\")")]
        [TestCase("Other.MyTextData.CreateTextData(\"A\", \"B\", \"C\")")]
        [TestCase("TextData.CreateTextDataList(\"A\", \"B\", \"C\")")]
        [TestCase("\"TextData.CreateTextData(\\\"A\\\", \\\"B\\\", \\\"C\\\")\"")]
        [TestCase("$\"TextData.CreateTextData(A, B, C) {{TextData.CreateTextData(A, B, C)}}\"")]
        [TestCase("/* TextData.CreateTextData(\"A\", \"B\", \"C\") */")]
        [TestCase("#error TextData.CreateTextData(\"A\", \"B\", \"C\")")]
        public void Convert_IgnoresWhatIsNoCall(string source)
        {
            var result = Convert(source);

            Assert.AreEqual(source, result.source);
            Assert.IsEmpty(texts);
            Assert.IsEmpty(result.messages);
        }

        [Test]
        public void Convert_KeepsTheNamespace()
        {
            var result = Convert("a = global::LighthouseExtends.TextTable.TextData.CreateTextData(\"A\", \"B\", \"C\"); b = TextTable . TextData\n.CreateTextData (\"A\", \"D\", \"E\");");

            Assert.AreEqual("a = new global::LighthouseExtends.TextTable.TextData(\"AB\"); b = new TextTable . TextData(\"AD\");", result.source);
        }

        [TestCase("a = LH::TextTable.TextData.CreateTextData(\"A\", \"B\", \"C\");", "a = new LH::TextTable.TextData(\"AB\");")]
        [TestCase("a = @TextTable.TextData.CreateTextData(\"A\", \"B\", \"C\");", "a = new @TextTable.TextData(\"AB\");")]
        [TestCase("a = TextTable // The package.\n.TextData.CreateTextData(\"A\", \"B\", \"C\");", "a = new TextTable // The package.\n.TextData(\"AB\");")]
        [TestCase("a = TextData // The class.\n    .CreateTextData/**/(\"A\", \"B\", \"C\");", "a = new TextData // The class.\n    /**/(\"AB\");")]
        public void Convert_KeepsTheWholeName(string source, string expected)
        {
            Assert.AreEqual(expected, Convert(source).source);
        }

        [TestCase("title.Set(\n    // Shown at the top of the screen.\n    {0});")]
        [TestCase("#region The title.\n{0};\n#endregion")]
        [TestCase("/* The title. */{0};")]
        [TestCase("\"The title.\" + {0}")]
        public void Convert_FindsACallBehindAComment(string code)
        {
            var result = Convert(code.Replace("{0}", "TextData.CreateTextData(\"A\", \"B\", \"C\")"));

            Assert.AreEqual(code.Replace("{0}", "new TextData(\"AB\")"), result.source);
        }

        [Test]
        public void Convert_ReadsNamedArguments()
        {
            var result = Convert("x = TextData.CreateTextData(textParams: p, text: \"C\", textKey: \"B\", category: \"A\");");

            Assert.AreEqual("x = new TextData(\"AB\", p);", result.source);
            CollectionAssert.AreEqual(new[] { ("A", "AB", "C") }, texts);
        }

        [TestCase("null")]
        [TestCase("Parameters[0, 1]")]
        [TestCase("new Dictionary<string, object> { { \"a\", 1 }, { \"b)\", ')' } }")]
        [TestCase("new Dictionary<string, List<System.Nullable<int>>>()")]
        [TestCase("Get<string, int?[]>(x, y).First(p => 1 < p.Count)")]
        [TestCase("count < 2 ? one : /* many, */ many")]
        public void Convert_KeepsTheParametersAsTheyAre(string parameters)
        {
            Assert.AreEqual($"x = new TextData(\"AB\", {parameters});", Convert($"x = TextData.CreateTextData(\"A\", \"B\", \"C\", {parameters});").source);
            Assert.AreEqual($"x = new TextData(\"AB\", {parameters});", Convert($"x = TextData.CreateTextData(\"A\", \"B\", textParams: {parameters}, text: \"C\");").source);
        }

        [TestCase("\n    parameters // known at runtime\n")]
        [TestCase(" // known at runtime\n    parameters\n")]
        [TestCase("\n#if DEBUG\n    a\n#else\n    b\n#endif\n")]
        public void Convert_KeepsTheLineBreaksOfTheParameters(string parameters)
        {
            Assert.AreEqual($"x = new TextData(\"AB\",{parameters});", Convert($"x = TextData.CreateTextData(\"A\", \"B\", \"C\",{parameters});").source);
        }

        [Test]
        public void Convert_ConvertsACallInsideTheParametersOfAnother()
        {
            var result = Convert(
                "x = TextData.CreateTextData(\"Shop\", \"Buy\", \"Buy {item}?\", new Dictionary<string, object> { { \"item\", TextData.CreateTextData(\"Item\", \"Sword\", \"Sword, long\") } });");

            Assert.AreEqual(
                "x = new TextData(\"ShopBuy\", new Dictionary<string, object> { { \"item\", new TextData(\"ItemSword\") } });",
                result.source);
            Assert.AreEqual(2, result.replaced);
        }

        [TestCase("$\"{Get({0})}!\"")]
        [TestCase("$@\"\"\"{Get({0})}\"\"\"")]
        [TestCase("$\"{{}} {(a ? $\"{Get({0})}\" : \"\")}\"")]
        public void Convert_FindsCallsInsideAnInterpolatedString(string code)
        {
            var result = Convert(code.Replace("{0}", "TextData.CreateTextData(\"A\", \"B\", \"C\")"));

            Assert.AreEqual(code.Replace("{0}", "new TextData(\"AB\")"), result.source);
        }

        [Test]
        public void Convert_FindsCallsAfterCodeThatLooksLikeAString()
        {
            const string Call = "TextData.CreateTextData(\"A\", \"B\", \"C\")";
            const string Converted = "new TextData(\"AB\")";
            var before = "#region The 5\" screen, don't\n" +
                         "char a = '\"', b = '\\'', c = '\\u0022';\n" +
                         "var d = $\"{(a == '\"' ? \"}\" : $\"{b:X}\")} \\\" {{\";\n" +
                         "var e = $@\"{d}\"\" \\\"; var f = @\"\\\"; var g = \"\"; // \"\n" +
                         "var h = \"\"\"a \" b \"\"\";\n";

            Assert.AreEqual(before + Converted + "\n" + Converted, Convert(before + Call + "\n" + Call).source);
        }

        [Test]
        public void Convert_LeavesACall_WhenTheTextIsRefused()
        {
            const string Source = "a = TextData.CreateTextData(\"A\", \"B\", \"C\");\nb = TextData.CreateTextData(\"A\", \"D\", \"E\");";

            var result = TextDataCallConverter.Convert(Source, (_, key, _) => key == "AB" ? "Already used." : null);

            Assert.AreEqual("a = TextData.CreateTextData(\"A\", \"B\", \"C\");\nb = new TextData(\"AD\");", result.source);
            Assert.AreEqual("Already used.", result.messages.Single().text);
            Assert.AreEqual(1, result.messages.Single().line);
        }

        TextDataCallConverter.Result Convert(string source)
        {
            return TextDataCallConverter.Convert(source, (category, key, text) =>
            {
                texts.Add((category, key, text));
                return null;
            });
        }
    }
}
