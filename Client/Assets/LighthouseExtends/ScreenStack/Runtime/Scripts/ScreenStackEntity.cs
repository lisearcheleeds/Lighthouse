namespace LighthouseExtends.ScreenStack
{
    public sealed class ScreenStackEntity
    {
        public IScreenStack ScreenStack { get; }
        public IScreenStackData ScreenStackData { get; }

        // OnLeave belongs to OnEnter: not called before it, and not twice.
        internal bool HasLeft { get; set; }

        public ScreenStackEntity(IScreenStack screenStack, IScreenStackData screenStackData)
        {
            ScreenStack = screenStack;
            ScreenStackData = screenStackData;
        }
    }
}
