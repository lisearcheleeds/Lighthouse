namespace LighthouseExtends.ScreenWindow
{
    // A window and its data. Counterpart of ScreenStackEntity.
    public sealed class ScreenWindowEntity
    {
        public ScreenWindowEntity(IScreenWindow screenWindow, IScreenWindowData screenWindowData)
        {
            ScreenWindow = screenWindow;
            ScreenWindowData = screenWindowData;
        }

        public IScreenWindow ScreenWindow { get; }

        public IScreenWindowData ScreenWindowData { get; }
    }
}
