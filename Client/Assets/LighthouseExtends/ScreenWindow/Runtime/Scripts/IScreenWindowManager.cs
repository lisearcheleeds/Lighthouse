using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Internal implementation behind IScreenWindowModule. Counterpart of IScreenStackManager.
    /// Callers outside the package should use IScreenWindowModule.
    /// </summary>
    public interface IScreenWindowManager
    {
        UniTask Open(IScreenWindowData screenWindowData);

        UniTask Close(ScreenWindowKey key);

        void Focus(ScreenWindowKey key);

        bool IsOpen(ScreenWindowKey key);

        void CaptureAll();

        // Closes the frontmost window and returns true. Returns false when no window is open.
        bool CloseFocusedWindow();

        // Focuses the window under the pointer. Called from ScreenWindowInputLayer.
        void FocusAtScreenPosition(Vector2 screenPosition);
    }
}
