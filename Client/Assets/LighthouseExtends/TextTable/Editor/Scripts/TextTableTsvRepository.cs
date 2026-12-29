using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Detects the available language codes from the TSV folder.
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
    }
}
