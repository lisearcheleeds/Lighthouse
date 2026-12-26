using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Implements IApplicationLauncher. Runs the launch / reboot sequence and calls IApplicationLaunchProcess hooks.
    /// Failures propagate to the caller; no automatic retry. Must be used from Unity's main thread.
    /// </summary>
    public sealed class ApplicationLauncher : IApplicationLauncher
    {
        readonly ISceneManager sceneManager;
        readonly IApplicationLaunchProcess launchProcess;
        readonly ILauncherSceneLoader launcherSceneLoader;

        bool launchCalled;
        bool firstLaunchCompleted;
        bool isLaunchRunning;
        UniTaskCompletionSource runningReboot;

        public bool IsLaunching => isLaunchRunning || runningReboot != null;

        [Inject]
        public ApplicationLauncher(ISceneManager sceneManager, IApplicationLaunchProcess launchProcess)
            : this(sceneManager, launchProcess, new BuildIndexLauncherSceneLoader())
        {
        }

        internal ApplicationLauncher(
            ISceneManager sceneManager,
            IApplicationLaunchProcess launchProcess,
            ILauncherSceneLoader launcherSceneLoader)
        {
            this.sceneManager = sceneManager ?? throw new ArgumentNullException(nameof(sceneManager));
            this.launchProcess = launchProcess ?? throw new ArgumentNullException(nameof(launchProcess));
            this.launcherSceneLoader = launcherSceneLoader ?? throw new ArgumentNullException(nameof(launcherSceneLoader));
        }

        async UniTask IApplicationLauncher.Launch(CancellationToken cancellationToken)
        {
            if (launchCalled)
            {
                throw new InvalidOperationException("[ApplicationLauncher] Launch can be called only once. Use Reboot to restart.");
            }

            launchCalled = true;
            isLaunchRunning = true;
            try
            {
                await RunFirstLaunchIfNeeded(cancellationToken);
                await RunLaunchAndEnter(cancellationToken);
            }
            finally
            {
                isLaunchRunning = false;
            }
        }

        UniTask IApplicationLauncher.Reboot(CancellationToken cancellationToken)
        {
            if (!launchCalled)
            {
                throw new InvalidOperationException("[ApplicationLauncher] Reboot was called before Launch.");
            }

            if (isLaunchRunning)
            {
                throw new InvalidOperationException("[ApplicationLauncher] Reboot cannot be called while Launch is running.");
            }

            if (runningReboot != null)
            {
                return runningReboot.Task;
            }

            // A completion source lets every caller await the same running reboot.
            var source = new UniTaskCompletionSource();
            runningReboot = source;
            RunReboot(source, cancellationToken).Forget();
            return source.Task;
        }

        async UniTaskVoid RunReboot(UniTaskCompletionSource source, CancellationToken cancellationToken)
        {
            try
            {
                await RebootCore(cancellationToken);
                runningReboot = null;
                source.TrySetResult();
            }
            catch (OperationCanceledException e)
            {
                runningReboot = null;
                source.TrySetCanceled(e.CancellationToken);
            }
            catch (Exception e)
            {
                runningReboot = null;
                source.TrySetException(e);
            }
        }

        async UniTask RebootCore(CancellationToken cancellationToken)
        {
            await ReplaceScenesWithLauncher(cancellationToken);

            // The token of the caller often belongs to one of the scenes that are gone now. It must not stop the reboot halfway.
            await RunFirstLaunchIfNeeded(Application.exitCancellationToken);
            await RunLaunchAndEnter(Application.exitCancellationToken);
        }

        async UniTask ReplaceScenesWithLauncher(CancellationToken cancellationToken)
        {
            var rebootHandle = sceneManager.BeginReboot();
            try
            {
                await UniTask.WaitWhile(() => sceneManager.IsTransition, cancellationToken: cancellationToken);
                await sceneManager.PreReboot(() =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return launchProcess.OnPreReboot(cancellationToken);
                });
                await launcherSceneLoader.LoadLauncherSceneSingle();
            }
            finally
            {
                // OnPreReboot may have ended on another thread.
                await UniTask.SwitchToMainThread();
                rebootHandle?.Dispose();
            }
        }

        async UniTask RunFirstLaunchIfNeeded(CancellationToken cancellationToken)
        {
            if (firstLaunchCompleted)
            {
                return;
            }

            await launchProcess.OnFirstLaunch(cancellationToken);
            await UniTask.SwitchToMainThread();
            firstLaunchCompleted = true;
        }

        async UniTask RunLaunchAndEnter(CancellationToken cancellationToken)
        {
            await launchProcess.OnLaunch(cancellationToken);
            await UniTask.SwitchToMainThread();

            var entryTransitionData = launchProcess.GetEntryTransitionData();
            if (entryTransitionData == null)
            {
                throw new InvalidOperationException("[ApplicationLauncher] IApplicationLaunchProcess.GetEntryTransitionData returned null.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            await sceneManager.TransitionScene(entryTransitionData);
            await launcherSceneLoader.UnloadLauncherScene();
        }
    }
}
