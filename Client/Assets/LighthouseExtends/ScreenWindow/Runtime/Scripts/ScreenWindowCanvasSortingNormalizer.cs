using System;
using UnityEngine;
using UnityEngine.UI;

namespace LighthouseExtends.ScreenWindow
{
    public static class ScreenWindowCanvasSortingNormalizer
    {
        public static void Normalize(RectTransform windowRoot, ScreenWindowSortingBand sortingBand)
        {
            if (windowRoot == null)
            {
                throw new ArgumentNullException(nameof(windowRoot));
            }

            // Window prefab can contain optional nested Canvas objects; this one-shot structural scan
            // keeps project sorting constraints out of prefab authoring rules.
            var canvases = windowRoot.GetComponentsInChildren<Canvas>(true);
            foreach (var canvas in canvases)
            {
                NormalizeCanvas(windowRoot, canvas, sortingBand);
            }
        }

        static void NormalizeCanvas(RectTransform windowRoot, Canvas canvas, ScreenWindowSortingBand sortingBand)
        {
            if (canvas.overrideSorting && !sortingBand.Contains(canvas.sortingOrder))
            {
                var originalSortingOrder = canvas.sortingOrder;
                var normalizedSortingOrder = sortingBand.Clamp(originalSortingOrder);
                canvas.sortingOrder = normalizedSortingOrder;
                Debug.LogWarning(
                    "[ScreenWindow] Canvas sortingOrder is outside the ScreenWindow band and was clamped. "
                    + $"window={windowRoot.name}, canvas={GetHierarchyPath(canvas.transform)}, "
                    + $"from={originalSortingOrder}, to={normalizedSortingOrder}, "
                    + $"band=[{sortingBand.MinInclusive}, {sortingBand.MaxExclusive})",
                    canvas);
            }

            // The check is validation only. Runtime does not add components because this must be fixed
            // in the prefab asset where nested Canvas raycast behavior is explicit.
            if (canvas.GetComponent<GraphicRaycaster>() == null)
            {
                Debug.LogWarning(
                    "[ScreenWindow] Canvas has no GraphicRaycaster. Graphics under this Canvas cannot be "
                    + "raycast by the normal uGUI path. Add a GraphicRaycaster to the prefab asset. "
                    + $"window={windowRoot.name}, canvas={GetHierarchyPath(canvas.transform)}",
                    canvas);
            }
        }

        static string GetHierarchyPath(Transform transform)
        {
            var path = transform.name;
            for (var current = transform.parent; current != null; current = current.parent)
            {
                path = $"{current.name}/{path}";
            }

            return path;
        }
    }
}
