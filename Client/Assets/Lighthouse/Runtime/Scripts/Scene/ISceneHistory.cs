namespace Lighthouse.Scene
{
    /// <summary>
    /// Lets an extension follow the scene transition history owned by ISceneManager without copying it.
    /// Registered observers are told which history entries were removed: once per entry, when the change is committed.
    /// Add and remove each observer exactly once; a duplicate add or an unknown remove throws.
    /// </summary>
    public interface ISceneHistory
    {
        void AddObserver(ISceneHistoryObserver observer);
        void RemoveObserver(ISceneHistoryObserver observer);
    }
}
