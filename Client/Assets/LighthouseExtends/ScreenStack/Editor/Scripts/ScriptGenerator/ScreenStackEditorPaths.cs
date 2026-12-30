using System;
using System.IO;
using System.Reflection;
using UnityEditor.PackageManager;
using UnityEngine;

namespace LighthouseExtends.ScreenStack.Editor.ScriptGenerator
{
    static class ScreenStackEditorPaths
    {
        static string packageBasePath;

        // Returns "Packages/com.lisearcheleeds.lighthouseextends.screenstack" when installed as a package,
        // or "Assets/LighthouseExtends/ScreenStack" when the files are directly under Assets (development project).
        public static string PackageBasePath
        {
            get
            {
                if (packageBasePath == null)
                {
                    var info = PackageInfo.FindForAssembly(Assembly.GetExecutingAssembly());
                    packageBasePath = info?.assetPath ?? "Assets/LighthouseExtends/ScreenStack";
                }
                return packageBasePath;
            }
        }
    }
}
