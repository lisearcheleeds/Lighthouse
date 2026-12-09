using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    // Base class for windows. Counterpart of ScreenStackBase.
    //
    // Derived windows implement IScreenWindowSetup<TData>.Setup and, if needed,
    // CaptureState / RestoreState / OnFocusChanged.
    // Dragging, clamping and disposal are handled here.
    public abstract class ScreenWindowBase : MonoBehaviour, IScreenWindow
    {
        [SerializeField] ScreenWindowHeader header;

        RectTransform cachedRectTransform;
        RectTransform layerArea;
        ScreenWindowKey key;
        Action<ScreenWindowKey> closeRequested;
        Action<ScreenWindowKey> positionChanged;
        readonly ScreenWindowDragTracker dragTracker = new();

        public RectTransform RectTransform
        {
            get
            {
                if (cachedRectTransform == null)
                {
                    cachedRectTransform = (RectTransform)transform;
                }

                return cachedRectTransform;
            }
        }

        public ScreenWindowHeader Header
        {
            get
            {
                return header;
            }
        }

        public Vector2 Position
        {
            get
            {
                return RectTransform.anchoredPosition;
            }
        }

        protected ScreenWindowKey Key
        {
            get
            {
                return key;
            }
        }

        public void SetParent(Transform parentTransform)
        {
            transform.SetParent(parentTransform, false);

            // Position is the anchoredPosition relative to the layer (coordinate contract).
            // Anchors and pivot are fixed to the center so the meaning does not depend on how the prefab is built.
            RectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            RectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            RectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        public void Bind(
            ScreenWindowKey windowKey,
            RectTransform area,
            Action<ScreenWindowKey> onCloseRequested,
            Action<ScreenWindowKey> onPositionChanged)
        {
            Debug.Assert(header != null, $"{nameof(header)} is not assigned.", this);

            key = windowKey;
            layerArea = area ?? throw new ArgumentNullException(nameof(area));
            closeRequested = onCloseRequested ?? throw new ArgumentNullException(nameof(onCloseRequested));
            positionChanged = onPositionChanged ?? throw new ArgumentNullException(nameof(onPositionChanged));

            header.Initialize(area);
            header.DragStarted += OnHeaderDragStarted;
            header.DragMoved += OnHeaderDragMoved;
            header.DragEnded += OnHeaderDragEnded;
        }

        public virtual UniTask OnInitialize()
        {
            return UniTask.CompletedTask;
        }

        // Windows without state keep the default (return null).
        public virtual IScreenWindowState CaptureState()
        {
            return null;
        }

        public virtual void RestoreState(IScreenWindowState state)
        {
        }

        public void SetPosition(Vector2 layerLocalPosition)
        {
            RectTransform.anchoredPosition = ClampPosition(layerLocalPosition);
        }

        public void SetFocused(bool isFocused)
        {
            OnFocusChanged(isFocused);
        }

        // Focus visuals (header color, etc.) are up to the derived class. Does nothing by default.
        protected virtual void OnFocusChanged(bool isFocused)
        {
        }

        // Call from a close button, etc. The manager does the actual closing.
        protected void RequestClose()
        {
            closeRequested?.Invoke(key);
        }

        public virtual void ResetInAnimation()
        {
        }

        public virtual UniTask PlayInAnimation()
        {
            return UniTask.CompletedTask;
        }

        public virtual void EndInAnimation()
        {
        }

        public virtual void ResetOutAnimation()
        {
        }

        public virtual UniTask PlayOutAnimation()
        {
            return UniTask.CompletedTask;
        }

        public virtual void EndOutAnimation()
        {
        }

        public virtual void Dispose()
        {
            if (header != null)
            {
                header.DragStarted -= OnHeaderDragStarted;
                header.DragMoved -= OnHeaderDragMoved;
                header.DragEnded -= OnHeaderDragEnded;
            }

            Destroy(gameObject);
        }

        void OnHeaderDragStarted(Vector2 pointerLayerLocal)
        {
            dragTracker.Begin(RectTransform.anchoredPosition, pointerLayerLocal);
        }

        void OnHeaderDragMoved(Vector2 pointerLayerLocal)
        {
            SetPosition(dragTracker.Move(pointerLayerLocal));
        }

        void OnHeaderDragEnded()
        {
            // Save when the drag ends (write-through). Saved values are always clamped.
            positionChanged?.Invoke(key);
        }

        Vector2 ClampPosition(Vector2 desiredCenter)
        {
            if (layerArea == null || header == null)
            {
                return desiredCenter;
            }

            return ScreenWindowPositionClamp.Clamp(
                desiredCenter,
                RectTransform.rect.size,
                header.HeaderHeight,
                layerArea.rect);
        }
    }
}
