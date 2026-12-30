using System;
using System.Collections.Generic;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// Windows and macOS do not tell Home.en.tsv and home.en.tsv apart. Scopes and languages in another case are the same everywhere,
    /// because a change of one name would otherwise undo a change of the other when both are written to the same file.
    /// </summary>
    sealed class TextTableNameComparer :
        IEqualityComparer<(string scope, string language)>,
        IEqualityComparer<(string scope, string language, string key)>
    {
        public static readonly TextTableNameComparer Instance = new();

        /// <summary>
        /// Compares single scopes or languages.
        /// </summary>
        public static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

        public bool Equals((string scope, string language) x, (string scope, string language) y)
        {
            return Names.Equals(x.scope, y.scope) && Names.Equals(x.language, y.language);
        }

        public int GetHashCode((string scope, string language) file)
        {
            return HashCode.Combine(Names.GetHashCode(file.scope), Names.GetHashCode(file.language));
        }

        public bool Equals((string scope, string language, string key) x, (string scope, string language, string key) y)
        {
            return x.key == y.key && Equals((x.scope, x.language), (y.scope, y.language));
        }

        public int GetHashCode((string scope, string language, string key) target)
        {
            return HashCode.Combine(GetHashCode((target.scope, target.language)), target.key);
        }
    }
}
