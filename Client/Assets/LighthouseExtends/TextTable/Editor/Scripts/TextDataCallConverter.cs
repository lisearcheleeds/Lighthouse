using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Rewrites the calls of TextData.CreateTextData in C# source code to new TextData(key).
    /// A call is rewritten only when its category, key and text are one string literal each, and when the text was accepted.
    /// Every other call stays as it is and gets a message, so no text is lost.
    /// </summary>
    static class TextDataCallConverter
    {
        /// <summary>
        /// Takes the text of a call. Returns null when it is accepted, otherwise the reason why not.
        /// </summary>
        public delegate string AddText(string category, string key, string text);

        static readonly Regex CallRegex = new(@"(?<![\w.@])(?<type>(?:@?\w+\s*::\s*)?(?:@?\w+\s*\.\s*)*@?TextData)(?<gap>\s*)\.(?<gap>\s*)CreateTextData(?<gap>\s*)\(");
        static readonly Regex NamedArgumentRegex = new(@"^\s*(category|textKey|text|textParams)\s*:(?!:)");
        static readonly Regex TypeArgumentsRegex = new(@"\G<(?:[\w\s.,:?\[\]]|(?<open><)|(?<-open>>))*(?(open)(?!))>");
        static readonly string[] ParameterNames = { "category", "textKey", "text", "textParams" };

        public static Result Convert(string source, AddText addText)
        {
            var result = new Result { source = source };
            var isCode = FindCode(source);
            var code = new string(source.Select((c, i) => isCode[i] ? c : ' ').ToArray());

            // From the end to the start: a call inside the arguments of another call is rewritten first, and the earlier positions stay valid.
            foreach (var call in CallRegex.Matches(code).Cast<Match>().Reverse())
            {
                ConvertCall(result, call, addText);
            }

            result.messages.Reverse();
            return result;
        }

        static void ConvertCall(Result result, Match call, AddText addText)
        {
            var line = 1 + result.source.Take(call.Index).Count(c => c == '\n');
            void Fail(bool isDynamicText, string text)
            {
                result.messages.Add(new Message(line, isDynamicText, text));
            }

            if (!TryReadArguments(result.source, call.Index + call.Length, out var arguments, out var end))
            {
                Fail(false, "The arguments cannot be read.");
                return;
            }

            if (!arguments.TryGetValue("category", out var categoryArgument) ||
                !arguments.TryGetValue("textKey", out var keyArgument) ||
                !arguments.TryGetValue("text", out var textArgument))
            {
                Fail(false, "CreateTextData needs a category, a textKey and a text.");
                return;
            }

            if (!TryReadLiteral(categoryArgument, out var category) || !TryReadLiteral(keyArgument, out var name))
            {
                Fail(false, $"The category and the textKey must be one string literal each, but they are: {Shorten(categoryArgument)}, {Shorten(keyArgument)}");
                return;
            }

            var key = category + name;
            if (!TryReadLiteral(textArgument, out var text))
            {
                Fail(true,
                    $"The text of '{key}' is not one string literal: {Shorten(textArgument)}\n" +
                    "Write the whole text as one literal, and pass values that are known at runtime as textParams:\n" +
                    $"  TextData.CreateTextData(\"{category}\", \"{name}\", \"your text with {{paramName}}\",\n" +
                    "      new Dictionary<string, object> { { \"paramName\", value } })");
                return;
            }

            var reason = addText(category, key, text);
            if (reason != null)
            {
                Fail(false, reason);
                return;
            }

            var type = GetSource(result, call.Groups["type"]);
            var comments = string.Concat(call.Groups["gap"].Captures.Cast<Capture>().Select(gap => GetSource(result, gap)).Where(gap => !string.IsNullOrWhiteSpace(gap)));
            var keyLiteral = key.Replace("\\", "\\\\").Replace("\"", "\\\"");
            var parameters = arguments.TryGetValue("textParams", out var textParams) ? $",{textParams}" : string.Empty;
            result.source = result.source.Substring(0, call.Index) +
                            $"new {type}{comments}(\"{keyLiteral}\"{parameters})" +
                            result.source.Substring(end);
            result.replaced++;
        }

        /// <summary>
        /// The calls are searched in a copy that has spaces in place of the comments. Returns what the source has there.
        /// </summary>
        static string GetSource(Result result, Capture capture)
        {
            return result.source.Substring(capture.Index, capture.Length);
        }

        static string Shorten(string argument)
        {
            var expression = argument.Trim();
            return expression.Length <= 60 ? expression : expression.Substring(0, 60) + "...";
        }

        /// <summary>
        /// Returns for every position whether it is code, and not inside a string, a character, a comment or a directive.
        /// The expressions of an interpolated string are code.
        /// </summary>
        static bool[] FindCode(string source)
        {
            var isCode = new bool[source.Length];
            for (var position = 0; position < source.Length;)
            {
                var end = SkipNonCode(source, position, isCode);
                if (end == position)
                {
                    isCode[position] = true;
                    end++;
                }

                position = end;
            }

            return isCode;
        }

        /// <summary>
        /// Reads the arguments of a call as they are written, with the spaces, line breaks and comments around them.
        /// End is the position after the closing parenthesis.
        /// </summary>
        static bool TryReadArguments(string source, int start, out Dictionary<string, string> arguments, out int end)
        {
            arguments = new Dictionary<string, string>();
            end = start;
            var depth = 0;
            var argumentStart = start;
            while (end < source.Length)
            {
                var next = SkipNonCode(source, end);
                if (next != end)
                {
                    end = next;
                    continue;
                }

                var typeArguments = TypeArgumentsRegex.Match(source, end);
                if (typeArguments.Success)
                {
                    // The comma in Dictionary<string, object> does not end an argument.
                    end += typeArguments.Length;
                    continue;
                }

                var c = source[end++];
                if (c is '(' or '[' or '{')
                {
                    depth++;
                }
                else if (c is ')' or ']' or '}' && 0 < depth)
                {
                    depth--;
                }
                else if (c is ')' or ',' && depth == 0)
                {
                    if (!TryAddArgument(arguments, source.Substring(argumentStart, end - 1 - argumentStart)))
                    {
                        return false;
                    }

                    argumentStart = end;
                    if (c == ')')
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        static bool TryAddArgument(Dictionary<string, string> arguments, string argument)
        {
            var named = NamedArgumentRegex.Match(argument);
            if (!named.Success && ParameterNames.Length <= arguments.Count)
            {
                return false;
            }

            var name = named.Success ? named.Groups[1].Value : ParameterNames[arguments.Count];
            return arguments.TryAdd(name, argument.Substring(named.Length));
        }

        /// <summary>
        /// Returns the position after the string, character, comment or directive that starts here. Returns the same position for code.
        /// Marks the expressions of an interpolated string in isCode, when it is given.
        /// </summary>
        static int SkipNonCode(string source, int position, bool[] isCode = null)
        {
            if (TryReadStringStart(source, position, out var content, out var isVerbatim, out var isInterpolated, out var rawQuotes))
            {
                return SkipString(source, content, isVerbatim, isInterpolated, rawQuotes, isCode);
            }

            var c = source[position];
            if (c == '\'')
            {
                return SkipCharacter(source, position);
            }

            if (string.CompareOrdinal(source, position, "/*", 0, 2) == 0)
            {
                var end = source.IndexOf("*/", position + 2, StringComparison.Ordinal);
                return end < 0 ? source.Length : end + 2;
            }

            if (string.CompareOrdinal(source, position, "//", 0, 2) == 0 || (c == '#' && IsFirstInLine(source, position)))
            {
                var end = source.IndexOf('\n', position);
                return end < 0 ? source.Length : end;
            }

            return position;
        }

        static bool TryReadStringStart(string source, int position, out int content, out bool isVerbatim, out bool isInterpolated, out int rawQuotes)
        {
            var quote = position;
            while (quote < source.Length && source[quote] is '@' or '$')
            {
                quote++;
            }

            isVerbatim = 0 <= source.IndexOf('@', position, quote - position);
            isInterpolated = 0 <= source.IndexOf('$', position, quote - position);
            rawQuotes = 0;
            content = quote + 1;
            if (source.Length <= quote || source[quote] != '"')
            {
                return false;
            }

            if (!isVerbatim)
            {
                var end = quote;
                while (end < source.Length && source[end] == '"')
                {
                    end++;
                }

                if (3 <= end - quote)
                {
                    rawQuotes = end - quote;
                    content = end;
                }
            }

            return true;
        }

        static int SkipString(string source, int position, bool isVerbatim, bool isInterpolated, int rawQuotes, bool[] isCode)
        {
            if (0 < rawQuotes)
            {
                var end = source.IndexOf(new string('"', rawQuotes), position, StringComparison.Ordinal);
                return end < 0 ? source.Length : end + rawQuotes;
            }

            while (position < source.Length)
            {
                var c = source[position];
                var isDoubled = position + 1 < source.Length && source[position + 1] == c;
                if (c == '"')
                {
                    if (!isVerbatim || !isDoubled)
                    {
                        return position + 1;
                    }

                    position += 2;
                }
                else if (isInterpolated && c == '{' && !isDoubled)
                {
                    position = SkipInterpolation(source, position + 1, isCode);
                }
                else if (isInterpolated && c == '{' || !isVerbatim && c == '\\')
                {
                    position += 2;
                }
                else if (!isVerbatim && c == '\n')
                {
                    // Not a valid string. Only this line is affected.
                    return position;
                }
                else
                {
                    position++;
                }
            }

            return source.Length;
        }

        static int SkipInterpolation(string source, int position, bool[] isCode)
        {
            var depth = 1;
            while (position < source.Length && 0 < depth)
            {
                var next = SkipNonCode(source, position, isCode);
                if (next == position)
                {
                    if (isCode != null)
                    {
                        isCode[position] = true;
                    }

                    depth += source[position] switch
                    {
                        '{' => 1,
                        '}' => -1,
                        _ => 0
                    };
                    next++;
                }

                position = next;
            }

            return position;
        }

        static int SkipCharacter(string source, int position)
        {
            for (var i = position + 1; i < source.Length && source[i] != '\n'; i++)
            {
                if (source[i] == '\'')
                {
                    return i + 1;
                }

                if (source[i] == '\\')
                {
                    i++;
                }
            }

            // Not a character. Only the quote itself is skipped.
            return position + 1;
        }

        static bool IsFirstInLine(string source, int position)
        {
            var lineStart = position == 0 ? 0 : source.LastIndexOf('\n', position - 1) + 1;
            return string.IsNullOrWhiteSpace(source.Substring(lineStart, position - lineStart));
        }

        /// <summary>
        /// Reads an argument that is one string literal and nothing else. An interpolated string must not contain an expression.
        /// </summary>
        static bool TryReadLiteral(string argument, out string value)
        {
            value = null;
            var expression = argument.Trim();
            if (expression.Length == 0 ||
                !TryReadStringStart(expression, 0, out var position, out var isVerbatim, out var isInterpolated, out var rawQuotes) ||
                0 < rawQuotes)
            {
                return false;
            }

            var text = new StringBuilder();
            while (position < expression.Length)
            {
                var c = expression[position];
                var isDoubled = position + 1 < expression.Length && expression[position + 1] == c;
                if (c == '"' && !(isVerbatim && isDoubled))
                {
                    value = text.ToString();
                    return position == expression.Length - 1;
                }

                if (c == '\\' && !isVerbatim)
                {
                    if (!TryReadEscape(expression, ref position, text))
                    {
                        return false;
                    }

                    continue;
                }

                var isBrace = isInterpolated && c is '{' or '}';
                if (isBrace && !isDoubled)
                {
                    return false;
                }

                text.Append(c);
                position += c == '"' || isBrace ? 2 : 1;
            }

            return false;
        }

        static bool TryReadEscape(string expression, ref int position, StringBuilder text)
        {
            const string Letters = "'\"\\0abfnrtv";
            const string Values = "'\"\\\0\a\b\f\n\r\t\v";

            var letter = position + 1 < expression.Length ? expression[position + 1] : '\0';
            position += 2;
            if (letter is 'u' or 'U' or 'x')
            {
                var length = letter == 'U' ? 8 : 4;
                if (letter == 'x')
                {
                    length = expression.Skip(position).Take(length).TakeWhile(Uri.IsHexDigit).Count();
                }

                if (expression.Length < position + length ||
                    !int.TryParse(expression.Substring(position, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code) ||
                    0x10FFFF < code || code < 0)
                {
                    return false;
                }

                text.Append(code <= 0xFFFF ? ((char)code).ToString() : char.ConvertFromUtf32(code));
                position += length;
                return true;
            }

            var index = Letters.IndexOf(letter);
            if (index < 0)
            {
                return false;
            }

            text.Append(Values[index]);
            return true;
        }

        /// <summary>
        /// Why a call was not rewritten.
        /// </summary>
        public readonly struct Message
        {
            public readonly int line;
            public readonly bool isDynamicText;
            public readonly string text;

            public Message(int line, bool isDynamicText, string text)
            {
                this.line = line;
                this.isDynamicText = isDynamicText;
                this.text = text;
            }
        }

        public sealed class Result
        {
            public readonly List<Message> messages = new();
            public int replaced;
            public string source;
        }
    }
}
