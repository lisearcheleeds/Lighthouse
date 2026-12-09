using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    // Parent of the windows. Counterpart of ScreenStackCanvasController.
    // This rect is the placeable area and the clamping reference.
    //
    // Place it anywhere under a Canvas. Windows do not know where they are placed.
    // Order relative to other UI is decided by whoever places it, via Canvas sorting.
    public sealed class ScreenWindowLayer : MonoBehaviour, IScreenWindowLayer
    {
        RectTransform cachedArea;

        public RectTransform Area
        {
            get
            {
                if (cachedArea == null)
                {
                    cachedArea = (RectTransform)transform;
                }

                return cachedArea;
            }
        }

        public void AddChild(IScreenWindow screenWindow)
        {
            screenWindow.SetParent(transform);
        }
    }
}
