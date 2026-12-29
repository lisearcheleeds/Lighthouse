using System;
using System.Collections.Generic;
using System.Linq;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// A text key that has no text in at least one language.
    /// </summary>
    [Serializable]
    sealed class MissingText
    {
        public string scope;
        public string hierarchyPath;
        public string textKey;
        public string languages;
        public string otherScopes;

        /// <summary>
        /// Checks every text key for every language.
        /// References are the text keys of the components: they need a text in Global or in the scope of their scene or prefab.
        /// Other keys of the TSV files may be used by code, which does not belong to a scope: they need a text anywhere.
        /// </summary>
        public static List<MissingText> Find(TextTableDocument document, IReadOnlyList<Reference> references)
        {
            var result = new List<MissingText>();
            foreach (var reference in references.Where(r => !string.IsNullOrEmpty(r.textKey)))
            {
                var scopes = new[] { reference.scope, TextTableDocument.GlobalScope };
                Add(result, document, reference.displayName, reference.hierarchyPath, reference.textKey, scopes);
            }

            var usedKeys = references.Select(r => r.textKey).ToHashSet();
            foreach (var key in document.Scopes.SelectMany(document.GetKeys).Distinct().Where(k => !usedKeys.Contains(k)))
            {
                var scopes = document.GetScopes(key).ToArray();
                Add(result, document, string.Join(", ", scopes), string.Empty, key, scopes);
            }

            return result;
        }

        static void Add(List<MissingText> result, TextTableDocument document, string displayName, string hierarchyPath, string textKey, string[] scopes)
        {
            bool HasText(string scope, string language)
            {
                return !string.IsNullOrEmpty(document.GetText(scope, language, textKey));
            }

            var languages = document.Languages.Where(language => !scopes.Any(scope => HasText(scope, language))).ToList();
            if (languages.Count == 0 && 0 < document.Languages.Count)
            {
                return;
            }

            result.Add(new MissingText
            {
                scope = displayName,
                hierarchyPath = hierarchyPath,
                textKey = textKey,
                languages = string.Join(", ", languages),
                otherScopes = string.Join(", ", document.Scopes.Except(scopes).Where(scope => languages.Any(language => HasText(scope, language))))
            });
        }

        /// <summary>
        /// The text key of one component in a scene or prefab.
        /// </summary>
        public readonly struct Reference
        {
            public readonly string scope;
            public readonly string displayName;
            public readonly string hierarchyPath;
            public readonly string textKey;

            public Reference(AssetEntry entry, string hierarchyPath, string textKey)
            {
                scope = entry.tsvBaseName;
                displayName = entry.displayName;
                this.hierarchyPath = hierarchyPath;
                this.textKey = textKey;
            }
        }
    }
}
