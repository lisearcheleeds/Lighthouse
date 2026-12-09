namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Stores window position and state. Implemented by the product (for example, kept in save data).
    /// The store keeps values as given; clamping is done by the window, which knows the layer rect.
    /// </summary>
    public interface IScreenWindowStateStore
    {
        bool TryGet(string persistenceKey, out ScreenWindowPersistentState state);

        void Save(string persistenceKey, ScreenWindowPersistentState state);
    }
}
