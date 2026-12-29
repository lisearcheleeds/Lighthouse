using System.IO;
using Lighthouse.Editor.ScriptableObject;
using UnityEditor;
using UnityEngine;
using Lighthouse;

namespace Lighthouse.Editor.Menu
{
    /// <summary>
    /// Lighthouse Editor Script
    /// </summary>
    public class LighthouseEditor : UnityEditor.Editor
    {
        const string SettingsDefaultDirectory = "Assets/Settings/Lighthouse";
        const string SettingsFileExtension = ".asset";

        [MenuItem("Lighthouse/Settings/GenerateSettings")]
        public static void ShowGenerateSettings()
        {
            ShowSettings<GenerateSettings>();
        }

        [MenuItem("Lighthouse/Settings/SceneEditSettings")]
        public static void ShowSceneEditSettings()
        {
            ShowSettings<SceneEditSettings>();
        }

        [MenuItem("Lighthouse/Settings/PlayModeStartSceneSettings")]
        public static void ShowPlayModeStartSceneSettings()
        {
            ShowSettings<PlayModeStartSceneSettings>();
        }

        /// <summary>
        /// Returns null when the settings file exists, but Unity cannot read it.
        /// </summary>
        public static T GetOrCreateSettings<T>() where T : UnityEngine.ScriptableObject
        {
            return LoadSettings<T>() ?? CreateSettings<T>();
        }

        static void ShowSettings<T>() where T : UnityEngine.ScriptableObject
        {
            var instance = LoadSettings<T>();
            if (instance == null)
            {
                instance = CreateSettings<T>();
            }

            if (instance == null)
            {
                return;
            }

            Selection.activeObject = instance;
        }

        static T CreateSettings<T>() where T : UnityEngine.ScriptableObject
        {
            var assetPath = $"{SettingsDefaultDirectory}/{typeof(T).Name}{SettingsFileExtension}";
            if (File.Exists(assetPath))
            {
                LHLogger.LogError(
                    $"[LighthouseEditor] Unity cannot read {assetPath}. Repair the file, for example after a merge conflict, " +
                    "or delete it to get the default settings.");
                return null;
            }

            var settings = (T)CreateInstance(typeof(T));
            if (settings == null)
            {
                return null;
            }

            var fsDirPath = Path.Combine(Application.dataPath, "..", SettingsDefaultDirectory);
            if (!Directory.Exists(fsDirPath))
            {
                Directory.CreateDirectory(fsDirPath);
                AssetDatabase.Refresh();
            }

            AssetDatabase.CreateAsset(settings, assetPath);

            if (settings is GenerateSettings generateSettings)
            {
                generateSettings.InitializeDefaults();
                EditorUtility.SetDirty(settings);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return settings;
        }

        static T LoadSettings<T>() where T : UnityEngine.ScriptableObject
        {
            var guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");
            if (guids.Length == 0)
            {
                return null;
            }

            if (1 < guids.Length)
            {
                LHLogger.LogWarning($"[LighthouseEditor] Multiple {typeof(T).Name} found. Using the first one.");
            }

            var path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return (T)AssetDatabase.LoadAssetAtPath(path, typeof(T));
        }
    }
}
