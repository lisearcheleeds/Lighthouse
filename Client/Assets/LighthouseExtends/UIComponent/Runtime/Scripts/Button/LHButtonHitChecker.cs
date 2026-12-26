using System.Collections.Generic;
using System.Linq;
using Lighthouse.Input;
using LighthouseExtends.UIComponent.InputBlocker;
using LighthouseExtends.UIComponent.RaycastTargetObject;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LighthouseExtends.UIComponent.Button
{
    /// <summary>
    /// Raycasts at a button, for input that has no pointer: keys, gamepads and the back button of a device.
    /// When a mask or the edge of the screen cuts off a part of the button, only the rest of it counts.
    /// </summary>
    public static class LHButtonHitChecker
    {
        static readonly List<RaycastResult> raycastResults = new();
        static readonly Vector3[] corners = new Vector3[4];

        static readonly Vector2 center = new(0.5f, 0.5f);
        static readonly Vector2[] placesNearTheCorners = { new(0.1f, 0.1f), new(0.9f, 0.1f), new(0.1f, 0.9f), new(0.9f, 0.9f) };

        /// <summary>
        /// True when a pointer at the center or at the pivot of the button can press it now: it is interactable, and nothing covers it there.
        /// </summary>
        public static bool IsHittable(LHButton button)
        {
            return button.IsInteractable()
                && !IsBehindAnInputBlocker(button)
                && (IsHittableAt(button, GetPosition(button, center)) || IsHittableAt(button, button.transform.position));
        }

        /// <summary>
        /// Clicks the button when it is hittable. So a key can close a dialog, and does nothing while the input is blocked.
        /// </summary>
        public static bool TryClick(LHButton button)
        {
            if (!IsHittable(button))
            {
                return false;
            }

            button.onClick.Invoke();
            return true;
        }

        // True when something that blocks the input covers the button: an IInputBlocker, or an LHRaycastTargetObject like the one behind a dialog.
        // The hit area of a smaller button in front of this one is an LHRaycastTargetObject too, but a pointer can press this one beside it.
        internal static bool IsInputBlocked(LHButton button)
        {
            if (IsBehindAnInputBlocker(button))
            {
                return true;
            }

            var isFound = false;
            foreach (var place in placesNearTheCorners.Prepend(center))
            {
                Raycast(button, GetPosition(button, place));
                var index = raycastResults.FindIndex(r => IsPartOf(r, button));
                if (0 <= index)
                {
                    if (!raycastResults.Take(index).Any(IsBlocker))
                    {
                        return false;
                    }

                    isFound = true;
                }
            }

            // The button is out of sight, or it has no raycast target.
            return isFound || IsBehindABlockerOfTheScreen(button);
        }

        // A raycast does not find the cover of the blocker in the frame in which the block begins.
        static bool IsBehindAnInputBlocker(LHButton button)
        {
            var canvas = button.GetComponentInParent<Canvas>();
            return canvas != null && Object.FindObjectsByType<LHInputBlocker>(FindObjectsSortMode.None)
                .Any(x => x.IsBlocked && !IsOnTheBlocker(x) && 0 <= GetOrder(x.Canvas).CompareTo(GetOrder(canvas)));

            // For example, a button that cancels what the user is waiting for.
            bool IsOnTheBlocker(LHInputBlocker inputBlocker)
            {
                return button.transform.IsChildOf(inputBlocker.Canvas.transform);
            }
        }

        // The cover of an LHInputBlocker stays for a moment after the last block. Code that has waited for the end of the block can click at once.
        static bool IsHittableAt(LHButton button, Vector3 position)
        {
            Raycast(button, position);
            var index = raycastResults.FindIndex(r => !IsCoverOfAnEndedBlock(r));
            return 0 <= index && IsPartOf(raycastResults[index], button);
        }

        static bool IsPartOf(RaycastResult result, LHButton button)
        {
            return result.gameObject.transform.IsChildOf(button.transform);
        }

        static bool IsBlocker(RaycastResult result)
        {
            return result.gameObject.TryGetComponent<Graphic>(out var graphic)
                && (graphic is LHRaycastTargetObject
                    || graphic.GetComponentInParent<IInputBlocker>() is { IsBlocked: true }
                    || IsCoverOfAnEndedBlock(result));
        }

        static bool IsCoverOfAnEndedBlock(RaycastResult result)
        {
            var inputBlocker = result.gameObject.GetComponentInParent<LHInputBlocker>();
            return inputBlocker != null && inputBlocker.IsCoverOfAnEndedBlock(result.gameObject);
        }

        // The place is normalized: (0, 0) and (1, 1) are the corners of the visible part of the button.
        static Vector3 GetPosition(LHButton button, Vector2 place)
        {
            return button.transform is RectTransform rectTransform
                ? rectTransform.TransformPoint(Rect.NormalizedToPoint(GetVisibleRect(rectTransform), place))
                : button.transform.position;
        }

        static void Raycast(LHButton button, Vector3 position)
        {
            raycastResults.Clear();

            var raycaster = button.GetComponentInParent<GraphicRaycaster>();
            if (raycaster != null)
            {
                Raycast(RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, position));
            }
        }

        static void Raycast(Vector2 position)
        {
            raycastResults.Clear();

            var eventSystem = EventSystem.current;
            if (eventSystem != null)
            {
                eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = position }, raycastResults);

                // Other raycasters than the ones of a Canvas may find something without a GameObject.
                raycastResults.RemoveAll(r => r.gameObject == null);
            }
        }

        // What blocks the whole screen is found at both places. Anything smaller is more likely the hit area of another button.
        static bool IsBehindABlockerOfTheScreen(LHButton button)
        {
            var canvas = button.GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                return false;
            }

            var camera = GetCamera(canvas);
            var screen = camera == null ? new Rect(0, 0, Screen.width, Screen.height) : camera.pixelRect;
            Raycast(Rect.NormalizedToPoint(screen, new Vector2(0.25f, 0.25f)));
            var blockers = raycastResults.Where(IsBlocker).ToArray();
            Raycast(Rect.NormalizedToPoint(screen, new Vector2(0.75f, 0.75f)));
            return blockers.Any(b => raycastResults.Any(r => r.gameObject == b.gameObject) && IsInFront(b, button, canvas));
        }

        // The same order as in the results of a raycast, but also for a button that is not among them.
        static bool IsInFront(RaycastResult blocker, LHButton button, Canvas buttonCanvas)
        {
            var blockerCanvas = blocker.gameObject.GetComponentInParent<Canvas>();
            if (GetDisplay(blockerCanvas) != GetDisplay(buttonCanvas))
            {
                return false;
            }

            var order = GetOrder(blockerCanvas).CompareTo(GetOrder(buttonCanvas));
            if (order != 0 || blockerCanvas.rootCanvas != buttonCanvas.rootCanvas)
            {
                return 0 <= order;
            }

            var canvasRenderer = button.GetComponentInChildren<CanvasRenderer>();
            return canvasRenderer == null || canvasRenderer.absoluteDepth < blocker.depth;
        }

        // Larger for a Canvas that is in front of the other.
        static (float, int, int, float) GetOrder(Canvas canvas)
        {
            var camera = GetCamera(canvas);
            return camera == null
                ? (float.PositiveInfinity, 0, canvas.sortingOrder, canvas.rootCanvas.renderOrder)
                : (camera.depth, SortingLayer.GetLayerValueFromID(canvas.sortingLayerID), canvas.sortingOrder,
                    -camera.WorldToScreenPoint(canvas.rootCanvas.transform.position).z);
        }

        static int GetDisplay(Canvas canvas)
        {
            var camera = GetCamera(canvas);
            return camera == null ? canvas.rootCanvas.targetDisplay : camera.targetDisplay;
        }

        // As in GraphicRaycaster, which a Canvas does not need to have. Null for a Canvas that is drawn over all cameras.
        static Camera GetCamera(Canvas canvas)
        {
            if (canvas.worldCamera != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                return canvas.worldCamera;
            }

            return canvas.renderMode == RenderMode.WorldSpace ? Camera.main : null;
        }

        // A raycast does not find the part of a button that is cut off. The last item of a list is often cut off by the mask of the list,
        // and a click on the rest selects it for keys and gamepads too.
        static Rect GetVisibleRect(RectTransform rectTransform)
        {
            var rect = rectTransform.rect;
            Transform parent = rectTransform;
            while (parent != null)
            {
                if (parent.GetComponents<UIBehaviour>().Any(x => x is Mask or RectMask2D && x.IsActive()))
                {
                    rect = CutOff(rect, rectTransform, parent);
                }

                // The masks above such a Canvas have no effect on it.
                parent = parent.TryGetComponent<Canvas>(out var nestedCanvas) && nestedCanvas.overrideSorting ? null : parent.parent;
            }

            // Such a Canvas is as large as the screen.
            var canvas = rectTransform.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.rootCanvas.renderMode != RenderMode.WorldSpace)
            {
                rect = CutOff(rect, rectTransform, canvas.rootCanvas.transform);
            }

            return rect;
        }

        // The part of a rect of the button that is inside the mask.
        static Rect CutOff(Rect rect, RectTransform button, Transform mask)
        {
            ((RectTransform)mask).GetWorldCorners(corners);
            for (var i = 0; i < corners.Length; i++)
            {
                corners[i] = button.InverseTransformPoint(corners[i]);
            }

            return Rect.MinMaxRect(
                Mathf.Max(rect.xMin, corners.Min(c => c.x)),
                Mathf.Max(rect.yMin, corners.Min(c => c.y)),
                Mathf.Min(rect.xMax, corners.Max(c => c.x)),
                Mathf.Min(rect.yMax, corners.Max(c => c.y)));
        }
    }
}
