using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Implements ISceneManager, maintaining a transition history stack and delegating execution to ISceneTransitionController.
    /// Guards against concurrent transitions and resolves the Back target by walking the stack for a valid returnable scene.
    /// Owns the history: each entry has a SceneHistoryEntryId, and ISceneHistory observers are told which entries left it.
    /// </summary>
    public sealed class SceneManager : ISceneManager, ISceneHistory, IDisposable
    {
        sealed class HistoryEntry
        {
            public SceneHistoryEntryId Id { get; }
            public TransitionDataBase TransitionData { get; }

            public HistoryEntry(SceneHistoryEntryId id, TransitionDataBase transitionData)
            {
                Id = id;
                TransitionData = transitionData;
            }
        }

        readonly ISceneTransitionController sceneTransitionController;
        readonly IMainSceneManager mainSceneManager;
        readonly IModuleSceneManager moduleSceneManager;
        readonly ISceneGroupProvider sceneGroupProvider;

        // Transitions belong to this scope and must stop when the container disposes it.
        readonly CancellationTokenSource lifetimeCancellationTokenSource = new();

        // Also stops at the end of the application (and of Play mode in the Editor): Unity runs the pending continuations
        // once more after the scenes are destroyed and before the container is disposed.
        readonly CancellationTokenSource transitionCancellationTokenSource;

        // Keep the token available after the sources have been disposed.
        readonly CancellationToken transitionCancellationToken;

        bool disposed;

        public bool IsTransition { get; private set; }

        public MainSceneId CurrentMainSceneId => currentEntry?.TransitionData.MainSceneId;

        readonly Stack<HistoryEntry> historyStack = new();

        // Entries that have left historyStack but have not been reported to the observers yet.
        // Reported when the next transition completes, or by PreReboot.
        readonly List<SceneHistoryEntryId> removedEntryIds = new();

        readonly List<ISceneHistoryObserver> historyObservers = new();

        // The scene on screen. Written only when a transition completes (and cleared by PreReboot).
        // Not the same as historyStack.Peek(): BackScene pops the stack before the transition starts.
        HistoryEntry currentEntry;

        long lastIssuedEntryIdValue;

        [Inject]
        public SceneManager(
            ISceneTransitionController sceneTransitionController,
            IMainSceneManager mainSceneManager,
            IModuleSceneManager moduleSceneManager,
            ISceneGroupProvider sceneGroupProvider)
        {
            this.sceneTransitionController = sceneTransitionController;
            this.mainSceneManager = mainSceneManager;
            this.moduleSceneManager = moduleSceneManager;
            this.sceneGroupProvider = sceneGroupProvider;
            transitionCancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(
                lifetimeCancellationTokenSource.Token,
                Application.exitCancellationToken);
            transitionCancellationToken = transitionCancellationTokenSource.Token;
        }

        /// <summary>
        /// Cancels transitions when the owning scope ends, without notifying history observers during teardown.
        /// </summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            try
            {
                lifetimeCancellationTokenSource.Cancel();
            }
            finally
            {
                transitionCancellationTokenSource.Dispose();
                lifetimeCancellationTokenSource.Dispose();
            }
        }

        void ISceneHistory.AddObserver(ISceneHistoryObserver observer)
        {
            if (historyObservers.Contains(observer))
            {
                throw new InvalidOperationException($"[SceneManager] The scene history observer '{observer}' is already registered.");
            }

            historyObservers.Add(observer);
        }

        void ISceneHistory.RemoveObserver(ISceneHistoryObserver observer)
        {
            if (!historyObservers.Remove(observer))
            {
                throw new InvalidOperationException($"[SceneManager] The scene history observer '{observer}' is not registered.");
            }
        }

        async UniTask ISceneManager.TransitionScene(
            TransitionDataBase nextTransitionData,
            TransitionType transitionType,
            MainSceneId backMainSceneId)
        {
            if (IsTransition)
            {
                throw new InvalidOperationException(
                    $"[SceneManager] TransitionScene to '{nextTransitionData.MainSceneId}' was called during a scene transition. " +
                    "Check IsTransition before calling.");
            }

            transitionCancellationToken.ThrowIfCancellationRequested();

            // Checked before the transition starts: once the scene has changed, a missing target could only be logged
            // and the history would no longer match what the caller asked for.
            if (backMainSceneId != null && historyStack.All(e => e.TransitionData.MainSceneId != backMainSceneId))
            {
                throw new InvalidOperationException(
                    $"[SceneManager] backMainSceneId '{backMainSceneId}' is not in the scene history. " +
                    "Pass a scene that is in the history, or null to keep the history as it is.");
            }

            await TransitionSceneCore(
                new HistoryEntry(IssueEntryId(), nextTransitionData),
                TransitionDirectionType.Forward,
                transitionType,
                backMainSceneId,
                transitionCancellationToken);
        }

        async UniTask ISceneManager.BackScene(TransitionType transitionType)
        {
            if (IsTransition)
            {
                throw new InvalidOperationException(
                    "[SceneManager] BackScene was called during a scene transition. Check IsTransition before calling.");
            }

            // A request that cannot start must not pop the history.
            transitionCancellationToken.ThrowIfCancellationRequested();

            if (historyStack.Count < 2)
            {
                return;
            }

            // Find the target before touching the stack. The current scene is never a target: a transition to it
            // would leave the scene deactivated. When no entry can be returned to, Back does nothing,
            // just like with a single entry. The stack is only changed once a target is found.
            var leavingEntry = historyStack.Peek();
            var backTargetEntry = historyStack.Skip(1).FirstOrDefault(e => CanBeBackTarget(e, leavingEntry));
            if (backTargetEntry == null)
            {
                return;
            }

            // Pop the leaving entry and the skipped ones; they leave the history. The target is pushed again on completion.
            while (historyStack.Peek() != backTargetEntry)
            {
                removedEntryIds.Add(historyStack.Pop().Id);
            }

            historyStack.Pop();

            await TransitionSceneCore(
                backTargetEntry,
                TransitionDirectionType.Back,
                transitionType,
                null,
                transitionCancellationToken);
        }

        static bool CanBeBackTarget(HistoryEntry entry, HistoryEntry leavingEntry)
        {
            return entry.TransitionData.CanTransition
                && entry.TransitionData.CanBackTransition
                && entry.TransitionData.MainSceneId != leavingEntry.TransitionData.MainSceneId;
        }

        async UniTask TransitionSceneCore(
            HistoryEntry nextEntry,
            TransitionDirectionType transitionDirectionType,
            TransitionType transitionType,
            MainSceneId backMainSceneId,
            CancellationToken cancelToken)
        {
            var nextTransitionData = nextEntry.TransitionData;

            // Not a dropped request: the data itself decides that it is not a destination now, so it is skipped by design.
            if (!nextTransitionData.CanTransition)
            {
                return;
            }

            var currentTransitionData = currentEntry?.TransitionData;
            var currentSceneGroup = currentTransitionData != null ? GetSceneGroup(currentTransitionData.MainSceneId) : null;
            var nextSceneGroup = GetSceneGroup(nextTransitionData.MainSceneId);
            var sceneTransitionDiff = new SceneTransitionDiff(currentSceneGroup, currentTransitionData?.MainSceneId, nextSceneGroup, nextTransitionData.MainSceneId);

            // A transition to the current main scene would leave the scene deactivated without loading it again.
            // Covers forward transitions and interception redirects. BackScene never picks the current scene as a target.
            if (currentTransitionData != null && currentTransitionData.MainSceneId == nextTransitionData.MainSceneId)
            {
                throw new InvalidOperationException(
                    $"[SceneManager] Cannot transition to the current main scene '{nextTransitionData.MainSceneId}'.");
            }

            TransitionDataBase interceptRedirect = null;

            try
            {
                IsTransition = true;

                await sceneTransitionController.StartTransitionSequence(
                    nextTransitionData,
                    sceneTransitionDiff,
                    currentEntry?.Id,
                    nextEntry.Id,
                    transitionDirectionType,
                    transitionType,
                    cancelToken);
            }
            catch (LHSceneInterceptException intercept)
            {
                interceptRedirect = intercept.RedirectTo;
            }
            catch (OperationCanceledException)
            {
                // A cancellation is not a failure: no error log, and the caller decides what it means.
                // The history is left as for a failure: the scene on screen stays the current entry.
                if (transitionDirectionType == TransitionDirectionType.Back)
                {
                    // BackScene already popped the target and it is not entered. Reported with the next completion or by PreReboot.
                    removedEntryIds.Add(nextEntry.Id);
                }

                throw;
            }
            catch (Exception e)
            {
                // Intentionally no recovery attempt. Scene and data consistency cannot be guaranteed after an exception.
                // Callers should handle this exception and restart the application with IApplicationLauncher.Reboot.
                LHLogger.LogError($"[SceneManager] Exception during scene transition to '{nextTransitionData.MainSceneId}'.\n{e}");

                if (transitionDirectionType == TransitionDirectionType.Back)
                {
                    // BackScene already popped the target and it is not entered. Reported by PreReboot.
                    removedEntryIds.Add(nextEntry.Id);
                }

                throw;
            }
            finally
            {
                IsTransition = false;
            }

            if (interceptRedirect != null)
            {
                if (transitionDirectionType == TransitionDirectionType.Back)
                {
                    // BackScene already popped the target. It is not entered, so it leaves the history.
                    removedEntryIds.Add(nextEntry.Id);
                }

                await ((ISceneManager)this).TransitionScene(interceptRedirect);
                return;
            }

            currentEntry = nextEntry;

            if (backMainSceneId != null)
            {
                TrimHistoryTo(backMainSceneId, nextEntry.TransitionData.MainSceneId);
            }

            historyStack.Push(nextEntry);

            NotifyRemovedEntries();
        }

        SceneGroup GetSceneGroup(MainSceneId mainSceneId)
        {
            var sceneGroup = sceneGroupProvider.GetSceneGroup(mainSceneId);
            if (sceneGroup == null || !sceneGroup.SceneModuleMap.ContainsKey(mainSceneId))
            {
                throw new InvalidOperationException(
                    $"[SceneManager] The scene '{mainSceneId}' is not in a SceneGroup. " +
                    "ISceneGroupProvider.GetSceneGroup must return the group that contains the scene.");
            }

            return sceneGroup;
        }

        // Trims the history below the entry about to be pushed, so that Back from it returns to backMainSceneId.
        // When backMainSceneId is the next scene itself, its older entry is removed as well and the new entry replaces it.
        // TransitionScene has already checked that backMainSceneId is in the history.
        void TrimHistoryTo(MainSceneId backMainSceneId, MainSceneId nextMainSceneId)
        {
            while (historyStack.Peek().TransitionData.MainSceneId != backMainSceneId)
            {
                removedEntryIds.Add(historyStack.Pop().Id);
            }

            if (backMainSceneId == nextMainSceneId)
            {
                removedEntryIds.Add(historyStack.Pop().Id);
            }
        }

        async UniTask ISceneManager.PreReboot()
        {
            if (IsTransition)
            {
                throw new InvalidOperationException(
                    "[SceneManager] PreReboot cannot be called during a scene transition. " +
                    "Use IApplicationLauncher.Reboot, which waits for the transition to end.");
            }

            await mainSceneManager.PreReboot();
            await moduleSceneManager.PreReboot();

            removedEntryIds.AddRange(historyStack.Select(e => e.Id));
            historyStack.Clear();
            currentEntry = null;

            NotifyRemovedEntries();
        }

        SceneHistoryEntryId IssueEntryId()
        {
            lastIssuedEntryIdValue++;
            return new SceneHistoryEntryId(lastIssuedEntryIdValue);
        }

        void NotifyRemovedEntries()
        {
            if (removedEntryIds.Count == 0)
            {
                return;
            }

            var removed = removedEntryIds.ToArray();
            removedEntryIds.Clear();

            // Copy the list: an observer may remove itself while being notified.
            foreach (var observer in historyObservers.ToArray())
            {
                observer.OnHistoryEntriesRemoved(removed);
            }
        }
    }
}
