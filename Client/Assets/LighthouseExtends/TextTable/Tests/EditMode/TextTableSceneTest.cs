using System.Collections.Generic;
using System.IO;
using LighthouseExtends.TextTable.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LighthouseExtends.TextTable.Tests.EditMode
{
    /// <summary>
    /// Two scenes with text keys, and a folder with TSV files for them. The scene Home is open.
    /// </summary>
    public abstract class TextTableSceneTest
    {
        protected const string AssetFolder = "Assets/TextTableSceneTest";
        protected const string Header = "key\ttext\n";

        protected static readonly AssetEntry Home = new($"{AssetFolder}/Home.unity", "Home", "SceneHome", true);
        protected static readonly AssetEntry Shop = new($"{AssetFolder}/Shop.unity", "Shop", "SceneShop", true);

        IReadOnlyList<ITextKeyComponentProvider> providers;
        private protected TextTableTestFolder folder;

        [SetUp]
        public void CreateScenes()
        {
            providers = TextKeyComponentFinder.Providers;
            TextKeyComponentFinder.Providers = new[] { new TestTextKeyProvider("m_Text") };

            AssetDatabase.CreateFolder("Assets", Path.GetFileName(AssetFolder));
            CreateScene(Shop, "ShopTitle");
            CreateScene(Home, "HomeTitle", "Close");
            folder = new TextTableTestFolder(
                ("Global.en.tsv", Header + "Close\tClose\n"), ("Global.ja.tsv", Header + "Close\t閉じる\n"),
                ("SceneHome.en.tsv", Header + "HomeTitle\tHome\n"), ("SceneHome.ja.tsv", Header + "HomeTitle\tホーム\n"));
        }

        [TearDown]
        public void DeleteScenes()
        {
            TextKeyComponentFinder.Providers = providers;
            folder.Dispose();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(AssetFolder);
        }

        protected static GameObject AddUnsavedObject()
        {
            var unsaved = new GameObject("Unsaved");
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            return unsaved;
        }

        protected static GameObject CreateText(string name, string textKey)
        {
            var gameObject = new GameObject(name);
            gameObject.AddComponent<TextMesh>().text = textKey;
            return gameObject;
        }

        protected static void CreateScene(AssetEntry entry, params string[] textKeys)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            for (var i = 0; i < textKeys.Length; i++)
            {
                CreateText($"{entry.displayName}{i}", textKeys[i]);
            }

            EditorSceneManager.SaveScene(scene, entry.assetPath);
        }
    }
}
