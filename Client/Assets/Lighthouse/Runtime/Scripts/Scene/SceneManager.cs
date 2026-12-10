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
    public sealed class SceneManager : ISceneManager, ISceneHistory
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
                return;
            }

            await TransitionSceneCore(
                new HistoryEntry(IssueEntryId(), nextTransitionData),
                TransitionDirectionType.Forward,
                transitionType,
                backMainSceneId,
                CancellationToken.None);
        }

        async UniTask ISceneManager.BackScene(TransitionType transitionType)
        {
            if (IsTransition)
            {
                return;
            }

            if (historyStack.Count < 2)
            {
                return;
            }

            var leavingEntry = historyStack.Pop();
            var backTargetEntry = historyStack.Pop();
            removedEntryIds.Add(leavingEntry.Id);

            while (true)
            {
                if (!historyStack.Any())
                {
                    break;
                }

                if (backTargetEntry.TransitionData.CanTransition
                    && backTargetEntry.TransitionData.CanBackTransition
                    && leavingEntry.TransitionData.MainSceneId != backTargetEntry.TransitionData.MainSceneId)
                {
                    break;
                }

                removedEntryIds.Add(backTargetEntry.Id);
                backTargetEntry = historyStack.Pop();
            }

            if (!backTargetEntry.TransitionData.CanTransition || !backTargetEntry.TransitionData.CanBackTransition)
            {
                // If this exception occurs at runtime, call IApplicationLauncher.Reboot after performing the necessary processing.
                throw new InvalidOperationException(
                    $"Back transition target '{backTargetEntry.TransitionData.MainSceneId}' " +
                    "has CanTransition=false or CanBackTransition=false. " +
                    "This indicates an invalid state in the transition stack.");
            }

            await TransitionSceneCore(
                backTargetEntry,
                TransitionDirectionType.Back,
                transitionType,
                null,
                CancellationToken.None);
        }

        async UniTask TransitionSceneCore(
            HistoryEntry nextEntry,
            TransitionDirectionType transitionDirectionType,
            TransitionType transitionType,
            MainSceneId backMainSceneId,
            CancellationToken cancelToken)
        {
            var nextTransitionData = nextEntry.TransitionData;

            if (!nextTransitionData.CanTransition)
            {
                return;
            }

            var currentTransitionData = currentEntry?.TransitionData;
            var currentSceneGroup = currentTransitionData != null ? sceneGroupProvider.GetSceneGroup(currentTransitionData.MainSceneId) : null;
            var nextSceneGroup = sceneGroupProvider.GetSceneGroup(nextTransitionData.MainSceneId);
            var sceneTransitionDiff = new SceneTransitionDiff(currentSceneGroup, currentTransitionData?.MainSceneId, nextSceneGroup, nextTransitionData.MainSceneId);

            // A transition to the current main scene would leave the scene deactivated without loading it again.
            // This also covers Back targets and interception redirects, which go through here.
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

            historyStack.Push(nextEntry);

            if (backMainSceneId != null)
            {
                var found = historyStack.Any(e => e.TransitionData.MainSceneId == backMainSceneId);
                if (!found)
                {
                    LHLogger.LogWarning($"[SceneManager] backMainSceneId '{backMainSceneId}' not found in stack. Stack will not be trimmed.");
                }
                else
                {
                    while (0 < historyStack.Count && historyStack.Peek().TransitionData.MainSceneId != backMainSceneId)
                    {
                        removedEntryIds.Add(historyStack.Pop().Id);
                    }
                }
            }

            NotifyRemovedEntries();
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
