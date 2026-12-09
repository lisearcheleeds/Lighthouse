using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Parent of the windows. Its rect is the placeable area used for clamping.
    /// Counterpart of IScreenStackCanvasController.
    /// </summary>
    public interface IScreenWindowLayer
    {
        RectTransform Area { get; }

        void AddChild(IScreenWindow screenWindow);
    }
}
