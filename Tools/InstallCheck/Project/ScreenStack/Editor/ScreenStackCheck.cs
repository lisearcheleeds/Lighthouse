using LighthouseExtends.ScreenStack.Editor.ScriptableObject;
using LighthouseExtends.ScreenStack.Editor.ScriptGenerator;
using UnityEditor;

namespace InstallCheck
{
    /// <summary>
    /// Adds the ScreenStack part of the setup guide to CoreCheck: the settings and one dialog
    /// for every base class that the dialog script generator window offers.
    /// </summary>
    public static class ScreenStackCheck
    {
        const string DialogDir = "Assets/Product/Dialog";

        public static void Generate()
        {
            CoreCheck.Generate();

            using var errors = new CoreCheck.ErrorLogCheck();

            CoreCheck.CreateFolder(DialogDir);

            // Step 2 of the setup guide.
            const string SettingsMenu = "Lighthouse/Settings/ScreenStackGenerateSettings";
            CoreCheck.Check(EditorApplication.ExecuteMenuItem(SettingsMenu), $"Menu item not found: {SettingsMenu}");
            var settings = Selection.activeObject as ScreenStackGenerateSettings;
            CoreCheck.Check(settings != null, "The menu did not create ScreenStackGenerateSettings.");
            CoreCheck.Check(settings.ScreenStackEntityFactoryTemplate != null, "The new settings have no entity factory template.");
            CoreCheck.Check(settings.ScreenStackScriptTemplates.Length == 1, "The new settings have no dialog template.");
            CoreCheck.SetSettings(settings,
                ("screenStackEntityFactoryDirectoryAsset", CoreCheck.LoadFolder("Assets/Product/LighthouseGenerated")),
                ("screenStackEntityFactoryNamespace", "Product.LighthouseGenerated"),
                ("screenStackDialogScriptOutputDirectoryAsset", CoreCheck.LoadFolder(DialogDir)),
                ("screenStackDialogScriptNamespace", "Product.Dialog"));

            var baseClasses = ScreenStackDialogScriptGenerator.CollectBaseClasses();
            CoreCheck.Check(baseClasses.Length > 0, "No base class found for dialogs.");
            for (var i = 0; i < baseClasses.Length; i++)
            {
                var name = $"Sample{i}";
                ScreenStackDialogScriptGenerator.GenerateFiles(name, baseClasses[i], settings, settings.ScreenStackScriptTemplates[0]);
                CoreCheck.Expect($"Product.Dialog.{name}.{name}Dialog");
            }

            // Written after the next script reload, once the dialog types exist.
            CoreCheck.Expect("Product.LighthouseGenerated.ScreenStackEntityFactory");
        }
    }
}
