using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouse.Input;
using Lighthouse.Scene.SceneCamera;
using LighthouseExtends.UIComponent.Button;
using UnityEngine;
using VContainer;

namespace LighthouseExtends.UIComponent.InputBlocker
{
    /// <summary>
    /// Implements IInputBlocker with a full-screen canvas that is shown while at least one block is held.
    /// It covers the screen for pointers. An LHButton behind it cannot be pressed with a key or a gamepad either.
    /// Blocks on the system layer are drawn with systemBlockSortingOrder and take precedence over the others.
    /// </summary>
    public class LHInputBlocker : MonoBehaviour, IInputBlocker
    {
        static readonly List<LHInputBlocker> inputBlockers = new();

        [SerializeField] Canvas blockerCanvas;
        [SerializeField] int systemBlockSortingOrder;
        [SerializeField] int blockSortingOrder;
        [SerializeField] GameObject blockerObject;

        // Blocks that are held now, in the order they were taken.
        readonly List<BlockHandle> systemBlocks = new();
        readonly List<BlockHandle> blocks = new();

        bool IInputBlocker.IsBlocked => IsBlocked;

        bool IsBlocked => 0 < systemBlocks.Count || 0 < blocks.Count;

        [Inject]
        public void Construct(ISceneCameraManager sceneCameraManager)
        {
            blockerCanvas.worldCamera = sceneCameraManager.UICamera.GetCamera();
        }

        void Awake()
        {
            inputBlockers.Add(this);
        }

        void OnDestroy()
        {
            inputBlockers.Remove(this);
        }

        /// <summary>
        /// A key presses the selected button without a raycast, so the cover does not stop it. A raycast does not find the cover
        /// in the frame in which the block begins either. Buttons in front of the cover or in it, like the ones of system dialogs, still work.
        /// </summary>
        internal static bool IsBlocking(LHButton button)
        {
            var canvas = button.GetComponentInParent<Canvas>();
            return canvas != null
                && inputBlockers.Any(x => x.blockerObject.activeInHierarchy
                    && !button.transform.IsChildOf(x.blockerObject.transform)
                    && 0 <= GetOrder(x.blockerCanvas).CompareTo(GetOrder(canvas)));
        }

        // Lighthouse shows all these Canvases with the UI camera, so their order inside one camera is enough.
        static (int, int) GetOrder(Canvas canvas)
        {
            return (SortingLayer.GetLayerValueFromID(canvas.sortingLayerID), canvas.sortingOrder);
        }

        IDisposable IInputBlocker.Block<T>(bool isSystemLayer)
        {
            var handle = new BlockHandle(this, typeof(T), isSystemLayer);
            GetBlocks(isSystemLayer).Add(handle);
            UpdateBlock();
            return handle;
        }

        void IInputBlocker.UnBlock<T>(bool isSystemLayer)
        {
            var handle = GetBlocks(isSystemLayer).FindLast(x => x.OwnerType == typeof(T));
            if (handle != null)
            {
                Release(handle);
            }
        }

        List<BlockHandle> GetBlocks(bool isSystemLayer)
        {
            return isSystemLayer ? systemBlocks : blocks;
        }

        void Release(BlockHandle handle)
        {
            // Nothing to do when the handle was released before, by Dispose or by UnBlock.
            if (GetBlocks(handle.IsSystemLayer).Remove(handle))
            {
                UpdateBlock();
            }
        }

        void UpdateBlock()
        {
            // Cleanup code (finally blocks) may release a block after this blocker was destroyed at the end of the application.
            // There is nothing left to show or hide then.
            if (this == null)
            {
                return;
            }

            if (IsBlocked)
            {
                blockerCanvas.sortingOrder = 0 < systemBlocks.Count ? systemBlockSortingOrder : blockSortingOrder;
            }

            blockerObject.SetActive(IsBlocked);
        }

        sealed class BlockHandle : IDisposable
        {
            readonly LHInputBlocker inputBlocker;

            public Type OwnerType { get; }
            public bool IsSystemLayer { get; }

            public BlockHandle(LHInputBlocker inputBlocker, Type ownerType, bool isSystemLayer)
            {
                this.inputBlocker = inputBlocker;
                OwnerType = ownerType;
                IsSystemLayer = isSystemLayer;
            }

            public void Dispose()
            {
                inputBlocker.Release(this);
            }
        }
    }
}
