using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// One TSV file. The first line is the header. Every other line has a key, a tab and a text.
    /// A change touches only the line of its key: encoding, line ends, order and lines without a tab stay as they are.
    /// </summary>
    sealed class TextTableTsvFile
    {
        const string Header = "key\ttext";

        readonly EncodedTextFile file;
        readonly List<(string text, string end)> lines = new();
        readonly string path;
        readonly Dictionary<string, string> texts = new();

        TextTableTsvFile(string path, EncodedTextFile file)
        {
            this.path = path;
            this.file = file;
        }

        public bool IsChanged { get; private set; }

        /// <summary>
        /// The text of every key. When a key has more than one line, the last one counts.
        /// </summary>
        public IReadOnlyDictionary<string, string> Texts => texts;

        public static TextTableTsvFile Read(string path)
        {
            var file = EncodedTextFile.Read(path);
            var result = new TextTableTsvFile(path, file);
            result.ReadLines(file.Text);
            return result;
        }

        /// <summary>
        /// A file that does not exist yet. Write creates it.
        /// </summary>
        public static TextTableTsvFile Create(string path)
        {
            var result = new TextTableTsvFile(path, null) { IsChanged = true };
            result.lines.Add((Header, "\n"));
            return result;
        }

        /// <summary>
        /// Splits a file name such as Global.en.tsv into the scope and the language.
        /// </summary>
        public static bool TryParseName(string path, out string scope, out string language)
        {
            var name = Path.GetFileNameWithoutExtension(path);
            var dot = name.LastIndexOf('.');
            scope = dot < 0 ? null : name.Substring(0, dot);
            language = dot < 0 ? null : name.Substring(dot + 1);
            return 0 <= dot;
        }

        public static bool IsValidKey(string key)
        {
            return !string.IsNullOrEmpty(key) && !key.Any(char.IsControl);
        }

        /// <summary>
        /// A text takes one line of the file, so a line break is written as the two characters \n.
        /// </summary>
        public static string EscapeLineBreaks(string text)
        {
            return text.Replace("\r\n", "\\n").Replace("\r", "\\n").Replace("\n", "\\n");
        }

        /// <summary>
        /// Returns null when there is no line for the key.
        /// </summary>
        public string GetText(string key)
        {
            return texts.TryGetValue(key, out var text) ? text : null;
        }

        public void SetText(string key, string text)
        {
            if (texts.TryGetValue(key, out var current) && current == text)
            {
                return;
            }

            // The last line of the key keeps its place. Earlier ones have no effect and would come back when this one is removed.
            var line = $"{key}\t{text}";
            var index = lines.FindLastIndex(l => IsLineOf(l.text, key));
            if (0 < index)
            {
                lines[index] = (line, lines[index].end);
                RemoveLines(key, index);
            }
            else
            {
                AddLine(line);
            }

            texts[key] = text;
            IsChanged = true;
        }

        public void Remove(string key)
        {
            if (texts.Remove(key))
            {
                RemoveLines(key, lines.Count);
                IsChanged = true;
            }
        }

        public void Write()
        {
            var content = string.Concat(lines.Select(l => l.text + l.end));
            if (file != null)
            {
                file.Write(content);
            }
            else
            {
                // CreateNew: never replaces a file, also not one whose name differs only in upper and lower case.
                using var stream = new FileStream(path, FileMode.CreateNew);
                using var writer = new StreamWriter(stream, new UTF8Encoding(true));
                writer.Write(content);
            }

            IsChanged = false;
        }

        void ReadLines(string content)
        {
            var start = 0;
            while (start < content.Length)
            {
                var end = content.IndexOfAny(new[] { '\r', '\n' }, start);
                if (end < 0)
                {
                    lines.Add((content.Substring(start), string.Empty));
                    break;
                }

                var next = content[end] == '\r' && end + 1 < content.Length && content[end + 1] == '\n' ? end + 2 : end + 1;
                lines.Add((content.Substring(start, end - start), content.Substring(end, next - end)));
                start = next;
            }

            foreach (var (line, _) in lines.Skip(1))
            {
                var tab = line.IndexOf('\t');
                if (0 < tab)
                {
                    texts[line.Substring(0, tab)] = line.Substring(tab + 1);
                }
            }
        }

        void AddLine(string line)
        {
            if (lines.Count == 0)
            {
                lines.Add((Header, "\n"));
            }

            var lineEnd = lines[0].end.Length == 0 ? "\n" : lines[0].end;
            var last = lines.FindLastIndex(l => l.text.Length != 0);
            last = last < 0 ? 0 : last;
            if (lines[last].end.Length == 0)
            {
                lines[last] = (lines[last].text, lineEnd);
            }

            lines.Insert(last + 1, (line, lineEnd));
        }

        void RemoveLines(string key, int before)
        {
            for (var i = before - 1; 0 < i; i--)
            {
                if (IsLineOf(lines[i].text, key))
                {
                    lines.RemoveAt(i);
                }
            }
        }

        static bool IsLineOf(string line, string key)
        {
            return key.Length < line.Length && line[key.Length] == '\t' && line.StartsWith(key, System.StringComparison.Ordinal);
        }
    }
}
