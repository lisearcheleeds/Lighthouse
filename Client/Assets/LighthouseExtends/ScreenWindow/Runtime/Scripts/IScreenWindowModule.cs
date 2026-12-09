using Cysharp.Threading.Tasks;

namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Public entry point for opening and closing windows. Counterpart of IScreenStackModule.
    /// Open on a key that is already open only focuses it; Open while the same key is being created does nothing.
    /// CaptureAll writes the current state of every open window to the state store (call it before saving).
    /// </summary>
    public interface IScreenWindowModule
    {
        UniTask Open(IScreenWindowData screenWindowData);

        UniTask Close(ScreenWindowKey key);

        void Focus(ScreenWindowKey key);

        bool IsOpen(ScreenWindowKey key);

        void CaptureAll();
    }
}
