using System.IO;
using Lighthouse.Editor.PropertyDrawer;
using LighthouseExtends.ScreenStack.Editor.ScriptGenerator;
using UnityEditor;
using UnityEngine;

namespace LighthouseExtends.ScreenStack.Editor.ScriptableObject
{
    public class ScreenStackGenerateSettings : UnityEngine.ScriptableObject
    {
        const string DefaultAssetPath = "Assets/Settings/Lighthouse/ScreenStackGenerateSettings.asset";

        [SerializeField, FolderOnly] DefaultAsset screenStackEntityFactoryDirectoryAsset;
        [SerializeField] string screenStackEntityFactoryClassName = "ScreenStackEntityFactory";
        [SerializeField] string screenStackEntityFactoryNamespace = "YourProduct";
        [SerializeField] TextAsset screenStackEntityFactoryTemplate;

        [Header("ScreenStack Dialog Script Generation")]
        [SerializeField, FolderOnly] DefaultAsset screenStackDialogScriptOutputDirectoryAsset;
        [SerializeField] string screenStackDialogScriptNamespace = "YourProduct";

        [Header("ScreenStack Dialog Script Templates")]
        [SerializeField] ScreenStackScriptTemplate[] screenStackScriptTemplates = System.Array.Empty<ScreenStackScriptTemplate>();

        public static string DefaultDialogTemplatePath =>
            $"{ScreenStackEditorPaths.PackageBasePath}/Editor/Scripts/ScriptGenerator/DefaultTemplates/DefaultDialogTemplate/DefaultDialogTemplate.asset";
        public static string DefaultDialogTemplateDir =>
            $"{ScreenStackEditorPaths.PackageBasePath}/Editor/Scripts/ScriptGenerator/DefaultTemplates/DefaultDialogTemplate";
        static string DefaultEntityFactoryTemplatePath =>
            $"{ScreenStackEditorPaths.PackageBasePath}/Editor/Scripts/ScriptGenerator/ScreenStackEntityFactoryTemplate.txt";

        public string ScreenStackEntityFactoryFilePath =>
            screenStackEntityFactoryDirectoryAsset == null
                ? string.Empty
                : Path.GetFullPath(Path.Combine(AssetDatabase.GetAssetPath(screenStackEntityFactoryDirectoryAsset),
                    $"{screenStackEntityFactoryClassName}.g.cs"));

        public string ScreenStackEntityFactoryClassName => screenStackEntityFactoryClassName;
        public string ScreenStackEntityFactoryNamespace => screenStackEntityFactoryNamespace;
        public TextAsset ScreenStackEntityFactoryTemplate => screenStackEntityFactoryTemplate;

        public string ScreenStackDialogScriptOutputDirectory
        {
            get
            {
                if (screenStackDialogScriptOutputDirectoryAsset == null)
                {
                    return string.Empty;
                }

                return AssetDatabase.GetAssetPath(screenStackDialogScriptOutputDirectoryAsset);
            }
        }

        public string ScreenStackDialogScriptNamespace => screenStackDialogScriptNamespace;
        public ScreenStackScriptTemplate[] ScreenStackScriptTemplates => screenStackScriptTemplates;

        /// <summary>
        /// Returns the settings of the project, or null when it has none. The asset may be in any folder.
        /// </summary>
        internal static ScreenStackGenerateSettings Load()
        {
            var guids = AssetDatabase.FindAssets($"t:{nameof(ScreenStackGenerateSettings)}");
            if (guids.Length == 0)
            {
                return null;
            }

            if (guids.Length > 1)
            {
                Debug.LogWarning($"[ScreenStackGenerateSettings] Multiple {nameof(ScreenStackGenerateSettings)} found. Using the first one.");
            }

            return AssetDatabase.LoadAssetAtPath<ScreenStackGenerateSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        // Null when the settings file exists, but Unity cannot read it.
        internal static ScreenStackGenerateSettings LoadOrCreate()
        {
            var settings = Load();
            if (settings != null)
            {
                return settings;
            }

            if (File.Exists(DefaultAssetPath))
            {
                Debug.LogError(
                    $"[ScreenStackGenerateSettings] Unity cannot read {DefaultAssetPath}. Repair the file, for example after a merge conflict, " +
                    "or delete it to get the default settings.");
                return null;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(DefaultAssetPath));
            AssetDatabase.Refresh();

            settings = CreateInstance<ScreenStackGenerateSettings>();
            settings.InitializeDefaults();
            AssetDatabase.CreateAsset(settings, DefaultAssetPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        void Reset()
        {
            InitializeDefaults();
        }

        /// <summary>
        /// Assigns the templates that come with the package.
        /// </summary>
        public void InitializeDefaults()
        {
            InitializeEntityFactoryTemplateDefaults();

            var dialogTemplate = AssetDatabase.LoadAssetAtPath<ScreenStackScriptTemplate>(DefaultDialogTemplatePath);
            screenStackScriptTemplates = dialogTemplate != null
                ? new[] { dialogTemplate }
                : System.Array.Empty<ScreenStackScriptTemplate>();
        }

        public void InitializeEntityFactoryTemplateDefaults()
        {
            screenStackEntityFactoryTemplate = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultEntityFactoryTemplatePath);
        }

        public void InitializeDefaults(ScreenStackScriptTemplate[] templates)
        {
            InitializeEntityFactoryTemplateDefaults();
            screenStackScriptTemplates = templates;
        }
    }
}
