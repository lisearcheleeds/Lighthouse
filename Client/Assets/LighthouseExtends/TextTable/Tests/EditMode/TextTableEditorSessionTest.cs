using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// The changes of the window: which scene and which file they go to, and that none of them gets lost.
    /// </summary>
    public class TextTableEditorSessionTest : TextTableSceneTest
    {
        const string Global = TextTableDocument.GlobalScope;

        static readonly AssetEntry Prefab = new($"{AssetFolder}/Dialog.prefab", "Dialog", "PrefabDialog", false);

        TextTableEditorSession session;

        [SetUp]
        public void SetUp()
        {
            session = new TextTableEditorSession();
            session.Select(Home);
            session.Document.Load(folder.path);
        }

        [Test]
        public void Select_LeavesAnOpenSceneAsItIs()
        {
            var unsaved = AddUnsavedObject();

            session.Select(Home);

            CollectionAssert.AreEqual(new[] { "HomeTitle", "Close" }, session.Rows.Select(r => r.textKey));
            Assert.IsTrue(unsaved != null);
            Assert.IsTrue(SceneManager.GetActiveScene().isDirty);
        }

        [Test]
        public void Select_DoesNotOpenAScene()
        {
            session.Select(Shop);

            Assert.IsNull(session.Rows);
            Assert.AreEqual(Home.assetPath, SceneManager.GetActiveScene().path);
        }

        [Test]
        public void ReadTextKeys_LeavesTheOpenScenesAsTheyAre()
        {
            var unsaved = AddUnsavedObject();

            CollectionAssert.AreEqual(new[] { ("Shop0", "ShopTitle") }, TextKeyComponentFinder.ReadTextKeys(Shop));

            Assert.IsTrue(unsaved != null);
            Assert.AreEqual(1, SceneManager.sceneCount);
            Assert.AreEqual(Home.assetPath, SceneManager.GetActiveScene().path);
            Assert.IsTrue(SceneManager.GetActiveScene().isDirty);
        }

        [Test]
        public void TrySave_WritesTheTextKeyToItsScene_AlsoWhenAnotherSceneIsActive()
        {
            var shop = EditorSceneManager.OpenScene(Shop.assetPath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(shop);
            EditorSceneManager.MarkSceneDirty(shop);

            session.ChangeTextKey(session.Rows[0], "NewTitle");
            session.SetText("en", "NewTitle", "New");
            Assert.IsTrue(session.TrySave(out _));

            Assert.IsFalse(session.HasChanges);
            StringAssert.Contains("NewTitle", File.ReadAllText(Home.assetPath));
            StringAssert.DoesNotContain("NewTitle", File.ReadAllText(Shop.assetPath));
            Assert.IsTrue(shop.isDirty);
            Assert.AreEqual(Header + "HomeTitle\tHome\nNewTitle\tNew\n", folder.Read("SceneHome.en.tsv"));
        }

        [Test]
        public void TrySave_WritesTheTextKeyToThePrefab()
        {
            CreatePrefab();
            session.Select(Prefab);

            session.ChangeTextKey(session.Rows[0], "DialogClose");
            Assert.IsTrue(session.TrySave(out _));

            StringAssert.Contains("DialogClose", File.ReadAllText(Prefab.assetPath));
        }

        [Test]
        public void TrySave_WritesNoTextKey_WhenTheTextsCannotBeSaved()
        {
            session.ChangeTextKey(session.Rows[0], "NewTitle");
            session.SetText("en", "NewTitle", "New");

            using (folder.Lock("Global.en.tsv"))
            {
                Assert.IsFalse(session.TrySave(out _));
            }

            Assert.IsTrue(session.HasChanges);
            StringAssert.DoesNotContain("NewTitle", File.ReadAllText(Home.assetPath));
            Assert.AreEqual("New", session.GetText("en", "NewTitle"));
            Assert.IsTrue(session.TrySave(out _));
            StringAssert.Contains("NewTitle", File.ReadAllText(Home.assetPath));
        }

        [Test]
        public void TextKeys_AreKept_WhileTheirSceneIsNotOpen()
        {
            session.ChangeTextKey(session.Rows[0], "NewTitle");
            EditorSceneManager.OpenScene(Shop.assetPath, OpenSceneMode.Single);

            Assert.IsTrue(session.RefreshRows());
            Assert.IsNull(session.Rows);
            Assert.IsFalse(session.TrySave(out var error));
            StringAssert.Contains("Home", error);
            Assert.IsTrue(session.HasChanges);

            EditorSceneManager.OpenScene(Home.assetPath, OpenSceneMode.Single);
            session.RefreshRows();

            CollectionAssert.AreEqual(new[] { "NewTitle", "Close" }, session.Rows.Select(r => r.textKey));
            Assert.IsTrue(session.TrySave(out _));
            StringAssert.Contains("NewTitle", File.ReadAllText(Home.assetPath));
        }

        [Test]
        public void Changes_SurviveAReloadOfTheScripts([Values] bool isPrefab, [Values] bool hasComponentIds)
        {
            CreatePrefab();
            session.Select(isPrefab ? Prefab : Home);
            session.ChangeTextKey(session.Rows[1], "NewClose");
            session.SetText("en", "NewClose", "New");

            // Unity serializes the session in the same way when it reloads the scripts.
            // Some versions of Unity do not find the contents of a prefab by their id. The session has no id then.
            var json = JsonUtility.ToJson(session);
            json = hasComponentIds ? json : Regex.Replace(json, "\"componentId\":\"[^\"]+\"", "\"componentId\":\"\"");
            var restored = JsonUtility.FromJson<TextTableEditorSession>(json);
            restored.UpdateEntry(new[] { Shop, Home, Prefab });
            restored.Document.Load(folder.path);
            restored.RefreshRows();

            Assert.AreEqual(session.Entry, restored.Entry);
            CollectionAssert.AreEqual(session.Rows.Select(r => r.textKey), restored.Rows.Select(r => r.textKey));
            Assert.AreEqual("NewClose", restored.Rows[1].textKey);
            Assert.AreEqual("New", restored.GetText("en", "NewClose"));
            Assert.IsTrue(restored.TrySave(out _));
            StringAssert.Contains("NewClose", File.ReadAllText(restored.Entry.assetPath));
        }

        [Test]
        public void TextKeys_AreKept_WhileThePrefabIsNotThere()
        {
            CreatePrefab();
            session.Select(Prefab);
            session.ChangeTextKey(session.Rows[0], "NewTitle");

            // Another branch in version control may not have the prefab.
            var paths = new[] { Prefab.assetPath, $"{Prefab.assetPath}.meta" };
            foreach (var path in paths)
            {
                File.Move(path, folder.GetPath(Path.GetFileName(path)));
            }

            AssetDatabase.Refresh();
            Assert.Throws<FileNotFoundException>(() => session.RefreshRows());
            Assert.IsTrue(session.HasChanges);

            foreach (var path in paths)
            {
                File.Move(folder.GetPath(Path.GetFileName(path)), path);
            }

            AssetDatabase.Refresh();
            session.RefreshRows();
            Assert.IsTrue(session.TrySave(out _));
            StringAssert.Contains("NewTitle", File.ReadAllText(Prefab.assetPath));
        }

        [Test]
        public void RefreshRows_ReadsAKeyThatWasChangedInTheInspector()
        {
            SetTextKeyOfComponent(session.Rows[0], "HomeHeader");

            Assert.IsTrue(session.RefreshRows());
            Assert.IsFalse(session.RefreshRows());

            Assert.AreEqual("HomeHeader", session.Rows[0].textKey);
            Assert.IsFalse(session.HasChanges);
        }

        [Test]
        public void RefreshRows_KeepsAnUnsavedKey_WhenTheKeyWasChangedInTheInspector()
        {
            session.ChangeTextKey(session.Rows[0], "NewTitle");
            SetTextKeyOfComponent(session.Rows[0], "HomeHeader");

            session.RefreshRows();
            Assert.AreEqual("NewTitle", session.Rows[0].textKey);
            Assert.IsTrue(session.HasChanges);

            SetTextKeyOfComponent(session.Rows[0], "NewTitle");
            session.RefreshRows();
            Assert.IsFalse(session.HasChanges);
        }

        [Test]
        public void ChangeTextKey_ShowsTheTextsOfTheOtherKey()
        {
            var row = session.Rows[0];

            session.ChangeTextKey(row, "Close");

            Assert.AreEqual("閉じる", session.GetText("ja", row.textKey));
            Assert.AreEqual("ホーム", session.GetText("ja", "HomeTitle"));
        }

        [Test]
        public void ChangeTextKey_TakesTheTextsOfANewKeyAlong()
        {
            var row = session.Rows[0];
            Type(row, "Titel");
            session.SetText("en", "Titel", "New");

            // While the user types the correct key, it is the existing key Close for a moment.
            foreach (var typed in new[] { "Tite", string.Empty, "Close", "CloseTitle" })
            {
                session.ChangeTextKey(row, typed);
            }

            Assert.AreEqual("New", session.GetText("en", "CloseTitle"));
            Assert.AreEqual("Close", session.GetText("en", "Close"));
            CollectionAssert.IsEmpty(session.Document.GetScopes("Titel"));
            CollectionAssert.IsEmpty(session.Document.GetScopes("Tite"));
        }

        [Test]
        public void ChangeTextKey_LetterByLetter_GivesTheSameTextsAsAtOnce()
        {
            folder.Write("SceneHome.en.tsv", Header + "HomeTitle\tHome\nDeleted\tOld\n");
            session.Document.Load(folder.path);

            var textKeys = new[] { "Close", "Deleted", "Shared", "Unused", "Titel", "Title", string.Empty };
            foreach (var last in textKeys)
            {
                var expected = CorrectTextKey(last);
                foreach (var typed in textKeys)
                {
                    Assert.AreEqual(expected, CorrectTextKey(typed, last), $"'Titel', '{typed}', '{last}'");
                }
            }
        }

        [Test]
        public void ChangeTextKey_ToNoKey_KeepsTheTextsAsUnsavedChanges([Values] bool isSaved)
        {
            SetTextKeyOfComponent(session.Rows[0], string.Empty);
            session.RefreshRows();
            var row = session.Rows[0];
            Type(row, "Titel");
            session.SetText("en", "Titel", "New");

            Erase(row);

            Assert.IsTrue(session.HasChanges);
            Assert.AreEqual("New", session.GetText("en", "Titel"));
            if (isSaved)
            {
                Assert.IsTrue(session.TrySave(out _));
                Assert.AreEqual(Header + "HomeTitle\tHome\nTitel\tNew\n", folder.Read("SceneHome.en.tsv"));
            }

            Type(row, "Title");
            Assert.AreEqual(isSaved ? string.Empty : "New", session.GetText("en", "Title"));
            Assert.AreEqual(isSaved ? "New" : string.Empty, session.GetText("en", "Titel"));
        }

        [Test]
        public void RemoveTextKey_LeavesTheTextsAtTheCorrectedKey()
        {
            var row = session.Rows[0];
            Type(row, "Titel");
            session.SetText("en", "Titel", "New");
            session.ChangeTextKey(row, "Title");

            session.RemoveTextKey(row);

            Assert.AreEqual(string.Empty, row.textKey);
            Assert.AreEqual("New", session.GetText("en", "Title"));
            Assert.AreEqual(string.Empty, session.GetText("en", "Titel"));
        }

        [TestCase("Close", "Close")]
        [TestCase("Other", "")]
        public void RemoveTextKey_LeavesTheTexts_WhenTheComponentGetsAnotherKey(string textKey, string text)
        {
            var row = session.Rows[0];
            Type(row, "NewTitle");
            session.SetText("en", "NewTitle", "New");

            session.RemoveTextKey(row);
            Type(row, textKey);

            Assert.AreEqual(text, session.GetText("en", textKey));
            Assert.AreEqual("New", session.GetText("en", "NewTitle"));
            Assert.IsTrue(session.TrySave(out _));
            Assert.AreEqual(Header + "HomeTitle\tHome\nNewTitle\tNew\n", folder.Read("SceneHome.en.tsv"));
        }

        [Test]
        public void ChangeTextKey_AfterASave_DoesNotBringBackTheTextsOfAKeyThatWasGivenUp()
        {
            var row = session.Rows[0];
            Type(row, "Titel");
            session.SetText("en", "Titel", "New");
            session.ChangeTextKey(row, "Close");
            Assert.IsTrue(session.TrySave(out _));

            session.ChangeTextKey(row, "CloseTitle");

            Assert.AreEqual(string.Empty, session.GetText("en", "CloseTitle"));
        }

        [Test]
        public void ChangeTextKey_LeavesTheTextsOfANewKey_ThatAnotherComponentUses()
        {
            session.ChangeTextKey(session.Rows[0], "Shared");
            session.ChangeTextKey(session.Rows[1], "Shared");
            session.SetText("en", "Shared", "New");

            session.ChangeTextKey(session.Rows[1], "Other");

            Assert.AreEqual("New", session.GetText("en", "Shared"));
            Assert.AreEqual(string.Empty, session.GetText("en", "Other"));
        }

        [Test]
        public void GlobalizeKey_MovesTheTexts()
        {
            session.GlobalizeKey("HomeTitle", Array.Empty<string>());

            Assert.AreEqual(Global, session.GetScope("HomeTitle"));
            Assert.IsTrue(session.TrySave(out _));
            Assert.AreEqual(Header + "Close\tClose\nHomeTitle\tHome\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(Header, folder.Read("SceneHome.en.tsv"));
            Assert.AreEqual(Header, folder.Read("SceneHome.ja.tsv"));
        }

        [Test]
        public void GlobalizeKey_AKeyWithoutATextYet_TakesTheNextTextToGlobal()
        {
            session.ChangeTextKey(session.Rows[0], "NewTitle");
            session.GlobalizeKey("NewTitle", Array.Empty<string>());

            session.SetText("en", "NewTitle", "New");

            Assert.AreEqual("New", session.Document.GetText(Global, "en", "NewTitle"));
        }

        [Test]
        public void GlobalizeKey_RemovesTheKeyFromOtherScopes_WhenAsked()
        {
            folder.Write("SceneShop.en.tsv", Header + "ShopTitle\tShop\n");
            session.Document.Load(folder.path);

            session.GlobalizeKey("ShopTitle", new[] { "SceneShop" });
            Assert.IsTrue(session.TrySave(out _));

            Assert.AreEqual(Header + "Close\tClose\nShopTitle\tShop\n", folder.Read("Global.en.tsv"));
            Assert.AreEqual(Header, folder.Read("SceneShop.en.tsv"));
        }

        [Test]
        public void LocalizeKey_MovesTheTexts_AlsoOfAKeyThatNoComponentUses()
        {
            session.ChangeTextKey(session.Rows[1], string.Empty);

            session.LocalizeKey("Close");
            Assert.IsTrue(session.TrySave(out _));

            Assert.AreEqual(Header, folder.Read("Global.ja.tsv"));
            Assert.AreEqual(Header + "HomeTitle\tホーム\nClose\t閉じる\n", folder.Read("SceneHome.ja.tsv"));
        }

        [Test]
        public void LocalizeKey_AndBack_ChangesNothing()
        {
            session.LocalizeKey("Close");
            session.GlobalizeKey("Close", Array.Empty<string>());

            Assert.IsFalse(session.HasChanges);
            Assert.AreEqual("閉じる", session.Document.GetText(Global, "ja", "Close"));
        }

        [Test]
        public void LocalizeKey_AfterGlobalizeKey_KeepsTheTexts_WhenTheFilesHaveNamesInAnotherCase()
        {
            // The scene home was renamed to Home.
            folder.Rename("SceneHome.en.tsv", "Scenehome.en.tsv");
            folder.Rename("SceneHome.ja.tsv", "Scenehome.ja.tsv");
            session.Document.Load(folder.path);
            Assert.AreEqual("SceneHome", session.GetScope("HomeTitle"));

            session.GlobalizeKey("HomeTitle", session.Document.GetScopes("HomeTitle").ToList());
            session.LocalizeKey("HomeTitle");
            session.SetText("en", "HomeTitle", "New");
            Assert.IsTrue(session.TrySave(out _));

            Assert.AreEqual(Header + "HomeTitle\tNew\n", folder.Read("Scenehome.en.tsv"));
            Assert.AreEqual(Header + "HomeTitle\tホーム\n", folder.Read("Scenehome.ja.tsv"));
        }

        [Test]
        public void ReadAllTextKeys_HasNewComponents_AndUnsavedKeys([Values] bool isPrefab)
        {
            CreatePrefab();
            session.Select(isPrefab ? Prefab : Home);
            session.ChangeTextKey(session.Rows[1], "Unsaved");
            if (isPrefab)
            {
                var root = PrefabUtility.LoadPrefabContents(Prefab.assetPath);
                CreateText("New", "NewButton").transform.SetParent(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab.assetPath);
                PrefabUtility.UnloadPrefabContents(root);
            }
            else
            {
                CreateText("New", "NewButton");
            }

            var textKeys = session.ReadAllTextKeys().Select(k => k.textKey);

            CollectionAssert.AreEquivalent(new[] { isPrefab ? "DialogTitle" : "HomeTitle", "Unsaved", "NewButton" }, textKeys);
        }

        [Test]
        public void DeleteKey_ClearsTheComponents_WhenNoTextIsLeft()
        {
            session.Document.SetText("SceneHome", "en", "Close", "Close here");

            session.DeleteKey("SceneHome", "Close");
            Assert.AreEqual("Close", session.Rows[1].textKey);

            session.DeleteKey(Global, "Close");
            Assert.AreEqual(string.Empty, session.Rows[1].textKey);
        }

        [Test]
        public void SetText_ATextForANewLanguage_GoesToTheScopeOfTheKey()
        {
            Assert.IsTrue(session.Document.TryAddLanguage("ko", out _));

            session.SetText("ko", "Close", "닫기");
            session.SetText("ko", "HomeTitle", "홈");
            Assert.IsTrue(session.TrySave(out _));

            Assert.AreEqual(Header + "Close\t닫기\n", folder.Read("Global.ko.tsv"));
            Assert.AreEqual(Header + "HomeTitle\t홈\n", folder.Read("SceneHome.ko.tsv"));
        }

        static void CreatePrefab()
        {
            var root = CreateText("Dialog", "DialogTitle");
            CreateText("Close", "Close").transform.SetParent(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab.assetPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        static void SetTextKeyOfComponent(TextKeyRow row, string textKey)
        {
            row.provider.SetTextKey(row.component, textKey);
        }

        void Type(TextKeyRow row, string textKey)
        {
            for (var length = 1; length <= textKey.Length; length++)
            {
                session.ChangeTextKey(row, textKey.Substring(0, length));
            }
        }

        void Erase(TextKeyRow row)
        {
            for (var length = row.textKey.Length - 1; 0 <= length; length--)
            {
                session.ChangeTextKey(row, row.textKey.Substring(0, length));
            }
        }

        /// <summary>
        /// Types a text for the new key Titel, and then other keys for the same component. Returns the texts of all keys.
        /// </summary>
        string CorrectTextKey(params string[] textKeys)
        {
            session.Select(Home);
            session.Document.RemoveKey("SceneHome", "Deleted");
            session.Document.SetText("SceneHome", "en", "Unused", "Unused");
            session.ChangeTextKey(session.Rows[1], "Shared");
            session.ChangeTextKey(session.Rows[0], "Titel");
            session.SetText("en", "Titel", "New");

            foreach (var textKey in textKeys)
            {
                session.ChangeTextKey(session.Rows[0], textKey);
            }

            var texts = new[] { "HomeTitle", "Close", "Deleted", "Shared", "Unused", "Titel", "Title" }
                .SelectMany(key => session.Document.GetScopes(key).Select(scope => $"{key}: {session.Document.GetText(scope, "en", key)} in {scope}"));
            return string.Join("\n", texts);
        }
    }
}
