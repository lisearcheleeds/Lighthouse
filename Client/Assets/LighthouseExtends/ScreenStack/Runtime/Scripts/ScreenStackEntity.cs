namespace LighthouseExtends.ScreenStack
{
    public sealed class ScreenStackEntity
    {
        public IScreenStack ScreenStack { get; }
        public IScreenStackData ScreenStackData { get; }

        // Set before OnEnter and after OnLeave. A screen stack that has left does not get another OnLeave.
        internal bool HasLeft { get; set; }

        public ScreenStackEntity(IScreenStack screenStack, IScreenStackData screenStackData)
        {
            ScreenStack = screenStack;
            ScreenStackData = screenStackData;
        }
    }
}
