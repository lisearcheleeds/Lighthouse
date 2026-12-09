using UnityEngine;

namespace LighthouseExtends.ScreenWindow
{
    // Clamping rule that always keeps a header-sized square inside the area. Pure function for testing.
    //
    // The header is assumed to be a full-width strip of headerHeight at the top of the window.
    // The overlap of the header and the area stays at least headerHeight x headerHeight:
    // vertically the whole header is inside, horizontally at least headerHeight overlaps.
    // However far the window is moved, a grabbable square always remains.
    public static class ScreenWindowPositionClamp
    {
        // desiredCenter and the result are window centers in layer local space.
        public static Vector2 Clamp(
            Vector2 desiredCenter,
            Vector2 windowSize,
            float headerHeight,
            Rect areaRect)
        {
            var halfWidth = windowSize.x * 0.5f;
            var halfHeight = windowSize.y * 0.5f;

            // Vertical: the header strip is fully inside the area.
            var minY = areaRect.yMin + headerHeight - halfHeight;
            var maxY = areaRect.yMax - halfHeight;

            // Horizontal: the header overlaps the area by at least headerHeight.
            var minX = areaRect.xMin + headerHeight - halfWidth;
            var maxX = areaRect.xMax - headerHeight + halfWidth;

            return new Vector2(
                ClampComponent(desiredCenter.x, minX, maxX),
                ClampComponent(desiredCenter.y, minY, maxY));
        }

        // If the area is smaller than the header square, min and max are swapped.
        // Do not throw; use the midpoint, where the header is most likely grabbable.
        static float ClampComponent(float value, float min, float max)
        {
            if (max < min)
            {
                return (min + max) * 0.5f;
            }

            return Mathf.Clamp(value, min, max);
        }
    }
}
