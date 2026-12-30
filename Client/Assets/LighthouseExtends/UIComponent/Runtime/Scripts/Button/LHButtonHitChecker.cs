using System.Collections.Generic;
using LighthouseExtends.UIComponent.InputBlocker;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LighthouseExtends.UIComponent.Button
{
    /// <summary>
    /// Raycasts at a button, for input that has no pointer: keys, gamepads and the back button of a device.
    /// </summary>
    public static class LHButtonHitChecker
    {
        static readonly List<RaycastResult> raycastResults = new();

        /// <summary>
        /// True when a pointer at the center of the button can press it now: it is interactable, and nothing covers it there.
        /// </summary>
        public static bool IsHittable(LHButton button)
        {
            if (!button.IsInteractable() || LHInputBlocker.IsBlocking(button))
            {
                return false;
            }

            var raycaster = button.GetComponentInParent<GraphicRaycaster>();
            if (raycaster == null)
            {
                return false;
            }

            // Not the pivot: it can be on the edge of the button, where a raycast does not find it.
            var rectTransform = (RectTransform)button.transform;
            var center = rectTransform.TransformPoint(rectTransform.rect.center);
            var eventData = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(raycaster.eventCamera, center),
            };

            raycastResults.Clear();
            EventSystem.current.RaycastAll(eventData, raycastResults);
            return 0 < raycastResults.Count && raycastResults[0].gameObject.transform.IsChildOf(button.transform);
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
    }
}
