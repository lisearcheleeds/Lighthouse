using Cysharp.Threading.Tasks;
using VContainer;

namespace LighthouseExtends.ScreenWindow
{
    // Delegates to the manager. Counterpart of ScreenStackModule.
    // There is no proxy; register it separately in each scope that needs it.
    public sealed class ScreenWindowModule : IScreenWindowModule
    {
        readonly IScreenWindowManager screenWindowManager;

        [Inject]
        public ScreenWindowModule(IScreenWindowManager screenWindowManager)
        {
            this.screenWindowManager = screenWindowManager;
        }

        UniTask IScreenWindowModule.Open(IScreenWindowData screenWindowData)
        {
            return screenWindowManager.Open(screenWindowData);
        }

        UniTask IScreenWindowModule.Close(ScreenWindowKey key)
        {
            return screenWindowManager.Close(key);
        }

        void IScreenWindowModule.Focus(ScreenWindowKey key)
        {
            screenWindowManager.Focus(key);
        }

        bool IScreenWindowModule.IsOpen(ScreenWindowKey key)
        {
            return screenWindowManager.IsOpen(key);
        }

        void IScreenWindowModule.CaptureAll()
        {
            screenWindowManager.CaptureAll();
        }
    }
}
