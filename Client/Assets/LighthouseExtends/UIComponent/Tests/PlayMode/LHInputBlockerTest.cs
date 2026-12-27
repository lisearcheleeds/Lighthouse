using System.Collections;
using System.Reflection;
using Lighthouse.Input;
using LighthouseExtends.UIComponent.InputBlocker;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LighthouseExtends.UIComponent.Tests.PlayMode
{
    public class LHInputBlockerTest
    {
        const int SystemOrder = 200;
        const int DefaultOrder = 100;

        GameObject root;
        GameObject blockerObject;
        Canvas canvas;
        LHInputBlocker component;
        IInputBlocker inputBlocker;

        bool IsBlocked
        {
            get
            {
                if (inputBlocker.IsBlocked)
                {
                    Assert.IsTrue(blockerObject.activeSelf);
                }

                return inputBlocker.IsBlocked;
            }
        }

        [SetUp]
        public void SetUp()
        {
            root = new GameObject(nameof(LHInputBlockerTest), typeof(Canvas));
            canvas = root.GetComponent<Canvas>();
            blockerObject = new GameObject("Blocker");
            blockerObject.transform.SetParent(root.transform);
            blockerObject.SetActive(false);

            component = root.AddComponent<LHInputBlocker>();
            SetField(component, "blockerCanvas", canvas);
            SetField(component, "blockerObject", blockerObject);
            SetField(component, "systemBlockSortingOrder", SystemOrder);
            SetField(component, "blockSortingOrder", DefaultOrder);
            inputBlocker = component;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        [Test]
        public void Block_IsHeldUntilTheHandleIsDisposed([Values] bool isSystemLayer)
        {
            var handle = inputBlocker.Block<OwnerA>(isSystemLayer);
            Assert.IsTrue(IsBlocked);

            handle.Dispose();
            Assert.IsFalse(IsBlocked);
        }

        [Test]
        public void Block_IsHeldUntilUnBlock([Values] bool isSystemLayer)
        {
            inputBlocker.Block<OwnerA>(isSystemLayer);
            Assert.IsTrue(IsBlocked);

            inputBlocker.UnBlock<OwnerA>(isSystemLayer);
            Assert.IsFalse(IsBlocked);
        }

        [Test]
        public void Blocks_AreCounted()
        {
            inputBlocker.Block<OwnerA>();
            inputBlocker.Block<OwnerA>();

            inputBlocker.UnBlock<OwnerA>();
            Assert.IsTrue(IsBlocked);

            inputBlocker.UnBlock<OwnerA>();
            Assert.IsFalse(IsBlocked);
        }

        [Test]
        public void UnBlockAndDispose_OfOneBlock_ReleaseItOnce()
        {
            inputBlocker.Block<OwnerA>();

            using (inputBlocker.Block<OwnerA>())
            {
                inputBlocker.UnBlock<OwnerA>();
            }

            Assert.IsTrue(IsBlocked, "The first block is still held.");
        }

        [Test]
        public void DisposeTwice_ReleasesOnce()
        {
            inputBlocker.Block<OwnerA>();
            var handle = inputBlocker.Block<OwnerA>();

            handle.Dispose();
            handle.Dispose();

            Assert.IsTrue(IsBlocked, "The first block is still held.");
        }

        [Test]
        public void Dispose_ReleasesItsOwnBlock()
        {
            var older = inputBlocker.Block<OwnerA>();
            var newer = inputBlocker.Block<OwnerA>();

            older.Dispose();
            older.Dispose();
            Assert.IsTrue(IsBlocked);

            newer.Dispose();
            Assert.IsFalse(IsBlocked);
        }

        [Test]
        public void UnBlock_DoesNotReleaseTheBlocksOfOthers()
        {
            inputBlocker.Block<OwnerA>();

            inputBlocker.UnBlock<OwnerB>();
            inputBlocker.UnBlock<OwnerA>(isSystemLayer: true);

            Assert.IsTrue(IsBlocked);
        }

        [Test]
        public void SystemLayer_IsDrawnAboveTheOthers_WhileItIsHeld()
        {
            inputBlocker.Block<OwnerA>();
            Assert.AreEqual(DefaultOrder, canvas.sortingOrder);

            var system = inputBlocker.Block<OwnerA>(isSystemLayer: true);
            Assert.AreEqual(SystemOrder, canvas.sortingOrder);

            system.Dispose();
            Assert.AreEqual(DefaultOrder, canvas.sortingOrder);
            Assert.IsTrue(IsBlocked);
        }

        [UnityTest]
        public IEnumerator Screen_IsCoveredUntilTheEndOfTheFrameInWhichTheLastBlockEnds()
        {
            inputBlocker.Block<OwnerA>().Dispose();
            Assert.IsTrue(blockerObject.activeSelf);

            yield return null;
            Assert.IsFalse(blockerObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Screen_StaysCovered_WhenTheNextBlockBeginsInTheSameFrame()
        {
            inputBlocker.Block<OwnerA>().Dispose();
            inputBlocker.Block<OwnerB>();

            yield return null;
            Assert.IsTrue(IsBlocked);
        }

        // Such a component has no end of the frame.
        [Test]
        public void Screen_IsUncoveredAtOnce_WhenTheBlockerIsDisabled()
        {
            component.enabled = false;
            inputBlocker.Block<OwnerA>().Dispose();

            Assert.IsFalse(blockerObject.activeSelf);
        }

        [Test]
        public void Release_AfterTheBlockerWasDestroyed_DoesNothing()
        {
            var handle = inputBlocker.Block<OwnerA>();
            inputBlocker.Block<OwnerA>();
            Object.DestroyImmediate(root);

            Assert.DoesNotThrow(() => handle.Dispose());
            Assert.DoesNotThrow(() => inputBlocker.UnBlock<OwnerA>());
        }

        static void SetField(LHInputBlocker target, string name, object value)
        {
            var field = typeof(LHInputBlocker).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            field.SetValue(target, value);
        }

        sealed class OwnerA
        {
        }

        sealed class OwnerB
        {
        }
    }
}
