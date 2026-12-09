namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Data passed when opening a window. Counterpart of IScreenStackData.
    /// Not collected by the ScreenStack code generator.
    /// </summary>
    public interface IScreenWindowData
    {
        ScreenWindowKey Key { get; }
    }
}
