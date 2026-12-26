using System.Threading;
using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Product-side hooks called by IApplicationLauncher. Implement this in the product and register it in the Product scope.
    /// Do not inject IApplicationLauncher into the implementation (circular dependency).
    /// </summary>
    public interface IApplicationLaunchProcess
    {
        /// <summary>
        /// Work needed only once per application run (cache setup, etc.).
        /// If it has never completed (for example, it threw), Reboot runs it again.
        /// </summary>
        UniTask OnFirstLaunch(CancellationToken cancellationToken);

        /// <summary>Work run on every launch and reboot (master data loading, etc.).</summary>
        UniTask OnLaunch(CancellationToken cancellationToken);

        /// <summary>
        /// Product cleanup before reboot. Called after SaveSceneState and before OnLeave of the scene on screen, which is still there.
        /// Input and new transitions are blocked. An exception ends the reboot here, and the scene goes on.
        /// </summary>
        UniTask OnPreReboot(CancellationToken cancellationToken);

        /// <summary>Transition data for the first scene after launch and reboot. Must not be null.</summary>
        TransitionDataBase GetEntryTransitionData();
    }
}
