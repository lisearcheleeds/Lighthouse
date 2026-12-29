using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Lighthouse.Editor.PostProcess.SceneEditor;
using Lighthouse.Editor.ScriptableObject;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace InstallCheck
{
    /// <summary>
    /// What the reader of the guide does with the mouse.
    /// </summary>
    static class GuideEditor
    {
        // Lighthouse does this whenever the editor loads the scripts, but not in batch mode.
        public static void EnableSceneEditProcessor()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SceneEditSettings>("Assets/Settings/Lighthouse/SceneEditSettings.asset");
            if (settings != null)
            {
                var setup = typeof(SceneEditProcessor).GetMethod("Setup", BindingFlags.NonPublic | BindingFlags.Static);
                setup.Invoke(null, new object[] { settings });
            }
        }

        // "Lighthouse > Settings > GenerateSettings"
        public static void ExecuteMenu(string menu)
        {
            CoreCheck.Check(EditorApplication.ExecuteMenuItem(ToMenuPath(menu)), $"There is no menu '{menu}'.");
        }

        // The menus that open a window or a dialog cannot be used in batch mode. The check calls the code behind them.
        public static void CheckMenu(string menu)
        {
            var path = ToMenuPath(menu);
            var exists = TypeCache.GetMethodsWithAttribute<MenuItem>()
                .SelectMany(method => method.GetCustomAttributes(typeof(MenuItem), false).Cast<MenuItem>())
                .Any(item => item.menuItem == path || item.menuItem.StartsWith(path + " "));
            CoreCheck.Check(exists, $"There is no menu '{menu}'.");
        }

        // A menu below Assets > Create that belongs to a ScriptableObject.
        public static T CreateAsset<T>(string menu, string path) where T : ScriptableObject
        {
            return (T)CreateAsset(menu, path);
        }

        public static ScriptableObject CreateAsset(string menu, string path)
        {
            const string createMenu = "Assets/Create/";
            var menuPath = ToMenuPath(menu);
            CoreCheck.Check(menuPath.StartsWith(createMenu), $"'{menu}' does not create an asset.");

            var type = TypeCache.GetTypesWithAttribute<CreateAssetMenuAttribute>().SingleOrDefault(x =>
                ((CreateAssetMenuAttribute)Attribute.GetCustomAttribute(x, typeof(CreateAssetMenuAttribute))).menuName == menuPath.Substring(createMenu.Length));
            CoreCheck.Check(type != null, $"There is no menu '{menu}'.");

            var asset = ScriptableObject.CreateInstance(type);
            CreateParentFolder(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static void WriteFile(string path, string content)
        {
            CreateParentFolder(path);
            File.WriteAllText(path, content);
            AssetDatabase.Refresh();

            // VContainer writes an empty class into a new *LifetimeScope.cs. The guide says to check these files.
            if (File.ReadAllText(path) != content)
            {
                CoreCheck.Check(path.EndsWith("LifetimeScope.cs"), $"{path} was changed when Unity imported it.");
                File.WriteAllText(path, content);
                AssetDatabase.Refresh();
            }
        }

        public static void ReplaceInFile(string path, string oldText, string newText)
        {
            var content = File.ReadAllText(path);
            CoreCheck.Check(content.Contains(oldText), $"{path} does not contain '{oldText}'.");
            WriteFile(path, content.Replace(oldText, newText));
        }

        public static GameObject AddChild(GameObject parent, string name, params Type[] components)
        {
            var child = new GameObject(name, components) { layer = parent.layer };
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        // GameObject > UI (Canvas) > Canvas. It also adds an EventSystem, which the guide says to delete.
        public static GameObject AddCanvas(GameObject parent, string name, int sortingOrder)
        {
            CoreCheck.Check(EditorApplication.ExecuteMenuItem("GameObject/UI (Canvas)/Canvas"), "The Canvas could not be created.");
            var canvas = Selection.activeGameObject.GetComponent<Canvas>();
            canvas.transform.SetParent(parent.transform, false);
            canvas.name = name;
            canvas.sortingOrder = sortingOrder;

            foreach (var eventSystem in Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(eventSystem.gameObject);
            }

            return canvas.gameObject;
        }

        // The components of the product are not known when this file is compiled.
        public static Component AddComponent(GameObject gameObject, string typeName)
        {
            var types = TypeCache.GetTypesDerivedFrom<MonoBehaviour>().Where(type => type.Name == typeName).ToArray();
            CoreCheck.Check(types.Length == 1, $"There are {types.Length} components with the name '{typeName}'.");
            return gameObject.AddComponent(types[0]);
        }

        // For a component that Unity adds by itself.
        public static Component GetComponent(GameObject gameObject, string typeName)
        {
            var components = gameObject.GetComponents<Component>().Where(component => component.GetType().Name == typeName).ToArray();
            CoreCheck.Check(components.Length == 1, $"'{gameObject.name}' has {components.Length} components with the name '{typeName}'.");
            return components[0];
        }

        // Sets a field by the label that the Inspector shows.
        public static void Set(Object target, string label, object value)
        {
            var serializedObject = new SerializedObject(target);
            var property = serializedObject.GetIterator();
            for (var enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
            {
                if (property.displayName == label)
                {
                    SetValue(property, value);
                    serializedObject.ApplyModifiedPropertiesWithoutUndo();
                    return;
                }
            }

            throw new Exception($"[InstallCheck] {target.GetType().Name} has no field '{label}'.");
        }

        static void SetValue(SerializedProperty property, object value)
        {
            switch (value)
            {
                case bool flag:
                    property.boolValue = flag;
                    break;
                case int number:
                    property.intValue = number;
                    break;
                case Color color:
                    property.colorValue = color;
                    break;
                case string name when property.propertyType == SerializedPropertyType.Enum:
                    property.enumValueIndex = Array.IndexOf(property.enumNames, name);
                    break;
                case string text:
                    property.stringValue = text;
                    break;
                case Array array:
                    property.arraySize = array.Length;
                    for (var i = 0; i < array.Length; i++)
                    {
                        SetValue(property.GetArrayElementAtIndex(i), array.GetValue(i));
                    }

                    break;
                default:
                    property.objectReferenceValue = (Object)value;
                    CoreCheck.Check(property.objectReferenceValue != null, $"{value} does not fit into {property.propertyPath}.");
                    break;
            }
        }

        public static string Get(Object target, string label)
        {
            var property = new SerializedObject(target).GetIterator();
            for (var enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
            {
                if (property.displayName == label)
                {
                    return property.boxedValue?.ToString();
                }
            }

            throw new Exception($"[InstallCheck] {target.GetType().Name} has no field '{label}'.");
        }

        public static GameObject SavePrefab(GameObject gameObject, string path)
        {
            CreateParentFolder(path);
            var prefab = PrefabUtility.SaveAsPrefabAsset(gameObject, path);
            Object.DestroyImmediate(gameObject);
            return prefab;
        }

        public static void CreateEmptyScene(string path)
        {
            CreateParentFolder(path);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CoreCheck.Check(EditorSceneManager.SaveScene(scene, path), $"Could not save {path}.");
        }

        public static void EditScene(string path, Action edit)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            edit();
            EditorSceneManager.MarkSceneDirty(scene);
            CoreCheck.Check(EditorSceneManager.SaveScene(scene), $"Could not save {path}.");
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            CoreCheck.Check(asset != null, $"{path} does not exist.");
            return asset;
        }

        public static void Stretch(GameObject gameObject)
        {
            var rectTransform = (RectTransform)gameObject.transform;
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }

        static string ToMenuPath(string menu)
        {
            return menu.Replace(" > ", "/");
        }

        static void CreateParentFolder(string path)
        {
            CoreCheck.CreateFolder(Path.GetDirectoryName(path));
        }
    }
}
