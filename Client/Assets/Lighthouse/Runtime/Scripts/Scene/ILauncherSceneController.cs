using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    // Launcher is outside Main/Module scene groups; entry selection and reboot sequencing belong to the caller.
    // Call sequentially on Unity's main thread. Completion means only the Unity operation has finished.
    // Unset configuration and operations that cannot be awaited must fail, rather than look like an absent Launcher.
    public interface ILauncherSceneController
    {
        // Call only after the entry transition completes. An already absent Launcher is a successful no-op.
        UniTask UnloadLauncherSceneAsync();

        // Call after cleanup and ISceneManager.PreReboot. Waits for Single reload, without recreating Root/Product.
        UniTask ReloadLauncherSceneAsync();
    }
}
