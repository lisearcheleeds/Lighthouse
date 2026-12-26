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

        /// <summary>
        /// A test sets this to let a write fail in the middle.
        /// </summary>
        public static Action<string, byte[]> writeAllBytes = File.WriteAllBytes;

        readonly byte[] content;
        readonly Encoding encoding;

        EncodedTextFile(string path, byte[] content, Encoding encoding)
        {
            var markLength = encoding.GetPreamble().Length;
            Path = path;
            Text = encoding.GetString(content, markLength, content.Length - markLength);
            this.content = content;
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

        public void Write(string text)
        {
            var newContent = encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();
            try
            {
                writeAllBytes(Path, newContent);
            }
            catch
            {
                RestoreCutFile(newContent);
                throw;
            }
        }

        /// <summary>
        /// A write empties the file first, so it may be cut now, for example because the disk is full.
        /// The old content needs no more space than before.
        /// </summary>
        void RestoreCutFile(byte[] newContent)
        {
            try
            {
                var written = File.ReadAllBytes(Path);
                if (written.Length < newContent.Length && newContent.Take(written.Length).SequenceEqual(written))
                {
                    File.WriteAllBytes(Path, content);
                }
            }
            catch (Exception)
            {
                // The caller gets the error of the write. A file that is locked was not changed.
            }
        }
    }
}
