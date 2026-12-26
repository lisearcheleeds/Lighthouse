using System;
using System.IO;
using System.Linq;
using LighthouseExtends.TextTable.Editor;
using UnityEditor;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// A temporary folder with TSV files. Files are written without a byte order mark and compared as they are.
    /// </summary>
    sealed class TextTableTestFolder : IDisposable
    {
        public readonly string path = System.IO.Path.GetFullPath(FileUtil.GetUniqueTempPathInProject());

        public TextTableTestFolder(params (string name, string content)[] files)
        {
            Directory.CreateDirectory(path);
            foreach (var (name, content) in files)
            {
                Write(name, content);
            }
        }

        public string[] FileNames => Directory.GetFiles(path).Select(System.IO.Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();

        public void Dispose()
        {
            Directory.Delete(path, true);
        }

        public string GetPath(string name)
        {
            return System.IO.Path.Combine(path, name);
        }

        public void Write(string name, string content)
        {
            File.WriteAllText(GetPath(name), content);
        }

        /// <summary>
        /// Gives a file another name, also one that differs only in upper and lower case.
        /// </summary>
        public void Rename(string name, string newName)
        {
            var content = Read(name);
            File.Delete(GetPath(name));
            Write(newName, content);
        }

        public string Read(string name)
        {
            return File.ReadAllText(GetPath(name));
        }

        /// <summary>
        /// Keeps a file open, as a spreadsheet application does.
        /// </summary>
        public IDisposable Lock(string name)
        {
            return new FileStream(GetPath(name), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }

        /// <summary>
        /// Lets every write to a file fail. A read-only file is not enough, because root can write it on Linux.
        /// </summary>
        public IDisposable RefuseWrites(string name)
        {
            return new WriteRefusal(GetPath(name));
        }

        public TextTableDocument LoadDocument()
        {
            var document = new TextTableDocument();
            document.Load(path);
            return document;
        }

        sealed class WriteRefusal : IDisposable
        {
            readonly Action<string, byte[]> writeAllBytes = EncodedTextFile.writeAllBytes;

            public WriteRefusal(string path)
            {
                EncodedTextFile.writeAllBytes = (target, content) =>
                {
                    if (System.IO.Path.GetFullPath(target) == path)
                    {
                        throw new IOException($"{target} cannot be written.");
                    }

                    writeAllBytes(target, content);
                };
            }

            public void Dispose()
            {
                EncodedTextFile.writeAllBytes = writeAllBytes;
            }
        }
    }
}
