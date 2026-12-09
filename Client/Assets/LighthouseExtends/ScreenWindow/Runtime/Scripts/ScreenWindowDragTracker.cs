using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    public sealed class ScreenWindowDragTracker
    {
        Vector2 grabOffset;

        public void Begin(Vector2 windowPosition, Vector2 pointerLayerLocal)
        {
            grabOffset = windowPosition - pointerLayerLocal;
        }

        public Vector2 Move(Vector2 pointerLayerLocal)
        {
            return pointerLayerLocal + grabOffset;
        }
    }
}
