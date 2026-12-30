using System;
using System.IO;
using System.Linq;
using System.Text;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// A text file that is written back in the encoding it was read in, with or without the byte order mark.
    /// Refuses a file that is not UTF-8. Reading it anyway would replace its characters, and the next save would write that.
    /// </summary>
    sealed class EncodedTextFile
    {
        static readonly Encoding[] EncodingsWithMark =
        {
            new UTF8Encoding(true, true),
            new UnicodeEncoding(false, true, true),
            new UnicodeEncoding(true, true, true)
        };

        readonly Encoding encoding;

        EncodedTextFile(string path, byte[] content, Encoding encoding)
        {
            var markLength = encoding.GetPreamble().Length;
            Path = path;
            Text = encoding.GetString(content, markLength, content.Length - markLength);
            this.encoding = encoding;
        }

        public string Path { get; }
        public string Text { get; }

        public static EncodedTextFile Read(string path)
        {
            var content = File.ReadAllBytes(path);
            var encoding = EncodingsWithMark.FirstOrDefault(e => content.Take(e.GetPreamble().Length).SequenceEqual(e.GetPreamble()))
                           ?? new UTF8Encoding(false, true);

            try
            {
                return new EncodedTextFile(path, content, encoding);
            }
            catch (DecoderFallbackException)
            {
                throw new InvalidDataException("The file is not encoded as UTF-8.");
            }
        }

        /// <summary>
        /// The file is replaced as a whole. When the write fails, for example because the disk is full, it still has its old content.
        /// </summary>
        public void Write(string text)
        {
            var temporaryPath = Path + "~";
            try
            {
                File.WriteAllBytes(temporaryPath, encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray());
                File.Replace(temporaryPath, Path, null);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }
    }
}
