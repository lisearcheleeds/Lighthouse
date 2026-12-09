using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LighthouseExtends.ScreenWindow
{
    // Header dragging. Pointer positions are reported in the layer's local space
    // (eventData.delta is in screen pixels and drifts by scaleFactor under a CanvasScaler.
    // ScreenPointToLocalPointInRectangle converts correctly for both Overlay and Screen Space - Camera).
    public sealed class ScreenWindowHeader : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] RectTransform headerRectTransform;

        RectTransform layerArea;
        bool isDragging;

        // Used for clamping. In canvas reference-resolution units, not screen pixels.
        public float HeaderHeight
        {
            get
            {
                return headerRectTransform != null ? headerRectTransform.rect.height : 0f;
            }
        }

        // Pointer position at press time, in layer local space.
        public event Action<Vector2> DragStarted;

        // Current pointer position, in layer local space.
        public event Action<Vector2> DragMoved;

        public event Action DragEnded;

        public void Initialize(RectTransform area)
        {
            layerArea = area ?? throw new ArgumentNullException(nameof(area));
            if (headerRectTransform == null)
            {
                headerRectTransform = transform as RectTransform;
            }
        }

        void IBeginDragHandler.OnBeginDrag(PointerEventData eventData)
        {
            if (layerArea == null)
            {
                return;
            }

            isDragging = RectTransformUtility.ScreenPointToLocalPointInRectangle(
                layerArea,
                eventData.pressPosition,
                eventData.pressEventCamera,
                out var pressLayerLocalPoint);
            if (isDragging)
            {
                DragStarted?.Invoke(pressLayerLocalPoint);
            }
        }

        void IDragHandler.OnDrag(PointerEventData eventData)
        {
            if (!isDragging || layerArea == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    layerArea,
                    eventData.position,
                    eventData.pressEventCamera,
                    out var layerLocalPoint))
            {
                return;
            }

            DragMoved?.Invoke(layerLocalPoint);
        }

        void IEndDragHandler.OnEndDrag(PointerEventData eventData)
        {
            if (!isDragging)
            {
                return;
            }

            isDragging = false;
            DragEnded?.Invoke();
        }
    }
}
