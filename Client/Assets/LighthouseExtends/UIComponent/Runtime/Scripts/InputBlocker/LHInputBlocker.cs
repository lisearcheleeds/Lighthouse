using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouse.Input;
using Lighthouse.Scene.SceneCamera;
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

        // The last block has ended, but blockerObject still covers the screen.
        bool hasToUncover;

        // The ones that cover the screen now. A blocker that is switched off covers nothing.
        internal static IEnumerable<LHInputBlocker> AllBlocking => inputBlockers.Where(x => x.IsBlocked && x.gameObject.activeInHierarchy);

        bool IInputBlocker.IsBlocked => IsBlocked;

        internal bool IsBlocked => 0 < systemBlocks.Count || 0 < blocks.Count;
        internal Canvas Canvas => blockerCanvas;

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

        internal bool IsCoverOfAnEndedBlock(GameObject target)
        {
            return hasToUncover && target.transform.IsChildOf(blockerObject.transform);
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

            hasToUncover = !IsBlocked && isActiveAndEnabled;
            if (hasToUncover)
            {
                return;
            }

            if (IsBlocked)
            {
                blockerCanvas.sortingOrder = 0 < systemBlocks.Count ? systemBlockSortingOrder : blockSortingOrder;
            }

            blockerObject.SetActive(IsBlocked);
        }

        // A raycast finds what is switched on or moved in this frame, for example behind a dialog that has just opened, only in the next frame.
        // So the screen stays covered until here. Otherwise a pointer could still reach what the dialog covers.
        void LateUpdate()
        {
            if (hasToUncover)
            {
                hasToUncover = false;
                blockerObject.SetActive(false);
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
