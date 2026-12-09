using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    // Saved values. Position is the window center in layer local space.
    public sealed class ScreenWindowPersistentState
    {
        public ScreenWindowPersistentState(Vector2 position, IScreenWindowState state)
        {
            Position = position;
            State = state;
        }

        public Vector2 Position { get; }

        // Null for windows without state.
        public IScreenWindowState State { get; }
    }
}
