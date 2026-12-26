using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using TextChanges = System.Collections.Generic.Dictionary<(string scope, string language, string key), (string text, string original)>;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// The texts of all TSV files in one folder, together with the changes that are not saved yet.
    /// A file is named {scope}.{language}.tsv. The scope is Global, or belongs to one scene or prefab.
    /// Names that differ only in upper and lower case are the same table.
    /// Unity keeps the changes while it reloads the scripts. Load reads the files again after that.
    /// </summary>
    [Serializable]
    sealed class TextTableDocument : ISerializationCallbackReceiver
    {
        public const string GlobalScope = "Global";

        // The original is what the file had when the change was made. Null means that there is no line for the key.
        // An empty text keeps the key in the scope, without a text in this language.
        TextChanges changes = new(TextTableNameComparer.Instance);

        readonly List<Conflict> conflicts = new();

        Dictionary<(string scope, string language), TextTableTsvFile> files = new(TextTableNameComparer.Instance);
        string folder = string.Empty;
        List<string> languages = new();
        List<string> readErrors = new();
        ILookup<string, string> savedScopes = IndexScopes(new Dictionary<(string scope, string language), TextTableTsvFile>());
        [SerializeField] List<TextChange> serializedChanges = new();

        public string Folder => folder;

        public IReadOnlyList<string> Languages => languages;

        /// <summary>
        /// The files that could not be read. Save refuses to write anything while there are such files.
        /// </summary>
        public IReadOnlyList<string> ReadErrors => readErrors;

        /// <summary>
        /// The texts that the last save did not replace, because somebody else has changed them since they were read.
        /// </summary>
        public IReadOnlyList<Conflict> Conflicts => conflicts;

        public bool HasChanges => changes.Values.Any(HasEffect);

        public IEnumerable<string> Scopes => files.Keys.Select(f => f.scope)
            .Concat(changes.Where(c => c.Value.text != null).Select(c => c.Key.scope))
            .Distinct(TextTableNameComparer.Names);

        public void OnBeforeSerialize()
        {
            serializedChanges = changes.Select(c => new TextChange
            {
                scope = c.Key.scope,
                language = c.Key.language,
                key = c.Key.key,
                text = c.Value.text,
                original = c.Value.original,
                hasText = c.Value.text != null,
                hasOriginal = c.Value.original != null
            }).ToList();
        }

        public void OnAfterDeserialize()
        {
            changes.Clear();
            foreach (var change in serializedChanges)
            {
                changes[(change.scope, change.language, change.key)] = (change.hasText ? change.text : null, change.hasOriginal ? change.original : null);
            }
        }

        /// <summary>
        /// Reads the files of a folder, also for the first time. The changes stay, and the next save writes them to this folder.
        /// </summary>
        public void Load(string newFolder)
        {
            folder = newFolder;
            files = ReadFiles(out readErrors);
            savedScopes = IndexScopes(files);
            languages = TextTableTsvRepository.DetectLanguages(folder)
                .Union(changes.Keys.Select(c => c.language), TextTableNameComparer.Names)
                .ToList();
            conflicts.Clear();
            DropObsoleteChanges();
        }

        public void DiscardChanges()
        {
            changes.Clear();
        }

        /// <summary>
        /// Returns the changes as they are now. RestoreChanges goes back to them.
        /// </summary>
        public Snapshot CopyChanges()
        {
            return new Snapshot(new TextChanges(changes, changes.Comparer));
        }

        public bool HasSameChanges(Snapshot snapshot)
        {
            return changes.Count == snapshot.changes.Count &&
                   changes.All(c => snapshot.changes.TryGetValue(c.Key, out var change) && change == c.Value);
        }

        public void RestoreChanges(Snapshot snapshot)
        {
            changes = new TextChanges(snapshot.changes, snapshot.changes.Comparer);
        }

        /// <summary>
        /// Returns null when the scope does not have the key in this language.
        /// </summary>
        public string GetText(string scope, string language, string key)
        {
            return changes.TryGetValue((scope, language, key), out var change) ? change.text : GetSavedText((scope, language, key));
        }

        public Dictionary<string, string> GetTexts(string scope, string key)
        {
            return languages.ToDictionary(language => language, language => GetText(scope, language, key));
        }

        public bool ContainsKey(string scope, string key)
        {
            return languages.Any(language => GetText(scope, language, key) != null);
        }

        public IEnumerable<string> GetKeys(string scope)
        {
            return files.Where(f => TextTableNameComparer.Names.Equals(f.Key.scope, scope)).SelectMany(f => f.Value.Texts.Keys)
                .Concat(changes.Keys.Where(c => TextTableNameComparer.Names.Equals(c.scope, scope)).Select(c => c.key))
                .Distinct()
                .Where(key => ContainsKey(scope, key));
        }

        public IEnumerable<string> GetScopes(string key)
        {
            return savedScopes[key]
                .Concat(changes.Keys.Where(c => c.key == key).Select(c => c.scope))
                .Distinct(TextTableNameComparer.Names)
                .Where(scope => ContainsKey(scope, key));
        }

        /// <summary>
        /// Returns the scope that has the text of a key, as seen from a scene or prefab: its own scope, then Global, then any other.
        /// Without a text in this language it is the scope that the key belongs to in other languages. A new key belongs to the own scope.
        /// </summary>
        public string FindScope(string ownScope, string language, string key)
        {
            var scopes = GetScopes(key).ToList();
            return new[] { ownScope, GlobalScope }.Concat(scopes).FirstOrDefault(scope => HasText(scope, language, key))
                   ?? new[] { GlobalScope, ownScope }.Concat(scopes).FirstOrDefault(scope => scopes.Contains(scope, TextTableNameComparer.Names))
                   ?? ownScope;
        }

        public void SetText(string scope, string language, string key, string text)
        {
            SetChange((scope, language, key), TextTableTsvFile.EscapeLineBreaks(text));

            // 1.1.0 wrote empty texts of Global keys to the files of the scenes. Such a line would hide the new text in the game.
            foreach (var other in GetScopes(key).Where(s => !TextTableNameComparer.Names.Equals(s, scope) && GetText(s, language, key) == string.Empty).ToList())
            {
                SetChange((other, language, key), null);
            }
        }

        /// <summary>
        /// Returns the languages in which the scope already has another text for the key.
        /// </summary>
        public List<string> FindOtherTexts(string scope, string key, IReadOnlyDictionary<string, string> texts)
        {
            return texts
                .Where(t => !string.IsNullOrEmpty(t.Value) && !string.IsNullOrEmpty(GetText(scope, t.Key, key)) && GetText(scope, t.Key, key) != t.Value)
                .Select(t => t.Key)
                .ToList();
        }

        /// <summary>
        /// Puts a key with its texts into a scope. Languages without a text keep what the scope has.
        /// </summary>
        public void SetTexts(string scope, string key, IReadOnlyDictionary<string, string> texts)
        {
            foreach (var (language, text) in texts)
            {
                if (!string.IsNullOrEmpty(text) || GetText(scope, language, key) == null)
                {
                    SetText(scope, language, key, text ?? string.Empty);
                }
            }
        }

        public void RemoveKey(string scope, string key)
        {
            foreach (var language in languages)
            {
                SetChange((scope, language, key), null);
            }
        }

        /// <summary>
        /// Takes out the texts of a key that is not in any file yet. Returns nothing for a key that is.
        /// </summary>
        public List<(string scope, string language, string text)> TakeNewTexts(string key)
        {
            if (savedScopes[key].Any())
            {
                return new List<(string, string, string)>();
            }

            var texts = changes
                .Where(c => c.Key.key == key && c.Value.text != null)
                .Select(c => (c.Key.scope, c.Key.language, c.Value.text))
                .ToList();
            foreach (var (scope, language, _) in texts)
            {
                changes.Remove((scope, language, key));
            }

            return texts;
        }

        /// <summary>
        /// Creates the files of a new language, one for every scope. The changes stay unsaved.
        /// </summary>
        public bool TryAddLanguage(string language, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(language) || language.Contains('.') || 0 <= language.IndexOfAny(Path.GetInvalidFileNameChars()))
            {
                error = $"\"{language}\" cannot be used as a language code, because the code becomes a part of the file name.";
            }
            else if (languages.Contains(language, TextTableNameComparer.Names))
            {
                error = $"The language \"{language}\" already exists.";
            }
            else
            {
                try
                {
                    Directory.CreateDirectory(folder);
                    foreach (var scope in FindFiles().Select(f => f.scope).Distinct(TextTableNameComparer.Names).DefaultIfEmpty(GlobalScope).ToList())
                    {
                        TextTableTsvFile.Create(GetPath(scope, language)).Write();
                    }
                }
                catch (Exception e)
                {
                    error = e.Message;
                }

                Load(folder);
            }

            return error == null;
        }

        /// <summary>
        /// Writes the changes to the files. What could not be written stays a change, and the next save writes it.
        /// Writes nothing when it would replace a text of somebody else. ResolveConflicts decides about these texts.
        /// </summary>
        public bool TrySave(out string error)
        {
            conflicts.Clear();
            try
            {
                // Somebody else may have changed the files since they were read. Only the lines of the changes are written.
                var latest = new TextTableDocument();
                latest.Load(folder);
                if (0 < latest.readErrors.Count)
                {
                    error = string.Join("\n", latest.readErrors);
                    return false;
                }

                FindConflicts(latest);
                if (0 < conflicts.Count)
                {
                    error = $"The text of '{conflicts[0].target.key}' has changed in {conflicts[0].FileName} since it was read.";
                    return false;
                }

                // First the texts, then the removals. When a file in between cannot be written, a moved text is in two files, not in none.
                Directory.CreateDirectory(folder);
                latest.WriteTexts(changes.Where(c => !string.IsNullOrEmpty(c.Value.text)).Select(c => (c.Key, c.Value.text)).ToList());
                latest.RemoveTexts(changes.Where(c => string.IsNullOrEmpty(c.Value.text) && HasEffect(c.Value)).Select(c => c.Key));

                changes.Clear();
                files = latest.files;
                savedScopes = IndexScopes(files);
                languages = latest.languages;
                readErrors = latest.readErrors;
                error = null;
                return true;
            }
            catch (Exception e)
            {
                // Some of the files may have been written.
                Load(folder);
                error = e.Message;
                return false;
            }
        }

        /// <summary>
        /// Lets the next save replace the texts in Conflicts, or gives up the changes of these texts.
        /// </summary>
        public void ResolveConflicts(bool replace)
        {
            foreach (var conflict in conflicts)
            {
                if (replace)
                {
                    changes[conflict.target] = (conflict.text, conflict.savedText);
                }
                else
                {
                    changes.Remove(conflict.target);
                }
            }

            conflicts.Clear();
        }

        /// <summary>
        /// A key that is only kept in its scope has no line in the file, and the save does not write one.
        /// </summary>
        static bool HasEffect((string text, string original) change)
        {
            return !string.IsNullOrEmpty(change.text) || change.original != null;
        }

        /// <summary>
        /// Lists the scopes of every key. The window asks for them for every cell that it draws.
        /// </summary>
        static ILookup<string, string> IndexScopes(Dictionary<(string scope, string language), TextTableTsvFile> files)
        {
            return files
                .SelectMany(f => f.Value.Texts.Keys, (f, key) => (key, f.Key.scope))
                .Distinct()
                .ToLookup(x => x.key, x => x.scope);
        }

        string GetSavedText((string scope, string language, string key) target)
        {
            return files.TryGetValue((target.scope, target.language), out var file) ? file.GetText(target.key) : null;
        }

        void SetChange((string scope, string language, string key) target, string text)
        {
            var savedText = GetSavedText(target);
            if (text == savedText)
            {
                changes.Remove(target);
            }
            else
            {
                changes[target] = (text, changes.TryGetValue(target, out var change) ? change.original : savedText);
            }
        }

        /// <summary>
        /// The file may have the text of a change by now, or a text for a key that has none here.
        /// </summary>
        void DropObsoleteChanges()
        {
            foreach (var (target, change) in changes.ToList())
            {
                var savedText = GetSavedText(target);
                if (savedText != null && (savedText == change.text || !HasEffect(change)))
                {
                    changes.Remove(target);
                }
            }
        }

        void FindConflicts(TextTableDocument latest)
        {
            foreach (var (target, change) in changes.Where(c => HasEffect(c.Value)))
            {
                var savedText = latest.GetSavedText(target);
                if (!string.IsNullOrEmpty(savedText) && savedText != change.original && savedText != change.text)
                {
                    conflicts.Add(new Conflict(target, change.text, savedText));
                }
            }
        }

        bool HasText(string scope, string language, string key)
        {
            // An empty text counts while it is being edited, so the next letter goes to the same scope.
            return changes.TryGetValue((scope, language, key), out var change)
                ? change.text != null
                : !string.IsNullOrEmpty(GetSavedText((scope, language, key)));
        }

        void WriteTexts(IReadOnlyList<((string scope, string language, string key) target, string text)> texts)
        {
            languages = languages.Union(texts.Select(t => t.target.language), TextTableNameComparer.Names).ToList();
            foreach (var scopeTexts in texts.GroupBy(t => t.target.scope, TextTableNameComparer.Names))
            {
                // The game may read all tables of a language, so a new table gets a file for every language, with or without texts.
                var scope = scopeTexts.Key;
                var table = files.Keys.Select(f => f.scope).Where(s => TextTableNameComparer.Names.Equals(s, scope)).OrderByDescending(s => s == scope).FirstOrDefault() ?? scope;
                foreach (var language in languages.Where(l => !files.ContainsKey((scope, l))))
                {
                    files.Add((table, language), TextTableTsvFile.Create(GetPath(table, language)));
                }

                foreach (var (target, text) in scopeTexts)
                {
                    files[(scope, target.language)].SetText(target.key, text);
                }
            }

            WriteChangedFiles();
        }

        void RemoveTexts(IEnumerable<(string scope, string language, string key)> targets)
        {
            // An empty text would show nothing in the game. Without the line it shows the key, so the missing text is noticed.
            foreach (var (scope, language, key) in targets)
            {
                if (files.TryGetValue((scope, language), out var file))
                {
                    file.Remove(key);
                }
            }

            WriteChangedFiles();
        }

        void WriteChangedFiles()
        {
            foreach (var file in files.Values.Where(f => f.IsChanged))
            {
                file.Write();
            }
        }

        Dictionary<(string scope, string language), TextTableTsvFile> ReadFiles(out List<string> errors)
        {
            errors = new List<string>();
            var result = new Dictionary<(string scope, string language), TextTableTsvFile>(TextTableNameComparer.Instance);
            foreach (var (path, scope, language) in FindFiles())
            {
                try
                {
                    if (!result.TryAdd((scope, language), TextTableTsvFile.Read(path)))
                    {
                        errors.Add($"{Path.GetFileName(path)}: The name differs only in upper and lower case from another file.");
                    }
                }
                catch (Exception e)
                {
                    errors.Add($"{Path.GetFileName(path)}: {e.Message}");
                }
            }

            return result;
        }

        IEnumerable<(string path, string scope, string language)> FindFiles()
        {
            if (!Directory.Exists(folder))
            {
                yield break;
            }

            foreach (var path in Directory.GetFiles(folder, "*.tsv"))
            {
                if (TextTableTsvFile.TryParseName(path, out var scope, out var language))
                {
                    yield return (path, scope, language);
                }
            }
        }

        string GetPath(string scope, string language)
        {
            return Path.Combine(folder, $"{scope}.{language}.tsv");
        }

        /// <summary>
        /// A text that somebody else has changed in the file, and that also has an unsaved change here.
        /// </summary>
        public readonly struct Conflict
        {
            public readonly (string scope, string language, string key) target;
            public readonly string text;
            public readonly string savedText;

            public Conflict((string scope, string language, string key) target, string text, string savedText)
            {
                this.target = target;
                this.text = text;
                this.savedText = savedText;
            }

            public string FileName => $"{target.scope}.{target.language}.tsv";
        }

        /// <summary>
        /// The changes at one moment.
        /// </summary>
        public sealed class Snapshot
        {
            internal readonly TextChanges changes;

            internal Snapshot(TextChanges changes)
            {
                this.changes = changes;
            }
        }

        // Unity does not serialize null: it becomes an empty string.
        [Serializable]
        class TextChange
        {
            public string scope;
            public string language;
            public string key;
            public string text;
            public string original;
            public bool hasText;
            public bool hasOriginal;
        }
    }
}
