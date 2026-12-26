using System;
using System.Collections.Generic;
using Lighthouse.Input;
using Lighthouse.Scene.SceneCamera;
using UnityEngine;
using VContainer;

namespace LighthouseExtends.UIComponent.InputBlocker
{
    /// <summary>
    /// Implements IInputBlocker with a full-screen canvas that is shown while at least one block is held.
    /// Blocks on the system layer are drawn with systemBlockSortingOrder and take precedence over the others.
    /// </summary>
    public class LHInputBlocker : MonoBehaviour, IInputBlocker
    {
        [SerializeField] Canvas blockerCanvas;
        [SerializeField] int systemBlockSortingOrder;
        [SerializeField] int blockSortingOrder;
        [SerializeField] GameObject blockerObject;

        // Blocks that are held now, in the order they were taken.
        readonly List<BlockHandle> systemBlocks = new();
        readonly List<BlockHandle> blocks = new();

        [Inject]
        public void Construct(ISceneCameraManager sceneCameraManager)
        {
            blockerCanvas.worldCamera = sceneCameraManager.UICamera.GetCamera();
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

            if (systemBlocks.Count > 0)
            {
                blockerCanvas.sortingOrder = systemBlockSortingOrder;
                blockerObject.gameObject.SetActive(true);
            }
            else if (blocks.Count > 0)
            {
                blockerCanvas.sortingOrder = blockSortingOrder;
                blockerObject.gameObject.SetActive(true);
            }
            else
            {
                blockerObject.gameObject.SetActive(false);
            }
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
