using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LighthouseExtends.TextTable.Editor
{
    /// <summary>
    /// EditorWindow for editing LHTextMeshPro text keys and TSV translations across Scenes and Prefabs.
    /// Provides LHTextMeshPro View and TextKey View tabs, language addition, Global/Local key management,
    /// and duplicate and missing key checks.
    /// The components come from ITextKeyComponentProvider. LHTextMeshPro is provided by the TextMeshPro package.
    /// This class draws and asks. TextTableEditorSession has the data and the unsaved changes.
    /// </summary>
    public class TextTableEditorWindow : EditorWindow
    {
        const string MenuPath = "Lighthouse/TextTable/Open Editor";
        const string SettingsDefaultDirectory = "Assets/Settings/Lighthouse";
        const float LeftPanelMinWidth = 120f;
        const float LeftPanelDefaultWidth = 220f;
        const float ResizeHandleWidth = 4f;
        const float ColHandleWidth = 6f;
        const float MinColWidth = 60f;
        const float DeleteButtonWidth = 22f;
        const float ActionButtonWidth = 60f;
        const float ScopeColWidth = 64f;

        readonly List<Rect> colHandleRects = new();
        readonly List<float> langColWidths = new();

        [SerializeField] TableViewTab activeTab;
        Rect addLanguageButtonRect;
        string assetListError;
        Vector2 assetListScroll;
        GUIStyle deleteButtonStyle;
        GUIStyle dirtyTextFieldStyle;
        bool isResizingPanel;
        float keyColWidth = 180f;
        GUIStyle leftAlignedButtonStyle;
        float leftPanelWidth = LeftPanelDefaultWidth;
        float pathColWidth = 200f;
        int pendingFocusRowIndex = -1;
        bool autoNewLine = true;
        float placeholderColWidth = 160f;
        List<AssetEntry> prefabEntries = new();
        bool resetTextFocus;
        float resizeStartColWidth;
        float resizeStartMouseX;
        int resizingColIndex = -1;
        List<AssetEntry> sceneEntries = new();
        TextTableEditorSession session = new();
        [SerializeField] string sessionKey;
        [SerializeField] TextTableEditorSettings settings;
        string tableLoadError;
        Vector2 tableScroll;

        internal TextTableEditorSession Session => session;

        IReadOnlyList<string> Languages => session.Document.Languages;
        string TableFolder => settings != null ? settings.AbsoluteTextTableFolderPath : string.Empty;

        // ─────────────────────────────────────────────────────────────────
        // EditorWindow lifecycle
        // ─────────────────────────────────────────────────────────────────

        [MenuItem(MenuPath)]
        static void Open()
        {
            GetWindow<TextTableEditorWindow>("TextTable Editor");
        }

        /// <summary>
        /// Unity calls this when the user wants to save before the window is closed. The window stays open when that was not possible.
        /// </summary>
        public override void SaveChanges()
        {
            hasUnsavedChanges = !Save();
        }

        public override void DiscardChanges()
        {
            session.DiscardChanges();
            base.DiscardChanges();
        }

        internal void OnEnable()
        {
            saveChangesMessage = "The TextTable window has unsaved changes.";
            EditorApplication.projectChanged += RefreshAssetList;
            if (settings == null)
            {
                LoadOrCreateSettings();
            }

            // This is also called after Unity has reloaded the scripts. The unsaved changes are still there then.
            sessionKey = string.IsNullOrEmpty(sessionKey) ? Guid.NewGuid().ToString() : sessionKey;
            session = JsonUtility.FromJson<TextTableEditorSession>(SessionState.GetString(sessionKey, "{}"));
            SessionState.EraseString(sessionKey);

            RefreshAssetList();
            LoadTable(() => session.Document.Load(TableFolder));
        }

        internal void OnDisable()
        {
            // The changes are not a serialized field of the window. They would become a part of the window layouts,
            // and come back when the user loads such a layout later, maybe in another project.
            SessionState.SetString(sessionKey, JsonUtility.ToJson(session));
            EditorApplication.projectChanged -= RefreshAssetList;
        }

        void OnGUI()
        {
            if (Event.current.type == EventType.Layout)
            {
                RefreshRows();
                SyncLangColWidths();
            }

            if (resetTextFocus)
            {
                // A text field that is being edited keeps its own text and would write it into the new table.
                // Every window has its own keyboardControl, so nobody is interrupted who types in the Inspector.
                resetTextFocus = false;
                GUIUtility.keyboardControl = 0;
            }

            EnsureStyles();
            DrawToolbar();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawAssetList();
                DrawPanelResizeHandle();
                DrawTable();
            }

            HandlePanelResize();
            HandleColumnResize();

            hasUnsavedChanges = session.HasChanges;
        }

        // ─────────────────────────────────────────────────────────────────
        // Styles
        // ─────────────────────────────────────────────────────────────────

        void EnsureStyles()
        {
            if (leftAlignedButtonStyle == null)
            {
                leftAlignedButtonStyle = new GUIStyle(EditorStyles.miniButton)
                {
                    alignment = TextAnchor.MiddleLeft
                };
            }

            if (dirtyTextFieldStyle == null)
            {
                dirtyTextFieldStyle = new GUIStyle(EditorStyles.textField);
                dirtyTextFieldStyle.normal.textColor = new Color(1f, 0.85f, 0f);
                dirtyTextFieldStyle.focused.textColor = new Color(1f, 0.85f, 0f);
            }

            if (deleteButtonStyle == null)
            {
                deleteButtonStyle = new GUIStyle(EditorStyles.miniButton);
                deleteButtonStyle.normal.textColor = new Color(0.9f, 0.3f, 0.3f);
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // Toolbar
        // ─────────────────────────────────────────────────────────────────

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var next = (TextTableEditorSettings)EditorGUILayout.ObjectField(
                    settings, typeof(TextTableEditorSettings), false, GUILayout.Width(320));
                if (next != settings)
                {
                    TryChangeSettings(next);
                }

                using (new EditorGUI.DisabledScope(settings == null))
                {
                    if (GUILayout.Button("Check Duplicates", EditorStyles.toolbarButton, GUILayout.Width(110)))
                    {
                        CheckDuplicateKeys();
                    }

                    if (GUILayout.Button("Check Missing", EditorStyles.toolbarButton, GUILayout.Width(100)))
                    {
                        CheckMissingTexts();
                    }

                    var newAutoNewLine = GUILayout.Toggle(
                        autoNewLine,
                        new GUIContent(@"\n as ↵", @"When enabled, \n in TSV values is shown as a real newline in text fields and converted back on edit."),
                        EditorStyles.toolbarButton,
                        GUILayout.Width(70));
                    if (newAutoNewLine != autoNewLine)
                    {
                        autoNewLine = newAutoNewLine;
                        Repaint();
                    }
                }

                GUILayout.FlexibleSpace();

                using (new EditorGUI.DisabledScope(settings == null))
                {
                    if (GUILayout.Button("Add Language", EditorStyles.toolbarButton, GUILayout.Width(90)))
                    {
                        var rect = addLanguageButtonRect;
                        EditorApplication.delayCall += () => PopupWindow.Show(rect, new AddLanguagePopup(AddLanguage));
                    }

                    if (Event.current.type == EventType.Repaint)
                    {
                        addLanguageButtonRect = GUILayoutUtility.GetLastRect();
                    }
                }

                using (new EditorGUI.DisabledScope(session.Entry == null))
                {
                    if (GUILayout.Button("Reload", EditorStyles.toolbarButton, GUILayout.Width(60)))
                    {
                        ReloadTableData();
                    }
                }

                using (new EditorGUI.DisabledScope(!session.HasChanges))
                {
                    if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(60)))
                    {
                        Save();
                    }
                }
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // Asset list panel
        // ─────────────────────────────────────────────────────────────────

        void DrawAssetList()
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(leftPanelWidth), GUILayout.ExpandHeight(true)))
            {
                assetListScroll = EditorGUILayout.BeginScrollView(assetListScroll);

                if (!string.IsNullOrEmpty(assetListError))
                {
                    EditorGUILayout.HelpBox(assetListError, MessageType.Error);
                    if (GUILayout.Button("Retry", GUILayout.Width(leftPanelWidth - 8)))
                    {
                        RefreshAssetList();
                    }
                }
                else
                {
                    DrawAssetGroup("Scenes", sceneEntries);
                    GUILayout.Space(6);
                    DrawAssetGroup("Prefabs", prefabEntries);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        void DrawAssetGroup(string label, List<AssetEntry> entries)
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);

            var groups = entries
                .GroupBy(e => Path.GetDirectoryName(e.assetPath).Replace('\\', '/'))
                .OrderBy(g => g.Key);

            foreach (var group in groups)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.LabelField(group.Key, EditorStyles.miniLabel, GUILayout.Width(leftPanelWidth - 16));
                EditorGUI.indentLevel--;

                foreach (var entry in group)
                {
                    DrawAssetButton(entry);
                }
            }
        }

        void DrawAssetButton(AssetEntry entry)
        {
            var isSelected = session.Entry == entry;
            using (new BackgroundColorScope(isSelected ? new Color(0.4f, 0.6f, 1f) : Color.white))
            {
                if (GUILayout.Button(entry.displayName, leftAlignedButtonStyle) && TrySelectAsset(entry))
                {
                    var asset = AssetDatabase.LoadAssetAtPath<Object>(entry.assetPath);
                    if (asset != null)
                    {
                        EditorGUIUtility.PingObject(asset);
                        if (!entry.isScene)
                        {
                            Selection.activeObject = asset;
                        }
                    }
                }
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // Panel and column resize
        // ─────────────────────────────────────────────────────────────────

        void DrawPanelResizeHandle()
        {
            var handleRect = GUILayoutUtility.GetRect(ResizeHandleWidth, 0,
                GUILayout.Width(ResizeHandleWidth), GUILayout.ExpandHeight(true));
            EditorGUIUtility.AddCursorRect(handleRect, MouseCursor.ResizeHorizontal);
            EditorGUI.DrawRect(handleRect, new Color(0f, 0f, 0f, 0.2f));

            if (Event.current.type == EventType.MouseDown && handleRect.Contains(Event.current.mousePosition))
            {
                isResizingPanel = true;
                Event.current.Use();
            }
        }

        void HandlePanelResize()
        {
            if (!isResizingPanel)
            {
                return;
            }

            if (Event.current.type == EventType.MouseDrag)
            {
                leftPanelWidth = Mathf.Max(LeftPanelMinWidth, Event.current.mousePosition.x);
                Repaint();
                Event.current.Use();
            }
            else if (Event.current.type == EventType.MouseUp)
            {
                isResizingPanel = false;
                Event.current.Use();
            }
        }

        void HandleColumnResize()
        {
            if (activeTab != TableViewTab.LHTextMeshPro)
            {
                return;
            }

            var e = Event.current;

            for (var i = 0; i < colHandleRects.Count; i++)
            {
                EditorGUIUtility.AddCursorRect(colHandleRects[i], MouseCursor.ResizeHorizontal);
            }

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                for (var i = 0; i < colHandleRects.Count; i++)
                {
                    if (!colHandleRects[i].Contains(e.mousePosition))
                    {
                        continue;
                    }

                    resizingColIndex = i;
                    resizeStartMouseX = e.mousePosition.x;
                    resizeStartColWidth = GetColWidth(i);
                    e.Use();
                    break;
                }
            }
            else if (e.type == EventType.MouseDrag && 0 <= resizingColIndex)
            {
                SetColWidth(resizingColIndex, resizeStartColWidth + (e.mousePosition.x - resizeStartMouseX));
                Repaint();
                e.Use();
            }
            else if (e.type == EventType.MouseUp && 0 <= resizingColIndex)
            {
                resizingColIndex = -1;
                e.Use();
            }
        }

        float GetColWidth(int index)
        {
            if (index == 0) { return pathColWidth; }
            if (index == 1) { return placeholderColWidth; }
            if (index == 2) { return keyColWidth; }

            var li = index - 3;
            return li < langColWidths.Count ? langColWidths[li] : 160f;
        }

        void SetColWidth(int index, float width)
        {
            var w = Mathf.Max(MinColWidth, width);
            if (index == 0) { pathColWidth = w; return; }
            if (index == 1) { placeholderColWidth = w; return; }
            if (index == 2) { keyColWidth = w; return; }

            var li = index - 3;
            if (li < langColWidths.Count)
            {
                langColWidths[li] = w;
            }
        }

        void SyncLangColWidths()
        {
            while (langColWidths.Count < Languages.Count)
            {
                langColWidths.Add(160f);
            }

            while (Languages.Count < langColWidths.Count)
            {
                langColWidths.RemoveAt(langColWidths.Count - 1);
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // Table (dispatcher)
        // ─────────────────────────────────────────────────────────────────

        void DrawTable()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                if (session.Entry == null)
                {
                    EditorGUILayout.HelpBox("Select a Scene or Prefab from the list.", MessageType.Info);
                    return;
                }

                DrawTabBar();

                if (!string.IsNullOrEmpty(tableLoadError) || 0 < session.Document.ReadErrors.Count)
                {
                    EditorGUILayout.HelpBox(string.IsNullOrEmpty(tableLoadError) ? GetReadErrorMessage() : tableLoadError, MessageType.Error);
                    if (GUILayout.Button("Retry"))
                    {
                        LoadTable(() => session.Document.Load(TableFolder));
                    }

                    return;
                }

                if (session.Rows == null)
                {
                    EditorGUILayout.HelpBox($"The scene {session.Entry.displayName} is not open.", MessageType.Info);
                    using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                    {
                        if (GUILayout.Button("Open Scene"))
                        {
                            TryOpenScene(session.Entry);
                        }
                    }

                    return;
                }

                if (Languages.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        $"No TSV files found.\nFix: Check 'Text Table Folder Path' in Settings, or add a language via Add Language.\nPath: {settings?.TextTableFolderPath}",
                        MessageType.Warning);
                }

                if (activeTab == TableViewTab.LHTextMeshPro && !TextKeyComponentFinder.HasProvider)
                {
                    EditorGUILayout.HelpBox(
                        "Install the package Lighthouse Extends - TextMeshPro to edit the text keys of LHTextMeshPro here.",
                        MessageType.Info);
                }

                DrawTableHeader();

                tableScroll = EditorGUILayout.BeginScrollView(tableScroll);

                if (activeTab == TableViewTab.LHTextMeshPro)
                {
                    var rows = session.Rows;
                    for (var i = 0; i < rows.Count; i++)
                    {
                        DrawLHTextMeshProRow(rows[i], i);
                    }
                }
                else
                {
                    DrawTextKeyView();
                }

                EditorGUILayout.EndScrollView();
            }
        }

        void DrawTabBar()
        {
            var newTab = (TableViewTab)GUILayout.Toolbar(
                (int)activeTab,
                new[] { "LHTextMeshPro View", "TextKey View" },
                EditorStyles.toolbarButton);

            if (newTab != activeTab)
            {
                activeTab = newTab;
                pendingFocusRowIndex = -1;
                Repaint();
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // LHTextMeshPro view
        // ─────────────────────────────────────────────────────────────────

        void DrawTableHeader()
        {
            if (activeTab == TableViewTab.LHTextMeshPro)
            {
                DrawLHTextMeshProHeader();
            }
        }

        void DrawLHTextMeshProHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                DrawHeaderCell("Hierarchy Path", 0);
                DrawHeaderCell("PlaceHolder", 1);
                DrawHeaderCell("TextKey", 2);
                EditorGUILayout.LabelField("Scope", EditorStyles.toolbarButton, GUILayout.Width(ScopeColWidth));
                for (var i = 0; i < Languages.Count; i++)
                {
                    DrawHeaderCell(Languages[i], 3 + i);
                }
            }
        }

        void DrawHeaderCell(string label, int colIndex)
        {
            var width = GetColWidth(colIndex);
            EditorGUILayout.LabelField(label, EditorStyles.toolbarButton, GUILayout.Width(width));

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            var cellRect = GUILayoutUtility.GetLastRect();
            var handleRect = new Rect(cellRect.xMax - ColHandleWidth * 0.5f, cellRect.y, ColHandleWidth,
                cellRect.height);

            while (colHandleRects.Count <= colIndex)
            {
                colHandleRects.Add(Rect.zero);
            }

            colHandleRects[colIndex] = handleRect;
        }

        void DrawLHTextMeshProRow(TextKeyRow row, int rowIndex)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                // Column 1: Hierarchy Path
                if (GUILayout.Button(row.hierarchyPath, leftAlignedButtonStyle, GUILayout.Width(pathColWidth)))
                {
                    SelectGameObject(row);
                }

                // Column 2: PlaceHolder (selectable, multiline)
                var placeholderDisplay = row.placeholderText.Replace("\\n", "\n");
                var placeholderLineCount = Mathf.Max(1, placeholderDisplay.Count(c => c == '\n') + 1);
                var placeholderHeight = placeholderLineCount * EditorGUIUtility.singleLineHeight;
                EditorGUILayout.SelectableLabel(placeholderDisplay,
                    GUILayout.Width(placeholderColWidth),
                    GUILayout.Height(placeholderHeight));

                // Column 3: TextKey (yellow if unsaved)
                var controlName = $"TextKeyField_{rowIndex}";
                GUI.SetNextControlName(controlName);
                var keyStyle = row.IsTextKeyChanged ? dirtyTextFieldStyle : EditorStyles.textField;
                using (new EditorGUI.DisabledScope(!session.CanChangeTextKeys))
                {
                    var nextKey = EditorGUILayout.TextField(row.textKey, keyStyle, GUILayout.Width(keyColWidth));
                    if (nextKey != row.textKey)
                    {
                        // A cell of a spreadsheet comes with a tab or a line end, and the text field makes a space of the line end.
                        session.ChangeTextKey(row, nextKey.Replace("\t", string.Empty).Trim());
                    }
                }

                // Focus request from TextKey View
                if (pendingFocusRowIndex == rowIndex)
                {
                    EditorGUI.FocusTextInControl(controlName);
                    pendingFocusRowIndex = -1;
                }

                // Scope column
                var scope = session.GetScope(row.textKey);
                var isGlobal = scope == TextTableDocument.GlobalScope;
                var scopeLabel = isGlobal ? "(Global)" : scope == session.Entry.tsvBaseName ? "(Local)" : "(Other)";
                var scopeColor = isGlobal ? new Color(0.4f, 0.75f, 1f) : new Color(0.6f, 0.6f, 0.6f);
                var prevColor = GUI.contentColor;
                GUI.contentColor = scopeColor;
                EditorGUILayout.LabelField(new GUIContent(scopeLabel, $"The texts of this key are in {scope}.*.tsv"), EditorStyles.miniLabel, GUILayout.Width(ScopeColWidth));
                GUI.contentColor = prevColor;

                // Column 4+: Language text
                for (var i = 0; i < Languages.Count; i++)
                {
                    var lang = Languages[i];
                    var colW = i < langColWidths.Count ? langColWidths[i] : 160f;
                    var hasKey = TextTableTsvFile.IsValidKey(row.textKey);
                    var current = hasKey ? session.GetText(lang, row.textKey) : string.Empty;

                    var langControlName = $"LangField_{rowIndex}_{lang}";
                    GUI.SetNextControlName(langControlName);

                    var displayValue = autoNewLine ? current.Replace("\\n", "\n") : current;
                    var lineCount = Mathf.Max(1, displayValue.Count(c => c == '\n') + 1);
                    var cellHeight = Mathf.Min(lineCount * EditorGUIUtility.singleLineHeight + 4f, 160f);

                    using (new EditorGUI.DisabledScope(!hasKey))
                    {
                        var nextDisplay = EditorGUILayout.TextArea(displayValue, GUILayout.Width(colW), GUILayout.Height(cellHeight));
                        if (hasKey && nextDisplay != displayValue)
                        {
                            session.SetText(lang, row.textKey, nextDisplay);
                        }
                    }
                }
            }

            EditorGUILayout.Space(1);
        }

        // ─────────────────────────────────────────────────────────────────
        // TextKey view
        // ─────────────────────────────────────────────────────────────────

        void DrawTextKeyView()
        {
            var rows = session.Rows;
            var globalKeys = session.Document.GetKeys(TextTableDocument.GlobalScope).ToHashSet();
            var localTsvKeys = session.Document.GetKeys(session.Entry.tsvBaseName).ToHashSet();
            localTsvKeys.UnionWith(rows.Select(r => r.textKey).Where(key => !string.IsNullOrEmpty(key) && !globalKeys.Contains(key)));

            if (0 < globalKeys.Count)
            {
                EditorGUILayout.LabelField("Global", EditorStyles.boldLabel);
                EditorGUILayout.Space(2);

                foreach (var key in globalKeys.OrderBy(k => k))
                {
                    var refs = rows.Where(r => r.textKey == key).ToList();
                    DrawTextKeyGroupRow(key, true);

                    foreach (var row in refs)
                    {
                        DrawTextKeyChildRow(row);
                    }

                    EditorGUILayout.Space(2);
                }

                EditorGUILayout.Space(6);
            }

            if (0 < localTsvKeys.Count)
            {
                EditorGUILayout.LabelField(session.Entry.tsvBaseName, EditorStyles.boldLabel);
                EditorGUILayout.Space(2);

                foreach (var key in localTsvKeys.OrderBy(k => k))
                {
                    var refs = rows.Where(r => r.textKey == key).ToList();
                    DrawTextKeyGroupRow(key, false);

                    foreach (var row in refs)
                    {
                        DrawTextKeyChildRow(row);
                    }

                    EditorGUILayout.Space(2);
                }
            }
        }

        void DrawTextKeyGroupRow(string key, bool isGlobal)
        {
            var rowRect = EditorGUILayout.BeginHorizontal();

            if (Event.current.type == EventType.Repaint && 0 < rowRect.height)
            {
                EditorGUI.DrawRect(rowRect, new Color(0f, 0f, 0f, 0.1f));
            }

            var label = isGlobal ? "Localize" : "Globalize";
            if (GUILayout.Button(label, EditorStyles.miniButton, GUILayout.Width(ActionButtonWidth)))
            {
                if (isGlobal)
                {
                    LocalizeKey(key);
                }
                else
                {
                    GlobalizeKey(key);
                }
            }

            // This also takes the key from the components.
            using (new EditorGUI.DisabledScope(!session.CanChangeTextKeys))
            {
                if (GUILayout.Button("×", deleteButtonStyle, GUILayout.Width(DeleteButtonWidth)))
                {
                    session.DeleteKey(isGlobal ? TextTableDocument.GlobalScope : session.Entry.tsvBaseName, key);
                }
            }

            EditorGUILayout.SelectableLabel(key, EditorStyles.boldLabel,
                GUILayout.ExpandWidth(false), GUILayout.Height(EditorGUIUtility.singleLineHeight));

            var preview = GetTextKeyPreview(key);
            if (!string.IsNullOrEmpty(preview))
            {
                EditorGUILayout.LabelField(preview, EditorStyles.miniLabel);
            }

            EditorGUILayout.EndHorizontal();
        }

        void DrawTextKeyChildRow(TextKeyRow row)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(ActionButtonWidth + DeleteButtonWidth);

                using (new EditorGUI.DisabledScope(!session.CanChangeTextKeys))
                {
                    if (GUILayout.Button("×", deleteButtonStyle, GUILayout.Width(DeleteButtonWidth)))
                    {
                        session.RemoveTextKey(row);
                    }
                }

                if (GUILayout.Button(row.hierarchyPath, leftAlignedButtonStyle))
                {
                    SwitchToLHTextMeshProViewAndFocus(row);
                }
            }
        }

        internal void SwitchToLHTextMeshProViewAndFocus(TextKeyRow row)
        {
            var rowIndex = session.Rows.IndexOf(row);
            if (rowIndex < 0)
            {
                return;
            }

            activeTab = TableViewTab.LHTextMeshPro;
            pendingFocusRowIndex = rowIndex;

            var estimatedRowHeight = EditorGUIUtility.singleLineHeight + 3f;
            tableScroll.y = rowIndex * estimatedRowHeight;

            Repaint();
        }

        // ─────────────────────────────────────────────────────────────────
        // GameObject selection
        // ─────────────────────────────────────────────────────────────────

        void SelectGameObject(TextKeyRow row)
        {
            if (session.Entry.isScene)
            {
                Selection.activeGameObject = row.component.gameObject;
            }
            else
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(session.Entry.assetPath);
                if (prefab == null)
                {
                    return;
                }

                AssetDatabase.OpenAsset(prefab);
                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                if (stage == null)
                {
                    return;
                }

                var go = FindGameObjectByPath(stage.prefabContentsRoot, row.hierarchyPath);
                if (go != null)
                {
                    Selection.activeGameObject = go;
                }
            }
        }

        static GameObject FindGameObjectByPath(GameObject root, string path)
        {
            var parts = path.Split('/');
            if (parts.Length == 0 || root.name != parts[0])
            {
                return null;
            }

            var current = root;
            for (var i = 1; i < parts.Length; i++)
            {
                Transform found = null;
                foreach (Transform child in current.transform)
                {
                    if (child.name == parts[i])
                    {
                        found = child;
                        break;
                    }
                }

                if (found == null)
                {
                    return null;
                }

                current = found.gameObject;
            }

            return current;
        }

        // ─────────────────────────────────────────────────────────────────
        // Globalize / Localize
        // ─────────────────────────────────────────────────────────────────

        internal void GlobalizeKey(string key)
        {
            var otherScopes = session.Document.GetScopes(key)
                .Except(new[] { TextTableDocument.GlobalScope, session.Entry.tsvBaseName }, TextTableNameComparer.Names)
                .ToList();
            var removeFrom = new List<string>();

            if (0 < otherScopes.Count)
            {
                var message =
                    $"The key \"{key}\" also exists in the following TSV files:\n\n{TextTableDialog.ToList(otherScopes)}\n\n" +
                    "After globalizing, these files will still define the same key, " +
                    "causing a runtime duplicate (last-loaded file wins).\n\n" +
                    "Remove this key from those files on Save?";

                var choice = TextTableDialog.Choose("Duplicate Key Detected", message, "Remove on Save", "Keep As-Is");

                if (choice == 1)
                {
                    return;
                }

                if (choice == 0)
                {
                    removeFrom = otherScopes;
                }
            }

            if (ConfirmReplacing(key, TextTableDocument.GlobalScope, session.GetShownTexts(key)))
            {
                session.GlobalizeKey(key, removeFrom);
            }
        }

        void LocalizeKey(string key)
        {
            if (ConfirmReplacing(key, session.Entry.tsvBaseName, session.Document.GetTexts(TextTableDocument.GlobalScope, key)))
            {
                session.LocalizeKey(key);
            }
        }

        bool ConfirmReplacing(string key, string scope, IReadOnlyDictionary<string, string> texts)
        {
            var otherTexts = session.Document.FindOtherTexts(scope, key, texts)
                .Select(lang => $"{lang}: {TextTableDialog.Shorten(session.Document.GetText(scope, lang, key))}")
                .ToList();
            return otherTexts.Count == 0 || TextTableDialog.Confirm(
                "Replace Texts",
                $"{scope} already has other texts for the key \"{key}\":\n\n{TextTableDialog.ToList(otherTexts)}\n\nReplace them?",
                "Replace");
        }

        // ─────────────────────────────────────────────────────────────────
        // Check operations
        // ─────────────────────────────────────────────────────────────────

        void CheckDuplicateKeys()
        {
            if (!TryReadFilesForCheck())
            {
                return;
            }

            var document = session.Document;
            var duplicates = document.Scopes
                .SelectMany(scope => document.GetKeys(scope).Select(key => (key, scope)))
                .GroupBy(x => x.key, x => x.scope)
                .Where(g => 1 < g.Count())
                .OrderBy(g => g.Key)
                .Select(g => (g.Key, g.ToHashSet()))
                .ToList();

            if (duplicates.Count == 0)
            {
                TextTableDialog.Tell("No Duplicates", "No duplicate TextKeys found across scopes.");
                return;
            }

            DuplicateKeysWindow.Show(duplicates);
        }

        internal void CheckMissingTexts()
        {
            if (!TryReadFilesForCheck())
            {
                return;
            }

            RefreshAssetList();
            if (!string.IsNullOrEmpty(assetListError))
            {
                TextTableDialog.Tell("Check Not Possible", assetListError);
                return;
            }

            var references = ReadTextKeys(sceneEntries.Concat(prefabEntries).ToList(), out var unreadableAssets);
            var missing = MissingText.Find(session.Document, references);
            if (0 < missing.Count)
            {
                MissingKeysWindow.Show(missing);
            }

            if (0 < unreadableAssets.Count)
            {
                TextTableDialog.Tell(
                    "Check Not Complete",
                    $"These scenes and prefabs cannot be read, so their text keys are not checked:\n\n{TextTableDialog.ToList(unreadableAssets)}\n\nThe Console shows the reasons.");
            }
            else if (missing.Count == 0)
            {
                TextTableDialog.Tell("Check Missing", "Every text key has a text in every language.");
            }
        }

        internal List<MissingText.Reference> ReadTextKeys(IReadOnlyList<AssetEntry> entries, out List<string> unreadableAssets)
        {
            var references = new List<MissingText.Reference>();
            unreadableAssets = new List<string>();
            try
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    EditorUtility.DisplayProgressBar("Check Missing", entry.assetPath, i / (float)entries.Count);
                    try
                    {
                        var textKeys = entry == session.Entry && session.Rows != null ? session.ReadAllTextKeys() : TextKeyComponentFinder.ReadTextKeys(entry);
                        references.AddRange(textKeys.Select(k => new MissingText.Reference(entry, k.hierarchyPath, k.textKey)));
                    }
                    catch (Exception e)
                    {
                        unreadableAssets.Add(entry.assetPath);
                        Debug.LogException(e);
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            return references;
        }

        bool TryReadFilesForCheck()
        {
            LoadTable(() => session.Document.Load(TableFolder));
            if (!Directory.Exists(session.Document.Folder))
            {
                TextTableDialog.Tell("Folder Not Found", $"TSV folder not found:\n{session.Document.Folder}");
                return false;
            }

            if (string.IsNullOrEmpty(tableLoadError) && session.Document.ReadErrors.Count == 0)
            {
                return true;
            }

            TextTableDialog.Tell("Check Not Possible", tableLoadError ?? GetReadErrorMessage());
            return false;
        }

        // ─────────────────────────────────────────────────────────────────
        // Data management
        // ─────────────────────────────────────────────────────────────────

        internal bool TryChangeSettings(TextTableEditorSettings next)
        {
            if (!TryLeaveChanges())
            {
                return false;
            }

            settings = next;
            RefreshAssetList();
            LoadTable(() =>
            {
                session.Select(null);
                session.Document.Load(TableFolder);
            });
            return true;
        }

        internal bool TrySelectAsset(AssetEntry entry)
        {
            if (!TryLeaveChanges() || !TryOpenScene(entry))
            {
                return false;
            }

            LoadTable(() =>
            {
                session.Select(entry);
                session.Document.Load(TableFolder);
            });
            return true;
        }

        /// <summary>
        /// Opens a scene in the editor. An open scene stays as it is, and Unity asks before it closes a scene with unsaved changes.
        /// </summary>
        bool TryOpenScene(AssetEntry entry)
        {
            // Unity cannot open a scene in Play Mode. The table says that the scene is not open.
            if (TextKeyComponentFinder.IsOpen(entry) || EditorApplication.isPlaying)
            {
                return true;
            }

            if (!TextTableDialog.TrySaveOpenScenes())
            {
                return false;
            }

            LoadTable(() => EditorSceneManager.OpenScene(entry.assetPath, OpenSceneMode.Single));
            return string.IsNullOrEmpty(tableLoadError);
        }

        /// <summary>
        /// Asks what to do with unsaved changes. Returns false when the user wants to stay, or when the changes could not be saved.
        /// Changes that the user wants to discard are still there, because the next question may be cancelled.
        /// </summary>
        bool TryLeaveChanges()
        {
            if (!session.HasChanges)
            {
                return true;
            }

            var choice = TextTableDialog.Choose("Unsaved Changes", "There are unsaved changes.", "Save", "Discard");
            return choice == 0 ? Save() : choice == 2;
        }

        internal bool Save()
        {
            string error;
            while (!TrySave(out error) && 0 < session.Document.Conflicts.Count)
            {
                if (!TryResolveConflicts())
                {
                    return false;
                }
            }

            // The save also reads what others wrote. A text field that is being edited would write its old text back.
            resetTextFocus = true;
            AssetDatabase.Refresh();
            if (error != null)
            {
                TextTableDialog.Tell("Not Saved", $"{error}\n\nThe changes that are not saved are still in the window.");
            }

            return error == null;
        }

        bool TrySave(out string error)
        {
            try
            {
                FollowFolder();
                return session.TrySave(out error);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                error = e.Message;
                return false;
            }
        }

        /// <summary>
        /// Asks about the texts that somebody else has changed since the window read them. Returns false when the user cancels.
        /// </summary>
        bool TryResolveConflicts()
        {
            var conflicts = session.Document.Conflicts
                .Select(c =>
                {
                    var change = string.IsNullOrEmpty(c.text) ? "removed" : $"\"{TextTableDialog.Shorten(c.text)}\"";
                    return $"{c.FileName}, {c.target.key}: \"{TextTableDialog.Shorten(c.savedText)}\" → {change}";
                })
                .ToList();

            var choice = TextTableDialog.Choose(
                "Texts Changed in the Files",
                "Somebody else has changed these texts in the files, and there are unsaved changes for them here:\n\n" +
                $"{TextTableDialog.ToList(conflicts)}\n\nReplace them with your changes?",
                "Replace",
                "Keep Them");

            if (choice == 1)
            {
                return false;
            }

            session.Document.ResolveConflicts(choice == 0);
            return true;
        }

        void ReloadTableData()
        {
            if (session.HasChanges && !TextTableDialog.Confirm("Unsaved Changes", "There are unsaved changes. Discard and reload?", "Reload"))
            {
                return;
            }

            LoadTable(() =>
            {
                session.DiscardChanges();
                session.Document.Load(TableFolder);
            });
        }

        internal void AddLanguage(string langCode)
        {
            if (settings == null)
            {
                return;
            }

            LoadTable(FollowFolder);
            var error = tableLoadError;
            if (string.IsNullOrEmpty(error))
            {
                session.Document.TryAddLanguage(langCode, out error);
            }

            if (!string.IsNullOrEmpty(error))
            {
                TextTableDialog.Tell("Add Language", error);
            }

            AssetDatabase.Refresh();
        }

        /// <summary>
        /// The folder of the settings can be changed in the Inspector at any time. The unsaved texts go along.
        /// </summary>
        void FollowFolder()
        {
            if (settings != null && session.Document.Folder != TableFolder)
            {
                session.Document.Load(TableFolder);
                resetTextFocus = true;
            }
        }

        /// <summary>
        /// Runs something that replaces the table, and shows the error when it fails.
        /// </summary>
        void LoadTable(Action load)
        {
            tableLoadError = null;
            resetTextFocus = true;
            try
            {
                load();
            }
            catch (Exception e)
            {
                SetTableLoadError(e);
            }

            Repaint();
        }

        /// <summary>
        /// The scene may have been opened, closed or loaded again since the last event.
        /// </summary>
        void RefreshRows()
        {
            if (string.IsNullOrEmpty(tableLoadError))
            {
                try
                {
                    FollowFolder();
                    resetTextFocus |= session.RefreshRows();
                }
                catch (Exception e)
                {
                    SetTableLoadError(e);
                }
            }
        }

        void SetTableLoadError(Exception e)
        {
            tableLoadError = "Failed to load the TSV files or the components.\n" +
                             $"Fix: Check 'Text Table Folder Path' in Settings, and that the scene or prefab is not corrupted. Current folder: {session.Document.Folder}\n" +
                             $"Detail: {e.Message}";
            Debug.LogException(e);
        }

        string GetReadErrorMessage()
        {
            return "These TSV files cannot be read. The texts can be edited again when all files can be read, so that nothing gets lost.\n" +
                   "Fix: Close other applications that use the files, and make sure that the files are encoded as UTF-8.\n\n" +
                   string.Join("\n", session.Document.ReadErrors);
        }

        // ─────────────────────────────────────────────────────────────────
        // Settings
        // ─────────────────────────────────────────────────────────────────

        void LoadOrCreateSettings()
        {
            var guids = AssetDatabase.FindAssets($"t:{nameof(TextTableEditorSettings)}");
            if (0 < guids.Length)
            {
                if (1 < guids.Length)
                {
                    Debug.LogWarning("[TextTable] Multiple TextTableEditorSettings found. Using the first one.");
                }

                settings = AssetDatabase.LoadAssetAtPath<TextTableEditorSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
                return;
            }

            var assetPath = $"{SettingsDefaultDirectory}/{nameof(TextTableEditorSettings)}.asset";
            if (File.Exists(assetPath))
            {
                Debug.LogError(
                    $"[TextTable] Unity cannot read {assetPath}. Repair the file, for example after a merge conflict, " +
                    "or delete it to get the default settings.");
                return;
            }

            settings = CreateInstance<TextTableEditorSettings>();
            if (!Directory.Exists(SettingsDefaultDirectory))
            {
                Directory.CreateDirectory(SettingsDefaultDirectory);
            }

            AssetDatabase.CreateAsset(settings, assetPath);
            AssetDatabase.SaveAssets();
        }

        // ─────────────────────────────────────────────────────────────────
        // Asset discovery
        // ─────────────────────────────────────────────────────────────────

        internal void RefreshAssetList()
        {
            assetListError = null;
            try
            {
                sceneEntries = AssetDatabase.FindAssets("t:SceneAsset")
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.StartsWith("Assets/"))
                    .Select(p => new AssetEntry(p, Path.GetFileNameWithoutExtension(p), $"Scene{Path.GetFileNameWithoutExtension(p)}", true))
                    .ToList();

                var prefabPaths = AssetDatabase.FindAssets("t:Prefab")
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => p.StartsWith("Assets/"))
                    .ToList();

                var baseNames = ComputePrefabBaseNames(prefabPaths);
                prefabEntries = prefabPaths
                    .Select((p, i) => new AssetEntry(p, Path.GetFileNameWithoutExtension(p), baseNames[i], false))
                    .ToList();
            }
            catch (Exception e)
            {
                assetListError = "Failed to load Scene / Prefab list.\n" +
                                 "Fix: Verify the AssetDatabase is initialized. Try restarting Unity or running Assets > Reimport All.\n" +
                                 $"Detail: {e.Message}";
                sceneEntries = new List<AssetEntry>();
                prefabEntries = new List<AssetEntry>();
                Debug.LogException(e);
            }

            // The scene or prefab may have been renamed or moved.
            session.UpdateEntry(sceneEntries.Concat(prefabEntries));
            Repaint();
        }

        static List<string> ComputePrefabBaseNames(List<string> paths)
        {
            var depth = 1;
            var names = paths.Select(p => GetParentDirSuffix(p, depth)).ToList();

            for (var iter = 0; iter < 10 && HasDuplicates(names); iter++)
            {
                depth++;
                var duplicates = names.GroupBy(n => n)
                    .Where(g => 1 < g.Count())
                    .Select(g => g.Key)
                    .ToHashSet();

                for (var i = 0; i < names.Count; i++)
                {
                    if (duplicates.Contains(names[i]))
                    {
                        names[i] = GetParentDirSuffix(paths[i], depth);
                    }
                }
            }

            return names.Select(n => $"Prefab{n}").ToList();
        }

        static string GetParentDirSuffix(string assetPath, int depth)
        {
            var parts = assetPath.Replace('\\', '/').Split('/');
            var taken = new List<string>();
            for (var d = 1; d <= depth && d < parts.Length - 1; d++)
            {
                taken.Insert(0, parts[parts.Length - 1 - d]);
            }

            return string.Concat(taken);
        }

        static bool HasDuplicates(List<string> list)
        {
            return list.Count != list.Distinct().Count();
        }

        // ─────────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────────

        string GetTextKeyPreview(string key)
        {
            var userLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            foreach (var lang in new[] { userLang, "en" }.Where(Languages.Contains).Concat(Languages))
            {
                var text = session.GetText(lang, key);
                if (!string.IsNullOrEmpty(text))
                {
                    return $"({lang}: {text})";
                }
            }

            return null;
        }

        // ─────────────────────────────────────────────────────────────────
        // Types
        // ─────────────────────────────────────────────────────────────────

        enum TableViewTab
        {
            LHTextMeshPro,
            TextKey
        }

        struct BackgroundColorScope : IDisposable
        {
            readonly Color previous;

            public BackgroundColorScope(Color color)
            {
                previous = GUI.backgroundColor;
                GUI.backgroundColor = color;
            }

            public void Dispose()
            {
                GUI.backgroundColor = previous;
            }
        }
    }
}
