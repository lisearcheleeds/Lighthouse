using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// A single non-modal window. Counterpart of IScreenStack.
    /// Position is the window center in the ScreenWindowLayer's local space and is always clamped.
    /// </summary>
    public interface IScreenWindow : IDisposable
    {
        RectTransform RectTransform { get; }

        ScreenWindowHeader Header { get; }

        Vector2 Position { get; }

        void SetParent(Transform parentTransform);

        // Called by the manager right after creation.
        void Bind(
            ScreenWindowKey key,
            RectTransform layerArea,
            Action<ScreenWindowKey> closeRequested,
            Action<ScreenWindowKey> positionChanged);

        UniTask OnInitialize();

        // Windows without state may return null.
        IScreenWindowState CaptureState();

        void RestoreState(IScreenWindowState state);

        void SetPosition(Vector2 layerLocalPosition);

        void SetFocused(bool isFocused);

        void ResetInAnimation();
        UniTask PlayInAnimation();
        void EndInAnimation();
        void ResetOutAnimation();
        UniTask PlayOutAnimation();
        void EndOutAnimation();
    }
}
