using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

namespace InstallCheck
{
    /// <summary>
    /// A section of the setup guide, for example "4-2", or "3" for the whole step 3.
    /// The check takes the code from here. It also asks here for every name it uses in the editor (menus, components, fields),
    /// so it fails when the guide does not mention something that is needed.
    /// </summary>
    public sealed class GuideSection
    {
        // The folder Docs/en/setup, copied next to Assets.
        const string GuideDir = "Guide";

        static readonly string[] OptionalPackages =
        {
            "Addressable", "Animation", "Font", "InputLayer", "Language", "ScreenStack", "TextMeshPro", "TextTable"
        };

        readonly string id;
        readonly string[] lines;
        readonly string text;

        public GuideSection(string id)
        {
            this.id = id;
            lines = File.ReadAllLines($"{GuideDir}/step{id.Split('-')[0]}.md");
            if (id.Contains('-'))
            {
                var start = Array.FindIndex(lines, line => line.StartsWith($"### {id}. "));
                CoreCheck.Check(start >= 0, $"The guide has no section {id}.");
                lines = lines.Skip(start).TakeWhile((line, i) => i == 0 || !line.StartsWith("### ")).ToArray();
            }

            text = string.Join("\n", lines);
        }

        // Returns the name itself.
        public string this[string name]
        {
            get
            {
                CoreCheck.Check(text.Contains(name), $"Section {id} of the guide does not mention '{name}'.");
                return name;
            }
        }

        public static bool IsInstalled(string package)
        {
            return AssetDatabase.IsValidFolder($"Packages/com.lisearcheleeds.lighthouse-extends.{package.ToLowerInvariant()}");
        }

        // The code blocks with a path. C# files have it in the first line, others in the line above the block.
        public IEnumerable<(string path, string content)> GetFiles()
        {
            foreach (var (code, caption) in GetCodeBlocks().Where(block => IsForInstalledPackages(block.caption)))
            {
                if (code[0].StartsWith("// Assets/"))
                {
                    yield return (code[0].Substring(3), ToText(RemoveUnusedPackages(code.Skip(1))));
                }
                else if (caption.StartsWith("`Assets/") && caption.EndsWith("`"))
                {
                    yield return (caption.Trim('`'), ToText(code));
                }
            }
        }

        // A code block without a path, found by its first line.
        public string GetSnippet(string firstLine)
        {
            var blocks = GetCodeBlocks().Where(x => x.code[0] == firstLine).ToArray();
            CoreCheck.Check(blocks.Length == 1, $"Section {id} of the guide has {blocks.Length} code blocks that start with '{firstLine}'.");
            return ToText(blocks[0].code);
        }

        IEnumerable<(string[] code, string caption)> GetCodeBlocks()
        {
            for (var i = 0; i < lines.Length; i++)
            {
                if (!lines[i].StartsWith("```"))
                {
                    continue;
                }

                var caption = lines.Take(i).LastOrDefault(line => line != "") ?? "";
                var code = lines.Skip(i + 1).TakeWhile(line => line != "```").ToArray();
                i += code.Length + 1;
                yield return (code, caption);
            }
        }

        // The line above a block can say who needs it: "With InputLayer, ..." or "Without the Addressable package, ...".
        static bool IsForInstalledPackages(string caption)
        {
            var match = Regex.Match(caption, $"^(With|Without the) ({string.Join("|", OptionalPackages)})\\b");
            return !match.Success || IsInstalled(match.Groups[2].Value) == (match.Groups[1].Value == "With");
        }

        // "Leaving Out Optional Packages" in setup.md. The reader of the guide does this by hand.
        static IEnumerable<string> RemoveUnusedPackages(IEnumerable<string> code)
        {
            var unused = string.Join("|", OptionalPackages.Where(package => !IsInstalled(package)));
            if (unused == "")
            {
                return code;
            }

            var result = new List<string>();
            var blockIndent = -1;
            var isInRegion = false;
            foreach (var line in code)
            {
                if (isInRegion || Regex.IsMatch(line, $@"^\s*#region ({unused})$"))
                {
                    isInRegion = line.Trim() != "#endregion";
                    continue;
                }

                // A marked block ends at the next empty line, or where the code around it goes on.
                var indent = line.Length - line.TrimStart().Length;
                if (blockIndent >= 0 && line != "" && indent >= blockIndent)
                {
                    continue;
                }

                blockIndent = Regex.IsMatch(line, $@"^\s*// ({unused})\b") ? indent : -1;
                if (blockIndent < 0 && !Regex.IsMatch(line, $@" // ({unused})$"))
                {
                    result.Add(line);
                }
            }

            return result;
        }

        static string ToText(IEnumerable<string> code)
        {
            return string.Join("\n", code) + "\n";
        }
    }
}
