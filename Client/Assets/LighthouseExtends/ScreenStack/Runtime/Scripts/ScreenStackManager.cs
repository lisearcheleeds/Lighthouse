using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse;
using Lighthouse.Input;
using Lighthouse.Scene;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace LighthouseExtends.ScreenStack
{
    /// <summary>
    /// Opens and closes screen stacks, and keeps the stacks suspended by scene transitions.
    /// A suspended stack is saved under the scene history entry it was left from, and is discarded when
    /// ISceneHistory reports that entry as removed. The scene history itself is owned by ISceneManager only.
    /// </summary>
    public class ScreenStackManager : IScreenStackManager, ISceneHistoryObserver, IInitializable, IDisposable
    {
        // Cancelled by Dispose, by Shutdown, and at the end of the application (and of Play Mode in the Editor), when Unity runs the pending
        // continuations once more. The screen stacks are destroyed then, so no command goes on or cleans up after that.
        CancellationTokenSource lifetimeCancellationTokenSource;

        // Keep the token available after the source has been disposed.
        CancellationToken lifetimeCancellationToken;

        bool isShutDown;

        protected Dictionary<SceneHistoryEntryId, List<IScreenStackData>> SuspendedScreenStackDataMap { get; } = new();
        protected List<ScreenStackEntity> ScreenStackEntityList { get; } = new();

        protected Queue<Func<UniTask>> CommandQueue { get; } = new();

        protected IScreenStackCanvasController ScreenStackCanvasController { get; private set; }
        protected IScreenStackEntityFactory ScreenStackEntityFactory { get; private set; }
        protected IScreenStackBackgroundInputBlocker ScreenStackBackgroundInputBlocker { get; private set; }
        protected IInputBlocker InputBlocker { get; private set; }
        protected ISceneHistory SceneHistory { get; private set; }

        // The data of the open screen stacks. The last one is on top.
        protected List<IScreenStackData> ScreenStackDataList { get; set; }

        // The data that Enqueue added and that are not open yet. Open takes the first one.
        protected List<IScreenStackData> WaitingScreenStackDataList { get; } = new();

        protected bool IsProcessing { get; set; }

        // Set by RunBeforeNextCommand.
        Action beforeNextCommand;

        // The last exception of the factory. The open screen stacks are as they were before that command.
        Exception factoryException;

        [Inject]
        public ScreenStackManager()
        {
            StartLifetime();
        }

        [Inject]
        public void Construct(
            IScreenStackCanvasController screenStackCanvasController,
            IScreenStackEntityFactory screenStackEntityFactory,
            IScreenStackBackgroundInputBlocker screenStackBackgroundInputBlocker,
            IInputBlocker inputBlocker,
            ISceneHistory sceneHistory)
        {
            this.ScreenStackCanvasController = screenStackCanvasController;
            this.ScreenStackEntityFactory = screenStackEntityFactory;
            this.ScreenStackBackgroundInputBlocker = screenStackBackgroundInputBlocker;
            this.InputBlocker = inputBlocker;
            this.SceneHistory = sceneHistory;
        }

        void IInitializable.Initialize()
        {
            SceneHistory.AddObserver(this);
        }

        void IDisposable.Dispose()
        {
            SceneHistory.RemoveObserver(this);
            lifetimeCancellationTokenSource.Cancel();
            lifetimeCancellationTokenSource.Dispose();

            // Another token than the one of a Shutdown that still waits for an OnLeave.
            lifetimeCancellationToken = new CancellationToken(true);
        }

        void ISceneHistoryObserver.OnHistoryEntriesRemoved(IReadOnlyList<SceneHistoryEntryId> removedEntryIds)
        {
            foreach (var removedEntryId in removedEntryIds)
            {
                SuspendedScreenStackDataMap.Remove(removedEntryId);
            }
        }

        void IScreenStackManager.Setup()
        {
            if (isShutDown)
            {
                // This manager is in a scope that has outlived its module scene. The next one uses it now.
                // Shutdown may still wait for an OnLeave, and does nothing more after that.
                isShutDown = false;
                ForceDisposeAll();
                lifetimeCancellationTokenSource.Dispose();
                StartLifetime();
            }

            ScreenStackBackgroundInputBlocker.Setup();
        }

        UniTask IScreenStackManager.Enqueue(IScreenStackData screenStackData)
        {
            return EnqueueCommand(
                () =>
                {
                    WaitingScreenStackDataList.Add(screenStackData);
                    return UniTask.CompletedTask;
                },
                () => CheckNotEmpty(screenStackData));
        }

        UniTask IScreenStackManager.Open()
        {
            return EnqueueCommand(
                () => OpenNewScreenStack(WaitingScreenStackDataList[0]),
                () => CheckCanOpen(WaitingScreenStackDataList.FirstOrDefault()));
        }

        UniTask IScreenStackManager.Open(IScreenStackData screenStackData)
        {
            return EnqueueCommand(
                () => OpenNewScreenStack(screenStackData),
                () => CheckCanOpen(screenStackData));
        }

        UniTask IScreenStackManager.Close(IScreenStackData screenStackData)
        {
            return EnqueueCommand(() => CloseScreenStackCore(screenStackData));
        }

        UniTask IScreenStackManager.Close()
        {
            return EnqueueCommand(() => CloseScreenStackCore());
        }

        UniTask IScreenStackManager.ClearAll()
        {
            return EnqueueCommand(() => ClearAllScreenStackCore());
        }

        UniTask IScreenStackManager.ClearCurrentAll()
        {
            return EnqueueCommand(() => ClearCurrentAllScreenStackCore());
        }

        UniTask IScreenStackManager.Resume(SceneHistoryEntryId historyEntryId, bool isPlayInAnimation)
        {
            return EnqueueCommand(async () =>
            {
                ResumeScreenStackCore(historyEntryId);

                if (ScreenStackDataList?.Any() ?? false)
                {
                    await ResumeOpenScreenStacksCore(isPlayInAnimation);
                }
            });
        }

        UniTask IScreenStackManager.Suspend(SceneHistoryEntryId historyEntryId)
        {
            return EnqueueCommand(async () =>
            {
                SuspendScreenStackCore(historyEntryId);
                await ClearCurrentAllScreenStackCore();
            });
        }

        async UniTask IScreenStackManager.Shutdown()
        {
            isShutDown = true;
            beforeNextCommand = null;
            lifetimeCancellationTokenSource.Cancel();

            var shutDownToken = lifetimeCancellationToken;
            await UniTask.WhenAll(ScreenStackEntityList.Where(x => !x.HasLeft).Select(LeaveForShutdown).ToArray());

            // A reboot does not wait forever for an OnLeave. When it ends late, this manager is disposed, or the next module scene uses it.
            if (shutDownToken == lifetimeCancellationToken)
            {
                ForceDisposeAll();
            }
        }

        void IScreenStackManager.RunBeforeNextCommand(Action action)
        {
            beforeNextCommand = action;
        }

        /// <summary>
        /// Runs the commands one after another. Every caller gets the result of its own command, whatever happens to the others.
        /// The check runs right before its command, and throws when the call was wrong. Nothing has changed then.
        /// </summary>
        UniTask EnqueueCommand(Func<UniTask> action, Action check = null)
        {
            // Comes first, because it may call Setup after a Shutdown.
            var before = beforeNextCommand;
            beforeNextCommand = null;
            before?.Invoke();

            if (lifetimeCancellationToken.IsCancellationRequested)
            {
                return UniTask.FromCanceled(lifetimeCancellationToken);
            }

            var tcs = new UniTaskCompletionSource();

            CommandQueue.Enqueue(async () =>
            {
                try
                {
                    lifetimeCancellationToken.ThrowIfCancellationRequested();
                    check?.Invoke();
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                    return;
                }

                try
                {
                    await action();
                    tcs.TrySetResult();
                }
                catch (Exception ex) when (ex is OperationCanceledException || ReferenceEquals(ex, factoryException))
                {
                    tcs.TrySetException(ex);
                }
                catch (Exception) when (lifetimeCancellationToken.IsCancellationRequested)
                {
                    // A step went on although its screen stack was destroyed.
                    tcs.TrySetCanceled(lifetimeCancellationToken);
                }
                catch (Exception ex)
                {
                    // State consistency cannot be guaranteed after an unexpected exception.
                    // Force-dispose all entities so callers can reboot cleanly. The commands behind this one run on the empty stack.
                    LHLogger.LogError($"[ScreenStackManager] Unhandled exception in command. Force disposing all stacks.\n{ex}");
                    try
                    {
                        await LeaveAll();
                        ForceDisposeAll();
                    }
                    finally
                    {
                        tcs.TrySetException(ex);
                    }
                }
            });

            if (!IsProcessing)
            {
                IsProcessing = true;
                CommandProcessLoop().Forget();
            }

            return tcs.Task;
        }

        async UniTaskVoid CommandProcessLoop()
        {
            try
            {
                InputBlocker.Block<ScreenStackManager>();

                while (0 < CommandQueue.Count)
                {
                    try
                    {
                        await CommandQueue.Dequeue()();
                    }
                    catch (Exception ex)
                    {
                        // A command reports its own failure. Only the cleanup after it can end here, and the commands behind it still have to run.
                        if (!lifetimeCancellationToken.IsCancellationRequested)
                        {
                            LHLogger.LogError($"[ScreenStackManager] Unhandled exception in the cleanup of a command.\n{ex}");
                        }
                    }
                }
            }
            finally
            {
                IsProcessing = false;
                InputBlocker.UnBlock<ScreenStackManager>();
            }
        }

        static void CheckNotEmpty(IScreenStackData screenStackData)
        {
            if (screenStackData == null)
            {
                throw new InvalidOperationException("Empty screenStack data");
            }
        }

        void CheckCanOpen(IScreenStackData screenStackData)
        {
            CheckNotEmpty(screenStackData);
            if (ScreenStackEntityList.LastOrDefault()?.ScreenStackData == screenStackData)
            {
                throw new InvalidOperationException($"Duplicate open: {screenStackData}");
            }
        }

        UniTask OpenNewScreenStack(IScreenStackData screenStackData)
        {
            RemoveData(WaitingScreenStackDataList, screenStackData);
            ScreenStackDataList ??= new List<IScreenStackData>();
            ScreenStackDataList.Add(screenStackData);
            return OpenScreenStackCore(true);
        }

        /// <summary>
        /// Opens what is in ScreenStackDataList and not open yet.
        /// </summary>
        protected virtual async UniTask ResumeOpenScreenStacksCore(bool isPlayInAnimation)
        {
            try
            {
                for (var i = ScreenStackEntityList.Count; i < ScreenStackDataList.Count; i++)
                {
                    var screenStackData = ScreenStackDataList[i];
                    var shouldPlayAnimation = isPlayInAnimation && i == ScreenStackDataList.Count - 1;

                    var prevScreenStackEntity = ScreenStackEntityList.LastOrDefault();
                    if (prevScreenStackEntity?.ScreenStackData == screenStackData)
                    {
                        throw new InvalidOperationException($"Duplicate open");
                    }

                    var screenStackEntity = await CreateEntity(screenStackData).AttachExternalCancellation(lifetimeCancellationToken);
                    ScreenStackEntityList.Add(screenStackEntity);
                    if (shouldPlayAnimation)
                    {
                        screenStackEntity.ScreenStack.ResetInAnimation();
                    }
                    else
                    {
                        screenStackEntity.ScreenStack.EndInAnimation();
                    }

                    ScreenStackCanvasController.AddChild(screenStackEntity.ScreenStack, screenStackData.IsSystem);

                    await Run(screenStackEntity.ScreenStack.OnInitialize());

                    if (prevScreenStackEntity != null)
                    {
                        if (!screenStackData.IsOverlayOpen)
                        {
                            prevScreenStackEntity.ScreenStack.EndOutAnimation();
                        }

                        await RunToEnd(() => Leave(prevScreenStackEntity));
                    }

                    await Enter(screenStackEntity, false);

                    if (shouldPlayAnimation)
                    {
                        await Run(screenStackEntity.ScreenStack.PlayInAnimation());
                    }

                    ScreenStackBackgroundInputBlocker.BlockScreenStackBackground(screenStackData.IsSystem);
                }
            }
            catch (Exception) when (!lifetimeCancellationToken.IsCancellationRequested)
            {
                await ClearCurrentAllScreenStackCore();
                throw;
            }
        }

        /// <summary>
        /// Opens the last one of ScreenStackDataList. The new screen stack can cancel this in every step until it is open.
        /// </summary>
        protected virtual async UniTask OpenScreenStackCore(bool isPlayInAnimation)
        {
            var screenStackData = ScreenStackDataList[^1];
            var prevScreenStackEntity = ScreenStackEntityList.LastOrDefault();
            ScreenStackEntity screenStackEntity;
            try
            {
                screenStackEntity = await CreateEntity(screenStackData).AttachExternalCancellation(lifetimeCancellationToken);
            }
            catch (Exception ex)
            {
                // For example an asset that could not be loaded.
                ScreenStackDataList.RemoveAt(ScreenStackDataList.Count - 1);
                factoryException = ex;
                throw;
            }

            ScreenStackEntityList.Add(screenStackEntity);
            try
            {
                if (isPlayInAnimation)
                {
                    screenStackEntity.ScreenStack.ResetInAnimation();
                }
                else
                {
                    screenStackEntity.ScreenStack.EndInAnimation();
                }

                ScreenStackCanvasController.AddChild(screenStackEntity.ScreenStack, screenStackData.IsSystem);

                await Run(screenStackEntity.ScreenStack.OnInitialize());

                if (prevScreenStackEntity != null)
                {
                    if (!screenStackData.IsOverlayOpen)
                    {
                        await RunToEnd(prevScreenStackEntity.ScreenStack.PlayOutAnimation);
                    }

                    await RunToEnd(() => Leave(prevScreenStackEntity));
                }

                await Enter(screenStackEntity, false);

                if (isPlayInAnimation)
                {
                    await Run(screenStackEntity.ScreenStack.PlayInAnimation());
                }

                ScreenStackBackgroundInputBlocker.BlockScreenStackBackground(screenStackData.IsSystem);
            }
            catch (OperationCanceledException) when (!lifetimeCancellationToken.IsCancellationRequested)
            {
                // The one below is on top again, as before.
                ScreenStackDataList.RemoveAt(ScreenStackDataList.Count - 1);
                await Remove(screenStackEntity);

                if (prevScreenStackEntity != null)
                {
                    if (!screenStackData.IsOverlayOpen)
                    {
                        prevScreenStackEntity.ScreenStack.EndInAnimation();
                    }

                    if (prevScreenStackEntity.HasLeft)
                    {
                        await RunToEnd(() => Enter(prevScreenStackEntity, true));
                    }
                }

                throw;
            }
        }

        protected virtual async UniTask CloseScreenStackCore(IScreenStackData screenStackData)
        {
            if (ScreenStackDataList == null || !RemoveData(ScreenStackDataList, screenStackData))
            {
                if (!RemoveData(WaitingScreenStackDataList, screenStackData))
                {
                    foreach (var suspendedScreenStackDataList in SuspendedScreenStackDataMap.Values)
                    {
                        if (RemoveData(suspendedScreenStackDataList, screenStackData))
                        {
                            break;
                        }
                    }
                }

                return;
            }

            // If there is a screenStack view, remove it too.
            var target = ScreenStackEntityList.FirstOrDefault(x => ReferenceEquals(x.ScreenStackData, screenStackData));
            if (target != null)
            {
                await CloseEntity(target);
            }
        }

        protected virtual async UniTask CloseScreenStackCore()
        {
            if (ScreenStackDataList == null || ScreenStackDataList.Count == 0)
            {
                return;
            }

            ScreenStackDataList.RemoveAt(ScreenStackDataList.Count - 1);

            var currentScreenStack = ScreenStackEntityList.LastOrDefault();
            if (currentScreenStack != null)
            {
                await CloseEntity(currentScreenStack);
            }
        }

        async UniTask CloseEntity(ScreenStackEntity target)
        {
            var index = ScreenStackEntityList.IndexOf(target);
            var below = 0 < index ? ScreenStackEntityList[index - 1] : null;
            var wasBelowOnScreen = below != null && IsOnScreen(below);

            if (IsOnScreen(target))
            {
                await RunToEnd(target.ScreenStack.PlayOutAnimation);
            }

            await Remove(target);
            await Run(UniTask.DelayFrame(1));

            if (ScreenStackEntityList.Count == 0)
            {
                ScreenStackBackgroundInputBlocker.UnBlock();
                return;
            }

            if (below == null)
            {
                return;
            }

            var isBelowOnTop = ReferenceEquals(below, ScreenStackEntityList[^1]);
            if (isBelowOnTop)
            {
                await RunToEnd(() => Enter(below, true));
            }

            // It has another neighbour above it now, or none.
            var isBelowOnScreen = IsOnScreen(below);
            if (isBelowOnScreen && !wasBelowOnScreen && !await RunToEnd(below.ScreenStack.PlayInAnimation))
            {
                below.ScreenStack.EndInAnimation();
            }

            if (!isBelowOnScreen && wasBelowOnScreen && !await RunToEnd(below.ScreenStack.PlayOutAnimation))
            {
                below.ScreenStack.EndOutAnimation();
            }

            if (isBelowOnTop)
            {
                ScreenStackBackgroundInputBlocker.BlockScreenStackBackground(below.ScreenStackData.IsSystem);
            }
        }

        // The one on top is on screen, and so is one whose neighbour above it was opened as an overlay.
        bool IsOnScreen(ScreenStackEntity screenStackEntity)
        {
            var above = ScreenStackEntityList.IndexOf(screenStackEntity) + 1;
            return above == ScreenStackEntityList.Count || ScreenStackEntityList[above].ScreenStackData.IsOverlayOpen;
        }

        protected virtual UniTask ClearAllScreenStackCore()
        {
            SuspendedScreenStackDataMap.Clear();
            return ClearCurrentAllScreenStackCore();
        }

        protected virtual async UniTask ClearCurrentAllScreenStackCore()
        {
            ScreenStackDataList?.Clear();
            WaitingScreenStackDataList.Clear();

            // All that are on screen go out together.
            await UniTask.WhenAll(ScreenStackEntityList.Where(IsOnScreen).Select(x => RunToEnd(x.ScreenStack.PlayOutAnimation)).ToArray());

            while (0 < ScreenStackEntityList.Count)
            {
                await Remove(ScreenStackEntityList[^1]);
            }

            ScreenStackBackgroundInputBlocker.UnBlock();
        }

        protected virtual void ResumeScreenStackCore(SceneHistoryEntryId historyEntryId)
        {
            // Saves are allowed to disappear earlier than the history entry: for example, when a scene without
            // the ScreenStack module was in between, this manager's scope was destroyed with its saves.
            if (!SuspendedScreenStackDataMap.Remove(historyEntryId, out var suspendedScreenStackDataList))
            {
                Debug.LogWarning($"[ScreenStackManager] Resume: no suspended stack for '{historyEntryId}'.");
                return;
            }

            ScreenStackDataList ??= new List<IScreenStackData>();
            ScreenStackDataList.AddRange(suspendedScreenStackDataList);
        }

        /// <summary>
        /// Called after an unexpected exception and in a reboot. OnLeave of every screen stack that was entered has been called by then.
        /// </summary>
        protected virtual void ForceDisposeAll()
        {
            ScreenStackDataList?.Clear();
            WaitingScreenStackDataList.Clear();
            SuspendedScreenStackDataMap.Clear();

            foreach (var entity in ScreenStackEntityList)
            {
                try
                {
                    entity.ScreenStack.Dispose();
                }
                catch (Exception ex)
                {
                    LHLogger.LogError($"[ScreenStackManager] {entity.ScreenStackData} could not be disposed.\n{ex}");
                }
            }

            ScreenStackEntityList.Clear();
            ScreenStackBackgroundInputBlocker.UnBlock();
        }

        protected virtual void SuspendScreenStackCore(SceneHistoryEntryId historyEntryId)
        {
            // One save per history entry. It lives until ISceneHistory reports the entry as removed or it is resumed.
            // It exists already when a transition from this entry has failed before.
            if (!SuspendedScreenStackDataMap.TryGetValue(historyEntryId, out var suspendedScreenStackDataList))
            {
                suspendedScreenStackDataList = new List<IScreenStackData>();
                SuspendedScreenStackDataMap.Add(historyEntryId, suspendedScreenStackDataList);
            }

            // Resume also opens what is still waiting now.
            suspendedScreenStackDataList.AddRange(ScreenStackDataList ?? Enumerable.Empty<IScreenStackData>());
            suspendedScreenStackDataList.AddRange(WaitingScreenStackDataList);
        }

        void StartLifetime()
        {
            lifetimeCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(Application.exitCancellationToken);
            lifetimeCancellationToken = lifetimeCancellationTokenSource.Token;
        }

        // Records with the same values are equal, but only one of them belongs to the screen stack that is meant.
        static bool RemoveData(List<IScreenStackData> list, IScreenStackData screenStackData)
        {
            var index = list.FindIndex(x => ReferenceEquals(x, screenStackData));
            if (index < 0)
            {
                return false;
            }

            list.RemoveAt(index);
            return true;
        }

        async UniTask<ScreenStackEntity> CreateEntity(IScreenStackData screenStackData)
        {
            var cancelToken = lifetimeCancellationToken;
            ScreenStackEntity screenStackEntity;
            try
            {
                screenStackEntity = await ScreenStackEntityFactory.CreateAsync(screenStackData, cancelToken);
            }
            finally
            {
                // The factory may end on another thread.
                await UniTask.SwitchToMainThread();
            }

            screenStackEntity.HasLeft = true;
            if (cancelToken.IsCancellationRequested)
            {
                // The factory did not stop, and nobody waits for this screen stack any more.
                screenStackEntity.ScreenStack.Dispose();
            }

            return screenStackEntity;
        }

        UniTask Enter(ScreenStackEntity screenStackEntity, bool isResume)
        {
            screenStackEntity.HasLeft = false;
            return Run(screenStackEntity.ScreenStack.OnEnter(isResume));
        }

        UniTask Leave(ScreenStackEntity screenStackEntity)
        {
            if (screenStackEntity.HasLeft)
            {
                return UniTask.CompletedTask;
            }

            screenStackEntity.HasLeft = true;
            return Run(screenStackEntity.ScreenStack.OnLeave());
        }

        async UniTask Remove(ScreenStackEntity screenStackEntity)
        {
            await RunToEnd(() => Leave(screenStackEntity));
            ScreenStackEntityList.Remove(screenStackEntity);
            screenStackEntity.ScreenStack.Dispose();
        }

        // Not through Run, which ends at once after the cancellation of Shutdown.
        async UniTask LeaveForShutdown(ScreenStackEntity screenStackEntity)
        {
            screenStackEntity.HasLeft = true;
            try
            {
                await screenStackEntity.ScreenStack.OnLeave();
            }
            catch (Exception ex)
            {
                LHLogger.LogError($"[ScreenStackManager] OnLeave of {screenStackEntity.ScreenStackData} failed.\n{ex}");
            }
            finally
            {
                await UniTask.SwitchToMainThread();
            }
        }

        /// <summary>
        /// OnLeave is where a screen stack gives back what it took in OnEnter, for example its input layer.
        /// </summary>
        async UniTask LeaveAll()
        {
            foreach (var screenStackEntity in Enumerable.Reverse(ScreenStackEntityList).ToList())
            {
                try
                {
                    await RunToEnd(() => Leave(screenStackEntity));
                }
                catch (Exception ex) when (!lifetimeCancellationToken.IsCancellationRequested)
                {
                    LHLogger.LogError($"[ScreenStackManager] OnLeave of {screenStackEntity.ScreenStackData} failed.\n{ex}");
                }
            }
        }

        // Ends the command when the screen stacks are gone, also when the step itself never ends.
        // A step may end on another thread. The command goes on on the main thread.
        async UniTask Run(UniTask step)
        {
            try
            {
                await step.AttachExternalCancellation(lifetimeCancellationToken);
            }
            finally
            {
                await UniTask.SwitchToMainThread();
            }
        }

        /// <summary>
        /// Runs a step of a screen stack that leaves or comes back. Its own cancellation does not stop the command:
        /// the other screen stacks need the rest of it. Returns false then.
        /// </summary>
        async UniTask<bool> RunToEnd(Func<UniTask> step)
        {
            try
            {
                await Run(step());
                return true;
            }
            catch (OperationCanceledException) when (!lifetimeCancellationToken.IsCancellationRequested)
            {
                return false;
            }
        }
    }
}
