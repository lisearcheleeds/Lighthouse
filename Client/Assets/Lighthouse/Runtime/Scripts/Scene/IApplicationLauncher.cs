using System.Threading;
using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Owns the application launch and reboot sequence.
    /// Launch: OnFirstLaunch → OnLaunch → transition to the entry scene → unload the Launcher scene (build index 0).
    /// Reboot: wait for the current transition → SaveSceneState of the scene on screen → OnPreReboot → OnLeave and OnUnload of the scenes
    /// → reload the Launcher scene (Single) → OnLaunch → transition to the entry scene → unload the Launcher scene.
    /// Input and new transitions are blocked from the call of Reboot until the Launcher scene is loaded.
    /// Product-specific work is supplied through IApplicationLaunchProcess.
    /// </summary>
    public interface IApplicationLauncher
    {
        /// <summary>True while Launch or Reboot is running.</summary>
        bool IsLaunching { get; }

        /// <summary>
        /// Runs the first launch. Completes after the entry transition and the Launcher unload have finished.
        /// Can be called only once.
        /// </summary>
        UniTask Launch(CancellationToken cancellationToken = default);

        /// <summary>
        /// Restarts the application from the Launcher scene. Root and Product scopes are kept.
        /// A call made while another Reboot is running joins that Reboot.
        /// What a scene throws while it is saved and left is logged, and the reboot goes on. Exceptions of IApplicationLaunchProcess reach the caller.
        /// The token can stop the reboot until OnPreReboot has ended. After that it is ignored, so it may belong to a scene.
        /// Do not await this from inside a scene transition (e.g. OnEnter); it waits for the transition to end.
        /// </summary>
        UniTask Reboot(CancellationToken cancellationToken = default);
    }
}
