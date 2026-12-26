using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Static utility for reading TSV files and detecting available language codes from the TSV folder.
    /// </summary>
    public static class TextTableTsvRepository
    {
        public static List<string> DetectLanguages(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return new List<string>();
            }

            return Directory.GetFiles(folder, "*.tsv")
                .Select(f => Path.GetFileNameWithoutExtension(f))
                .Where(n => n.Contains('.'))
                .Select(n => n.Substring(n.LastIndexOf('.') + 1))
                .Distinct()
                .OrderBy(l => l)
                .ToList();
        }

        public static (Dictionary<string, Dictionary<string, string>> data,
            Dictionary<string, Dictionary<string, string>> sourceMap,
            List<string> errors)
            LoadAllTsvData(string folder)
        {
            var data = new Dictionary<string, Dictionary<string, string>>();
            var sourceMap = new Dictionary<string, Dictionary<string, string>>();
            var errors = new List<string>();

            if (!Directory.Exists(folder))
            {
                return (data, sourceMap, errors);
            }

            foreach (var file in Directory.GetFiles(folder, "*.tsv"))
            {
                if (!TextTableTsvFile.TryParseName(file, out var baseName, out var lang))
                {
                    continue;
                }

                try
                {
                    foreach (var (key, text) in TextTableTsvFile.Read(file).Texts)
                    {
                        if (!data.ContainsKey(key))
                        {
                            data[key] = new Dictionary<string, string>();
                            sourceMap[key] = new Dictionary<string, string>();
                        }

                        data[key][lang] = text;
                        sourceMap[key][lang] = baseName;
                    }
                }
                catch (Exception e)
                {
                    errors.Add(
                        $"'{Path.GetFileName(file)}': {e.Message} (Fix: Ensure the file is not open in another app and is encoded as UTF-8)");
                    Debug.LogException(e);
                }
            }

            return (data, sourceMap, errors);
        }
    }
}
