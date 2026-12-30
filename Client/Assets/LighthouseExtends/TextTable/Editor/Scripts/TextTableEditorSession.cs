using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// What the TextTable window edits: the texts of the TSV files, and the text keys of the components in one scene or prefab.
    /// Nothing is written before TrySave. The changes stay when Unity reloads the scripts or the scene.
    /// </summary>
    [Serializable]
    sealed class TextTableEditorSession
    {
        [SerializeField] string assetGuid = string.Empty;
        [SerializeField] TextTableDocument document = new();
        KeyEdit keyEdit;
        [SerializeField] List<TextKeyChange> textKeyChanges = new();

        public TextTableDocument Document => document;

        /// <summary>
        /// The scene or prefab that is shown, or null.
        /// </summary>
        public AssetEntry Entry { get; private set; }

        /// <summary>
        /// The components of the scene or prefab. Null while the scene is not open.
        /// </summary>
        public List<TextKeyRow> Rows { get; private set; }

        public bool HasChanges => document.HasChanges || 0 < textKeyChanges.Count;

        /// <summary>
        /// The text keys of a scene belong to the scene that is played and not to the asset while Unity is in Play Mode.
        /// </summary>
        public bool CanChangeTextKeys => Entry != null && !(Entry.isScene && EditorApplication.isPlaying);

        /// <summary>
        /// Shows another scene or prefab. Drops the changes, so the window has to ask before.
        /// </summary>
        public void Select(AssetEntry entry)
        {
            DiscardChanges();
            Entry = entry;
            assetGuid = entry == null ? string.Empty : AssetDatabase.AssetPathToGUID(entry.assetPath);
            RefreshRows();
        }

        /// <summary>
        /// Finds the scene or prefab in a new list of assets. It may have another name now, and it stays when it is not in the list.
        /// </summary>
        public void UpdateEntry(IEnumerable<AssetEntry> entries)
        {
            var assetPath = AssetDatabase.GUIDToAssetPath(assetGuid);
            Entry = entries.FirstOrDefault(e => e.assetPath == assetPath) ?? Entry;
        }

        public void DiscardChanges()
        {
            document.DiscardChanges();
            textKeyChanges.Clear();
            Rows = null;
        }

        /// <summary>
        /// Reads the components when there are none yet, or when they are gone because the scene was closed or loaded again.
        /// Returns true when the rows show something else now.
        /// </summary>
        public bool RefreshRows()
        {
            var isOpen = Entry != null && TextKeyComponentFinder.IsOpen(Entry);
            if (Rows == null && !isOpen)
            {
                return false;
            }

            if (Rows != null && isOpen && Rows.All(r => r.component != null))
            {
                return ReadTextKeys();
            }

            Rows = null;
            if (isOpen)
            {
                Rows = TextKeyComponentFinder.FindRows(Entry);
                RestoreTextKeys();
            }

            return true;
        }

        /// <summary>
        /// Returns the text keys of all components that are there now. The rows do not have those that are new. Unsaved keys count.
        /// </summary>
        public List<(string hierarchyPath, string textKey)> ReadAllTextKeys()
        {
            var unsavedKeys = Rows.Where(r => r.IsTextKeyChanged).ToLookup(r => (r.component, r.provider), r => r.textKey);
            return TextKeyComponentFinder.FindRows(Entry)
                .Select(r => (r.hierarchyPath, unsavedKeys[(r.component, r.provider)].FirstOrDefault() ?? r.textKey))
                .ToList();
        }

        public string GetText(string language, string key)
        {
            return document.GetText(FindScope(language, key), language, key) ?? string.Empty;
        }

        public void SetText(string language, string key, string text)
        {
            document.SetText(FindScope(language, key), language, key, text);
        }

        /// <summary>
        /// Returns the scope that the window shows for a key: Global when a text of it is there, otherwise where its texts are.
        /// </summary>
        public string GetScope(string key)
        {
            var scopes = document.Languages.Select(language => FindScope(language, key)).ToList();
            return scopes.Contains(TextTableDocument.GlobalScope)
                ? TextTableDocument.GlobalScope
                : scopes.FirstOrDefault(scope => scope != Entry.tsvBaseName) ?? Entry.tsvBaseName;
        }

        /// <summary>
        /// Gives the component another key. Texts that were typed for a key that is not saved yet follow, so the key can be corrected.
        /// The window calls this for every letter. That gives the same texts as the whole key at once:
        /// a key that is only there between two letters neither gets a text nor loses one.
        /// </summary>
        public void ChangeTextKey(TextKeyRow row, string textKey)
        {
            if (keyEdit != null && keyEdit.row == row && keyEdit.textKey == row.textKey && document.HasSameChanges(keyEdit.after))
            {
                document.RestoreChanges(keyEdit.before);
                row.typedTexts = keyEdit.typedTexts;
            }
            else
            {
                row.typedKey = TextTableTsvFile.IsValidKey(row.textKey) ? row.textKey : row.typedKey;
                keyEdit = new KeyEdit { row = row, before = document.CopyChanges(), typedTexts = row.typedTexts };
            }

            SetTextKey(row, textKey);

            // Without a key, the texts stay with the old one. They are still unsaved changes there.
            if (TextTableTsvFile.IsValidKey(textKey))
            {
                MoveTypedTexts(row);
            }

            keyEdit.textKey = textKey;
            keyEdit.after = document.CopyChanges();
        }

        /// <summary>
        /// Takes the key from the component. The texts stay with the key that it has now, also when the component gets another key.
        /// </summary>
        public void RemoveTextKey(TextKeyRow row)
        {
            keyEdit = null;
            row.typedKey = null;
            SetTextKey(row, string.Empty);
        }

        /// <summary>
        /// Removes a key from a scope, and from the components when it has no text left for them.
        /// </summary>
        public void DeleteKey(string scope, string key)
        {
            document.RemoveKey(scope, key);
            if (document.ContainsKey(Entry.tsvBaseName, key) || document.ContainsKey(TextTableDocument.GlobalScope, key))
            {
                return;
            }

            foreach (var row in Rows.Where(r => r.textKey == key))
            {
                SetTextKey(row, string.Empty);
                row.typedKey = null;
            }
        }

        /// <summary>
        /// Returns the texts that GlobalizeKey moves: those that the window shows for the key.
        /// </summary>
        public Dictionary<string, string> GetShownTexts(string key)
        {
            return document.Languages.ToDictionary(language => language, language => GetText(language, key));
        }

        /// <summary>
        /// Moves a key to Global. Other scopes than the own one keep their texts, except for those in removeFrom.
        /// </summary>
        public void GlobalizeKey(string key, IEnumerable<string> removeFrom)
        {
            MoveKey(key, GetShownTexts(key), removeFrom.Append(Entry.tsvBaseName), TextTableDocument.GlobalScope);
        }

        /// <summary>
        /// Moves a key from Global to the scope of the scene or prefab.
        /// </summary>
        public void LocalizeKey(string key)
        {
            MoveKey(key, document.GetTexts(TextTableDocument.GlobalScope, key), new[] { TextTableDocument.GlobalScope }, Entry.tsvBaseName);
        }

        /// <summary>
        /// Writes the texts to the TSV files and the text keys to the scene or prefab. What could not be written stays a change.
        /// </summary>
        public bool TrySave(out string error)
        {
            if (!document.TrySave(out error) || !TrySaveTextKeys(out error))
            {
                return false;
            }

            // Texts of a key that was given up for an existing one.
            Rows?.ForEach(r => r.typedTexts = new List<(string, string, string)>());
            keyEdit = null;
            return true;
        }

        string FindScope(string language, string key)
        {
            return document.FindScope(Entry.tsvBaseName, language, key);
        }

        void MoveKey(string key, IReadOnlyDictionary<string, string> texts, IEnumerable<string> from, string to)
        {
            foreach (var scope in from)
            {
                document.RemoveKey(scope, key);
            }

            document.SetTexts(to, key, texts);
        }

        void MoveTypedTexts(TextKeyRow row)
        {
            if (row.typedKey != null && Rows.All(r => r == row || r.textKey != row.typedKey))
            {
                var texts = document.TakeNewTexts(row.typedKey);
                row.typedTexts = 0 < texts.Count ? texts : row.typedTexts;
            }

            // The texts wait while the component has the key of other texts.
            if (!document.GetScopes(row.textKey).Any())
            {
                foreach (var (scope, language, text) in row.typedTexts)
                {
                    document.SetText(scope, language, row.textKey, text);
                }

                row.typedTexts = new List<(string, string, string)>();
            }
        }

        void SetTextKey(TextKeyRow row, string textKey)
        {
            row.textKey = textKey;
            textKeyChanges.RemoveAll(c => c.row == row);
            if (row.IsTextKeyChanged)
            {
                textKeyChanges.Add(new TextKeyChange
                {
                    componentId = GetComponentId(row.component),
                    rowIndex = Rows.IndexOf(row),
                    hierarchyPath = row.hierarchyPath,
                    textKey = textKey,
                    row = row
                });
            }
        }

        /// <summary>
        /// The key of a component can also be changed in the Inspector, or by an undo. An unsaved key stays.
        /// </summary>
        bool ReadTextKeys()
        {
            var isChanged = false;
            foreach (var row in Rows)
            {
                var textKey = row.ReadTextKey();
                if (textKey == row.savedTextKey)
                {
                    continue;
                }

                row.textKey = row.IsTextKeyChanged ? row.textKey : textKey;
                row.savedTextKey = textKey;
                isChanged = true;
            }

            // In Play Mode it is only the key of the game that has changed.
            textKeyChanges.RemoveAll(c => CanChangeTextKeys && c.row != null && !c.row.IsTextKeyChanged);
            return isChanged;
        }

        void RestoreTextKeys()
        {
            foreach (var change in textKeyChanges.ToList())
            {
                change.row = FindRow(change);
                if (change.row != null)
                {
                    change.row.textKey = change.textKey;
                }

                // The game may have destroyed the component in Play Mode. It is back afterwards.
                if (!CanChangeTextKeys || (change.row != null && change.row.IsTextKeyChanged))
                {
                    continue;
                }

                textKeyChanges.Remove(change);
                if (change.row == null)
                {
                    Debug.LogWarning($"[TextTable] The unsaved text key '{change.textKey}' of '{change.hierarchyPath}' is dropped, because the component no longer exists.");
                }
            }
        }

        TextKeyRow FindRow(TextKeyChange change)
        {
            if (GlobalObjectId.TryParse(change.componentId, out var id))
            {
                // The object of a component is another one after the scene was loaded again. The id stays the same.
                var component = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id);
                return component != null ? Rows.FirstOrDefault(r => r.component == component) : null;
            }

            var row = Rows.ElementAtOrDefault(change.rowIndex);
            return row?.hierarchyPath == change.hierarchyPath ? row : null;
        }

        /// <summary>
        /// Some versions of Unity 6 do not find the contents of a prefab by their id (UUM-101508).
        /// Returns an empty string for these. The place in the table has to do then.
        /// </summary>
        static string GetComponentId(Component component)
        {
            var id = GlobalObjectId.GetGlobalObjectIdSlow(component);
            return GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) == component ? id.ToString() : string.Empty;
        }

        bool TrySaveTextKeys(out string error)
        {
            error = null;
            if (textKeyChanges.Count == 0)
            {
                return true;
            }

            RefreshRows();
            if (Rows == null)
            {
                error = $"The text keys of {Entry?.displayName ?? AssetDatabase.GUIDToAssetPath(assetGuid)} are not saved, because it is not open.";
                return false;
            }

            if (!CanChangeTextKeys)
            {
                error = $"The text keys of {Entry.displayName} are not saved, because a scene cannot be saved in Play Mode.";
                return false;
            }

            foreach (var row in Rows.Where(r => r.IsTextKeyChanged))
            {
                row.provider.SetTextKey(row.component, row.textKey);
                row.savedTextKey = row.textKey;
            }

            textKeyChanges.Clear();
            if (!Entry.isScene)
            {
                AssetDatabase.SaveAssets();
            }
            else if (!EditorSceneManager.SaveScene(SceneManager.GetSceneByPath(Entry.assetPath)))
            {
                error = $"The text keys of {Entry.displayName} are set, but the scene could not be saved.";
            }

            return error == null;
        }

        /// <summary>
        /// What was there before the first letter in the key field of a component, and what is there after the last one.
        /// </summary>
        class KeyEdit
        {
            public TextTableDocument.Snapshot after;
            public TextTableDocument.Snapshot before;
            public TextKeyRow row;
            public string textKey;
            public List<(string scope, string language, string text)> typedTexts;
        }

        [Serializable]
        class TextKeyChange
        {
            public string componentId;
            public int rowIndex;
            public string hierarchyPath;
            public string textKey;
            [NonSerialized] public TextKeyRow row;
        }
    }
}
