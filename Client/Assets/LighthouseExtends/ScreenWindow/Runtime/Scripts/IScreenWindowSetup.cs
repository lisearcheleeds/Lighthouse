namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Receives the window data. Counterpart of IScreenStackSetup.
    /// May be called again to redraw the window on events.
    /// </summary>
    public interface IScreenWindowSetup<in TScreenWindowData>
        where TScreenWindowData : IScreenWindowData
    {
        void Setup(TScreenWindowData screenWindowData);
    }
}
