using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Loads and unloads the Launcher scene. Internal seam so ApplicationLauncher can be tested without real scenes.
    /// </summary>
    internal interface ILauncherSceneLoader
    {
        UniTask LoadLauncherSceneSingle();

        UniTask UnloadLauncherScene();
    }
}
