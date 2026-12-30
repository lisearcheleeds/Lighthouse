using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// The window asks before it leaves unsaved work, and a cancel leaves everything as it is.
    /// </summary>
    public class TextTableEditorWindowTest : TextTableSceneTest
    {
        const int Ok = 0;
        const int Cancel = 1;
        const int Alternative = 2;

        readonly List<string> dialogs = new();
        int answer;
        TextTableEditorSettings settings;
        TextTableEditorWindow window;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<TextTableEditorSettings>();
            SetFolderInTheInspector(folder.path);
            AssetDatabase.CreateAsset(settings, $"{AssetFolder}/Settings.asset");

            dialogs.Clear();
            answer = Cancel;
            TextTableDialog.answer = title =>
            {
                dialogs.Add(title);
                return answer;
            };

            window = ScriptableObject.CreateInstance<TextTableEditorWindow>();
            Assert.IsTrue(window.TryChangeSettings(settings));
            Assert.IsTrue(window.TrySelectAsset(Home));
        }

        [TearDown]
        public void TearDown()
        {
            TextTableDialog.answer = null;
            if (window != null)
            {
                Object.DestroyImmediate(window);
            }
        }

        [TestCase(Ok, "Shop", "Close\tNew\n", false)]
        [TestCase(Cancel, "Home", "Close\tClose\n", true)]
        [TestCase(Alternative, "Shop", "Close\tClose\n", false)]
        public void SelectAsset_AsksBeforeItLeavesUnsavedTexts(int button, string selected, string content, bool hasChanges)
        {
            EditorSceneManager.OpenScene(Shop.assetPath, OpenSceneMode.Additive);
            window.Session.SetText("en", "Close", "New");
            answer = button;

            window.TrySelectAsset(Shop);

            CollectionAssert.AreEqual(new[] { "Unsaved Changes" }, dialogs);
            Assert.AreEqual(selected, window.Session.Entry.displayName);
            Assert.AreEqual(Header + content, folder.Read("Global.en.tsv"));
            Assert.AreEqual(hasChanges, window.Session.HasChanges);
        }

        [Test]
        public void SelectAsset_StaysAtTheAsset_WhenTheTextsCannotBeSaved()
        {
            EditorSceneManager.OpenScene(Shop.assetPath, OpenSceneMode.Additive);
            window.Session.SetText("en", "Close", "New");
            answer = Ok;

            using (folder.Lock("Global.ja.tsv"))
            {
                Assert.IsFalse(window.TrySelectAsset(Shop));
            }

            CollectionAssert.AreEqual(new[] { "Unsaved Changes", "Not Saved" }, dialogs);
            Assert.AreEqual(Home, window.Session.Entry);
            Assert.AreEqual("New", window.Session.GetText("en", "Close"));
        }

        [TestCase(Ok)]
        [TestCase(Cancel)]
        public void SelectAsset_AsksBeforeItClosesAnUnsavedScene(int button)
        {
            var unsaved = AddUnsavedObject();
            answer = button;

            Assert.AreEqual(button == Ok, window.TrySelectAsset(Shop));

            CollectionAssert.AreEqual(new[] { "Save Open Scenes" }, dialogs);
            Assert.AreEqual(button == Ok ? Shop : Home, window.Session.Entry);
            Assert.AreEqual(window.Session.Entry.assetPath, SceneManager.GetActiveScene().path);
            Assert.AreEqual(button == Cancel, unsaved != null);
        }

        [Test]
        public void SelectAsset_KeepsTheChanges_WhenItIsCancelledAfterDiscard()
        {
            AddUnsavedObject();
            window.Session.SetText("en", "Close", "New");
            TextTableDialog.answer = title => title == "Unsaved Changes" ? Alternative : Cancel;

            Assert.IsFalse(window.TrySelectAsset(Shop));

            Assert.IsTrue(window.Session.HasChanges);
            Assert.AreEqual("New", window.Session.GetText("en", "Close"));
        }

        [Test]
        public void SelectAsset_AnOpenScene_IsNotOpenedAgain()
        {
            var unsaved = AddUnsavedObject();

            Assert.IsTrue(window.TrySelectAsset(Home));

            Assert.IsEmpty(dialogs);
            Assert.IsTrue(unsaved != null);
        }

        [Test]
        public void ChangeSettings_AsksBeforeItLeavesUnsavedTexts()
        {
            window.Session.SetText("en", "Close", "New");

            Assert.IsFalse(window.TryChangeSettings(null));

            CollectionAssert.AreEqual(new[] { "Unsaved Changes" }, dialogs);
            Assert.AreEqual(folder.path.Replace('\\', '/'), window.Session.Document.Folder);
            Assert.IsTrue(window.Session.HasChanges);
        }

        [Test]
        public void AddLanguage_UsesTheFolder_ThatWasChangedInTheInspector()
        {
            using var other = new TextTableTestFolder(("Global.en.tsv", Header));
            SetFolderInTheInspector(other.path);

            window.AddLanguage("ko");

            Assert.IsEmpty(dialogs);
            CollectionAssert.AreEqual(new[] { "Global.en.tsv", "Global.ko.tsv" }, other.FileNames);
            CollectionAssert.DoesNotContain(folder.FileNames, "Global.ko.tsv");
        }

        [Test]
        public void Save_UsesTheFolder_ThatWasChangedInTheInspector()
        {
            using var other = new TextTableTestFolder(("Global.en.tsv", Header + "Close\tClose\n"));
            window.Session.SetText("en", "Close", "New");
            SetFolderInTheInspector(other.path);

            Assert.IsTrue(window.Save());

            Assert.IsEmpty(dialogs);
            Assert.AreEqual(Header + "Close\tNew\n", other.Read("Global.en.tsv"));
            Assert.AreEqual(Header + "Close\tClose\n", folder.Read("Global.en.tsv"));
        }

        [TestCase(Ok, "New", "New", false)]
        [TestCase(Cancel, "Theirs", "New", true)]
        [TestCase(Alternative, "Theirs", "Theirs", false)]
        public void Save_AsksBeforeItReplacesATextOfSomebodyElse(int button, string fileText, string windowText, bool hasChanges)
        {
            window.Session.SetText("en", "Close", "New");
            folder.Write("Global.en.tsv", Header + "Close\tTheirs\n");
            answer = button;

            Assert.AreEqual(!hasChanges, window.Save());

            CollectionAssert.AreEqual(new[] { "Texts Changed in the Files" }, dialogs);
            Assert.AreEqual(Header + $"Close\t{fileText}\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(windowText, window.Session.GetText("en", "Close"));
            Assert.AreEqual(hasChanges, window.Session.HasChanges);
        }

        [Test]
        public void Save_WritesTheTextKeys_AfterTheSceneWasRenamed()
        {
            window.Session.ChangeTextKey(window.Session.Rows[0], "NewTitle");
            Assert.IsEmpty(AssetDatabase.RenameAsset(Home.assetPath, "Title"));

            window.RefreshAssetList();

            Assert.AreEqual("Title", window.Session.Entry.displayName);
            Assert.IsTrue(window.Save());
            StringAssert.Contains("NewTitle", File.ReadAllText($"{AssetFolder}/Title.unity"));
        }

        [Test]
        public void SaveChanges_WritesTheTexts_BeforeTheWindowCloses()
        {
            window.Session.SetText("en", "Close", "New");

            using (folder.Lock("Global.ja.tsv"))
            {
                window.SaveChanges();
            }

            // Unity leaves the window open now.
            CollectionAssert.AreEqual(new[] { "Not Saved" }, dialogs);
            Assert.IsTrue(window.hasUnsavedChanges);

            window.SaveChanges();

            Assert.IsFalse(window.hasUnsavedChanges);
            Assert.AreEqual(Header + "Close\tNew\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void DiscardChanges_LeavesTheFiles()
        {
            window.Session.SetText("en", "Close", "New");

            window.DiscardChanges();

            Assert.IsFalse(window.hasUnsavedChanges);
            Assert.IsFalse(window.Session.HasChanges);
            Assert.AreEqual(Header + "Close\tClose\n", folder.Read("Global.en.tsv"));
        }

        [Test]
        public void SelectAsset_WhileATextFieldHasTheFocus_LeavesTheNewTableAlone()
        {
            EditorSceneManager.OpenScene(Shop.assetPath, OpenSceneMode.Additive);
            answer = Alternative;
            Show();

            try
            {
                window.Focus();
                window.SwitchToLHTextMeshProViewAndFocus(window.Session.Rows[0]);
                Draw();
                Type('a');
                Assert.AreEqual("a", window.Session.Rows[0].textKey);

                window.TrySelectAsset(Shop);
                Type('b');

                Assert.AreEqual("ShopTitle", window.Session.Rows[0].textKey);
                Assert.IsFalse(window.Session.HasChanges);
            }
            finally
            {
                window.Close();
            }
        }

        [Test]
        public void TextKeyField_LeavesOutASpaceAtTheEnd()
        {
            Show();

            try
            {
                window.Focus();
                window.SwitchToLHTextMeshProViewAndFocus(window.Session.Rows[0]);
                Draw();
                Type('a');
                Type(' ');
                Assert.AreEqual("a", window.Session.Rows[0].textKey);

                Type('b');
                Assert.AreEqual("a b", window.Session.Rows[0].textKey);
            }
            finally
            {
                window.Close();
            }
        }

        [Test]
        public void Changes_SurviveAReloadOfTheScripts()
        {
            window.Session.ChangeTextKey(window.Session.Rows[0], "NewTitle");
            window.Session.SetText("en", "NewTitle", "New");

            // Unity calls these two when it reloads the scripts.
            window.OnDisable();
            window.Session.Select(null);
            window.OnEnable();
            window.Session.RefreshRows();

            Assert.AreEqual("Home", window.Session.Entry.displayName);
            Assert.AreEqual("NewTitle", window.Session.Rows[0].textKey);
            Assert.AreEqual("New", window.Session.GetText("en", "NewTitle"));
        }

        [Test]
        public void Changes_DoNotBecomeAPartOfAWindowLayout()
        {
            window.Session.SetText("en", "Close", "New");

            // Unity saves the serialized fields of a window in a layout. Instantiate copies the same fields.
            var loaded = Object.Instantiate(window);
            try
            {
                Assert.IsFalse(loaded.Session.HasChanges);
            }
            finally
            {
                Object.DestroyImmediate(loaded);
            }
        }

        [Test]
        public void OnGUI_FollowsTheFolder_WithoutInterruptingTheInspector()
        {
            using var other = new TextTableTestFolder(("Global.ko.tsv", Header));
            Show();

            try
            {
                Draw();
                EditorGUIUtility.editingTextField = true;
                SetFolderInTheInspector(other.path);
                Draw();

                CollectionAssert.AreEqual(new[] { "ko" }, window.Session.Document.Languages);
                Assert.IsTrue(EditorGUIUtility.editingTextField);
            }
            finally
            {
                EditorGUIUtility.editingTextField = false;
                window.Close();
            }
        }

        [Test]
        public void CheckMissing_ReadsWhatIsNewerThanTheWindow()
        {
            AssumeGraphicsDevice();
            CreateScene(new AssetEntry($"{AssetFolder}/New.unity", "New", "SceneNew", true), "NewTitle");
            EditorSceneManager.OpenScene(Home.assetPath, OpenSceneMode.Single);
            Assert.IsTrue(window.TrySelectAsset(window.Session.Entry));
            CreateText("New", "NewButton");

            window.CheckMissingTexts();

            var result = Resources.FindObjectsOfTypeAll<MissingKeysWindow>().Single();
            StringAssert.Contains("NewTitle", EditorJsonUtility.ToJson(result));
            StringAssert.Contains("NewButton", EditorJsonUtility.ToJson(result));
            result.Close();
        }

        [Test]
        public void GlobalizeKey_DoesNotAskAboutTheTableOfTheScene_WhenItsFilesHaveNamesInAnotherCase()
        {
            folder.Rename("SceneHome.en.tsv", "Scenehome.en.tsv");
            folder.Rename("SceneHome.ja.tsv", "Scenehome.ja.tsv");
            Assert.IsTrue(window.TrySelectAsset(Home));

            window.GlobalizeKey("HomeTitle");
            Assert.IsTrue(window.Save());

            CollectionAssert.IsEmpty(dialogs);
            Assert.AreEqual(Header + "Close\tClose\nHomeTitle\tHome\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(Header, folder.Read("Scenehome.en.tsv"));
        }

        [Test]
        public void ReadTextKeys_NamesTheAssetsThatCannotBeRead()
        {
            var gone = new[] { true, false }.Select(isScene => new AssetEntry($"{AssetFolder}/Gone", "Gone", "Gone", isScene)).ToList();
            LogAssert.Expect(LogType.Exception, new Regex(string.Empty));
            LogAssert.Expect(LogType.Exception, new Regex(string.Empty));

            var references = window.ReadTextKeys(gone.Append(Shop).ToList(), out var unreadableAssets);

            CollectionAssert.AreEqual(gone.Select(e => e.assetPath), unreadableAssets);
            CollectionAssert.AreEqual(new[] { "ShopTitle" }, references.Select(r => r.textKey));
        }

        [Test]
        public void OnGUI_ShowsEveryState([Values] bool isTextKeyView)
        {
            var serializedWindow = new SerializedObject(window);
            serializedWindow.FindProperty("activeTab").enumValueIndex = isTextKeyView ? 1 : 0;
            serializedWindow.ApplyModifiedProperties();
            Show();

            try
            {
                Draw();
                Assert.IsFalse(window.hasUnsavedChanges);

                window.Session.SetText("ja", "Close", "新しい\n閉じる");
                window.Session.ChangeTextKey(window.Session.Rows[0], "Unknown");
                Draw();
                Assert.IsTrue(window.hasUnsavedChanges);

                using (folder.Lock("Global.ja.tsv"))
                {
                    window.Session.Document.Load(settings.AbsoluteTextTableFolderPath);
                    Draw();
                }

                window.Session.Document.Load(settings.AbsoluteTextTableFolderPath);
                EditorSceneManager.OpenScene(Shop.assetPath, OpenSceneMode.Single);
                Draw();
                Assert.IsNull(window.Session.Rows);

                window.Session.DiscardChanges();
                window.TrySelectAsset(Shop);
                SetFolderInTheInspector(folder.GetPath("Empty"));
                Draw();
                Assert.IsNotNull(window.Session.Rows);
                Assert.IsEmpty(window.Session.Document.Languages);
            }
            finally
            {
                window.Close();
            }
        }

        void SetFolderInTheInspector(string path)
        {
            var serializedSettings = new SerializedObject(settings);
            serializedSettings.FindProperty("textTableFolderPath").stringValue = path;
            serializedSettings.ApplyModifiedProperties();
        }

        static void AssumeGraphicsDevice()
        {
            Assume.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null), "A window needs a graphics device.");
        }

        void Show()
        {
            AssumeGraphicsDevice();
            window.Show();
        }

        // Errors while drawing are logged, and a logged error fails the test.
        void Draw()
        {
            window.SendEvent(new Event { type = EventType.Repaint });
            window.SendEvent(EditorGUIUtility.CommandEvent("TextTableEditorWindowTest"));
        }

        void Type(char character)
        {
            window.SendEvent(new Event { type = EventType.KeyDown, character = character });
        }
    }
}
