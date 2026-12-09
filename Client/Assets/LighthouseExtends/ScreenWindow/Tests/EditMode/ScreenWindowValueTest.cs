using System;
using LighthouseExtends.ScreenWindow;
using NUnit.Framework;
using UnityEngine;

namespace LighthouseExtends.ScreenWindow.Tests.EditMode
{
    public class ScreenWindowValueTest
    {
        // ---- ScreenWindowKey ----

        [Test]
        public void Key_EmptyGroup_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ScreenWindowKey(""));
            Assert.Throws<ArgumentException>(() => new ScreenWindowKey(null));
        }

        [Test]
        public void Key_PersistenceKey_IncludesTargetOnlyWhenSet()
        {
            Assert.AreEqual("List", new ScreenWindowKey("List").ToPersistenceKey());
            Assert.AreEqual("Detail#42", new ScreenWindowKey("Detail", "42").ToPersistenceKey());
        }

        [Test]
        public void Key_Equality_UsesGroupAndTarget()
        {
            Assert.AreEqual(new ScreenWindowKey("A", "1"), new ScreenWindowKey("A", "1"));
            Assert.AreNotEqual(new ScreenWindowKey("A", "1"), new ScreenWindowKey("A", "2"));
            Assert.AreNotEqual(new ScreenWindowKey("A"), new ScreenWindowKey("B"));
        }

        [Test]
        public void Key_FromType_UsesTypeName()
        {
            Assert.AreEqual(nameof(ScreenWindowBase), ScreenWindowKey.FromType<ScreenWindowBase>().Group);
        }

        // ---- ScreenWindowSortingBand ----

        [Test]
        public void SortingBand_EmptyRange_Throws()
        {
            Assert.Throws<ArgumentException>(() => new ScreenWindowSortingBand(10, 10));
            Assert.Throws<ArgumentException>(() => new ScreenWindowSortingBand(10, 5));
        }

        [Test]
        public void SortingBand_ClampAndContains()
        {
            var band = new ScreenWindowSortingBand(100, 200);

            Assert.AreEqual(100, band.Clamp(50));
            Assert.AreEqual(150, band.Clamp(150));
            Assert.AreEqual(199, band.Clamp(200));
            Assert.IsTrue(band.Contains(100));
            Assert.IsFalse(band.Contains(200));
        }

        // ---- ScreenWindowPositionClamp ----

        static readonly Rect Area = new Rect(-500f, -300f, 1000f, 600f);
        static readonly Vector2 WindowSize = new Vector2(400f, 300f);
        const float HeaderHeight = 40f;

        [Test]
        public void Clamp_InsideArea_Unchanged()
        {
            var position = new Vector2(10f, -20f);
            Assert.AreEqual(position, ScreenWindowPositionClamp.Clamp(position, WindowSize, HeaderHeight, Area));
        }

        [Test]
        public void Clamp_FarOutside_KeepsHeaderSquareInside()
        {
            var clamped = ScreenWindowPositionClamp.Clamp(new Vector2(10000f, -10000f), WindowSize, HeaderHeight, Area);

            var headerLeft = clamped.x - WindowSize.x * 0.5f;
            var headerTop = clamped.y + WindowSize.y * 0.5f;
            var headerBottom = headerTop - HeaderHeight;

            // Horizontal overlap of the header strip with the area is at least HeaderHeight.
            Assert.That(Area.xMax - headerLeft, Is.GreaterThanOrEqualTo(HeaderHeight - 0.001f));
            // The header strip is fully inside vertically.
            Assert.That(headerBottom, Is.GreaterThanOrEqualTo(Area.yMin - 0.001f));
            Assert.That(headerTop, Is.LessThanOrEqualTo(Area.yMax + 0.001f));
        }

        [Test]
        public void Clamp_AboveArea_HeaderStaysInside()
        {
            var clamped = ScreenWindowPositionClamp.Clamp(new Vector2(0f, 10000f), WindowSize, HeaderHeight, Area);

            Assert.AreEqual(Area.yMax, clamped.y + WindowSize.y * 0.5f, 0.001f);
        }

        [Test]
        public void Clamp_AreaSmallerThanHeaderSquare_UsesMidpointWithoutThrowing()
        {
            var tinyArea = new Rect(0f, 0f, 10f, 10f);

            var clamped = ScreenWindowPositionClamp.Clamp(new Vector2(500f, 500f), WindowSize, HeaderHeight, tinyArea);

            var minY = tinyArea.yMin + HeaderHeight - WindowSize.y * 0.5f;
            var maxY = tinyArea.yMax - WindowSize.y * 0.5f;
            Assert.AreEqual((minY + maxY) * 0.5f, clamped.y, 0.001f);
        }

        // ---- ScreenWindowDragTracker ----

        [Test]
        public void DragTracker_KeepsGrabOffset()
        {
            var tracker = new ScreenWindowDragTracker();
            tracker.Begin(new Vector2(100f, 100f), new Vector2(110f, 120f));

            Assert.AreEqual(new Vector2(190f, 180f), tracker.Move(new Vector2(200f, 200f)));
        }
    }
}
