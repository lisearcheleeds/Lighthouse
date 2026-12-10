using System.Collections.Generic;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Receives the ids of scene history entries that left the history.
    /// Called after a transition completes (entries left by Back, skipped Back targets, an intercepted Back target,
    /// and entries trimmed by backMainSceneId) and by PreReboot (every remaining entry). A removed id never comes back.
    /// </summary>
    public interface ISceneHistoryObserver
    {
        void OnHistoryEntriesRemoved(IReadOnlyList<SceneHistoryEntryId> removedEntryIds);
    }
}
