using System.IO;
using System.Linq;
using System.Text;
using Lighthouse.Editor.Menu;
using Lighthouse.Editor.ScriptableObject;
using UnityEditor;
using UnityEngine;
using Lighthouse;

namespace Lighthouse.Editor.ScriptGenerator
{
    /// <summary>
    /// This is an EditorScript that generates MainSceneId and ModuleSceneId.
    /// The scene can be automatically called when it is added to Unity's scene list, or manually called from the menu.
    /// Nothing is generated until the output folder is set in GenerateSettings.
    /// </summary>
    [InitializeOnLoad]
    public static class SceneIdGenerator
    {
        static SceneIdGenerator()
        {
            EditorBuildSettings.sceneListChanged += OnSceneListChanged;
        }

        static void OnSceneListChanged()
        {
            Generate(LighthouseEditor.GetOrCreateSettings<GenerateSettings>(), SceneType.MainScene, SceneType.ModuleScene);
        }

        [MenuItem("Lighthouse/Generate/Auto/Generate \"MainSceneId\" manually")]
        static void GenerateMainSceneId()
        {
            Generate(LighthouseEditor.GetOrCreateSettings<GenerateSettings>(), SceneType.MainScene);
        }

        [MenuItem("Lighthouse/Generate/Auto/Generate \"ModuleSceneId\" manually")]
        static void GenerateModuleSceneId()
        {
            Generate(LighthouseEditor.GetOrCreateSettings<GenerateSettings>(), SceneType.ModuleScene);
        }

        internal static void Generate(GenerateSettings settings, params SceneType[] sceneTypes)
        {
            // LighthouseEditor has logged why.
            if (settings == null)
            {
                return;
            }

            if (!settings.HasGeneratedFileDirectory)
            {
                LHLogger.LogWarning(
                    "[SceneIdGenerator] Scene ids were not generated because the output folder is not set. " +
                    "Set Generated File Directory in GenerateSettings (menu Lighthouse > Settings > GenerateSettings).");
                return;
            }

            foreach (var sceneType in sceneTypes)
            {
                if (sceneType == SceneType.MainScene)
                {
                    GenerateSceneId("MainScene", settings.MainSceneIdPrefix, settings.MainSceneIdFilePath,
                        settings.GeneratedSceneIdNamespace, settings.MainSceneIdTemplate, GenerateSettings.DefaultMainSceneIdTemplatePath);
                }
                else
                {
                    GenerateSceneId("ModuleScene", settings.ModuleSceneIdPrefix, settings.SceneModuleIdIdFilePath,
                        settings.GeneratedSceneIdNamespace, settings.ModuleSceneIdTemplate, GenerateSettings.DefaultModuleSceneIdTemplatePath);
                }
            }
        }

        static void GenerateSceneId(string sceneIdType, string prefix, string outputPath, string nameSpace,
            TextAsset templateOverride, string defaultTemplatePath)
        {
            var scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .Where(p => !string.IsNullOrWhiteSpace(p) && p.Contains($"{sceneIdType}"))
                .Distinct()
                .ToArray();

            var template = LoadTemplate(templateOverride, defaultTemplatePath);
            if (template == null)
            {
                LHLogger.LogError("[SceneIdGenerator] Failed to load template.");
                return;
            }

            var content = BuildContent(sceneIdType, prefix, scenes, nameSpace, template);
            var result = WriteContent(content, outputPath);
            if (!result)
            {
                LHLogger.LogError("[SceneIdGenerator] Failed to generate SceneID");
                return;
            }

            var assetPath = FsPathToAssetPath(outputPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            LHLogger.Log("[SceneIdGenerator] Generated.");
        }

        static string LoadTemplate(TextAsset templateOverride, string defaultTemplatePath)
        {
            if (templateOverride != null)
            {
                return templateOverride.text;
            }

            var defaultTemplate = AssetDatabase.LoadAssetAtPath<TextAsset>(defaultTemplatePath);
            if (defaultTemplate != null)
            {
                return defaultTemplate.text;
            }

            LHLogger.LogError($"[SceneIdGenerator] Default template not found at: {defaultTemplatePath}");
            return null;
        }

        static string BuildContent(string sceneIdType, string prefix, string[] sceneNames, string nameSpace,
            string template)
        {
            // Normal for a project that has no scene of this type yet.
            if (sceneNames.Length == 0)
            {
                LHLogger.Log($"[SceneIdGenerator] The build has no enabled scene with \"{sceneIdType}\" in its path. Only None was generated.");
            }

            var sceneIdTypeName = $"{sceneIdType}Id";
            var className = $"{prefix}{sceneIdTypeName}";
            var membersBlock = BuildMembersBlock(sceneIdTypeName, sceneNames);
            var allBlock = BuildAllBlock(sceneNames);

            return template
                .Replace("{{NAMESPACE}}", nameSpace)
                .Replace("{{CLASS_NAME}}", className)
                .Replace("{{SCENE_ID_TYPE}}", sceneIdTypeName)
                .Replace("{{MEMBERS_BLOCK}}", membersBlock)
                .Replace("{{ALL_BLOCK}}", allBlock);
        }

        static string BuildMembersBlock(string sceneIdTypeName, string[] sceneNames)
        {
            var sb = new StringBuilder();
            byte id = 1;

            sb.AppendLine(
                $"        public static readonly {sceneIdTypeName} None = new {sceneIdTypeName}({id}, string.Empty);");
            id++;

            foreach (var sceneName in sceneNames)
            {
                var validSceneName = Path.GetFileNameWithoutExtension(sceneName);
                var identifier = SanitizeIdentifier(validSceneName);
                sb.AppendLine(
                    $"        public static readonly {sceneIdTypeName} {identifier} = new {sceneIdTypeName}({id}, \"{validSceneName}\");");
                id++;
            }

            return sb.ToString().TrimEnd('\r', '\n');
        }

        static string BuildAllBlock(string[] sceneNames)
        {
            var sb = new StringBuilder();
            sb.AppendLine("                    None,");

            foreach (var sceneName in sceneNames)
            {
                var validSceneName = Path.GetFileNameWithoutExtension(sceneName);
                var identifier = SanitizeIdentifier(validSceneName);
                sb.AppendLine($"                    {identifier},");
            }

            return sb.ToString().TrimEnd('\r', '\n');
        }

        static bool WriteContent(string content, string sceneIdFilePath)
        {
            var directoryPath = Path.GetDirectoryName(sceneIdFilePath);
            if (!Directory.Exists(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            if (File.Exists(sceneIdFilePath))
            {
                var existing = File.ReadAllText(sceneIdFilePath, Encoding.UTF8);
                if (existing == content)
                {
                    return true;
                }
            }

            File.WriteAllText(sceneIdFilePath, content, new UTF8Encoding(false));
            return true;
        }

        static string FsPathToAssetPath(string fsPath)
        {
            var normalized = fsPath.Replace('\\', '/');
            var dataPath = Application.dataPath.Replace('\\', '/');
            if (normalized.StartsWith(dataPath))
            {
                return "Assets" + normalized.Substring(dataPath.Length);
            }

            return fsPath;
        }

        static string SanitizeIdentifier(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "_Scene";
            }

            var sb = new StringBuilder(name.Length);

            for (var i = 0; i < name.Length; i++)
            {
                var c = name[i];

                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }

            if (char.IsDigit(sb[0]))
            {
                sb.Insert(0, '_');
            }

            return sb.ToString();
        }
    }
}
