using System;
using UnityEditor;
using UnityEditor.Build.Player;

namespace InstallCheck
{
    /// <summary>
    /// Compiles the scripts for a player. The scripts for the editor are compiled when Unity opens the project,
    /// and it does not call this method when they have errors.
    /// </summary>
    public static class CompileCheck
    {
        public static void Verify()
        {
            var settings = new ScriptCompilationSettings
            {
                target = EditorUserBuildSettings.activeBuildTarget,
                group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget)
            };

            var result = PlayerBuildInterface.CompilePlayerScripts(settings, "Temp/InstallCheckPlayer");
            if (result.assemblies == null || result.assemblies.Count == 0)
            {
                throw new Exception("[InstallCheck] The scripts do not compile for a player.");
            }
        }
    }
}
