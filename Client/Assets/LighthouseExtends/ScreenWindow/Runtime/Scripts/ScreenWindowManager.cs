using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LighthouseExtends.InputLayer;
using UnityEngine;
using UnityEngine.EventSystems;
using VContainer;

namespace LighthouseExtends.ScreenWindow
{
    // Handles open/close, focus, front-to-back order, the InputLayer and write-through to the store.
    //
    // Unlike ScreenStack there is no command queue; a per-key in-flight guard
    // prevents re-entrant Open (double creation from repeated clicks).
    public sealed class ScreenWindowManager : IScreenWindowManager, IDisposable
    {
        readonly IScreenWindowEntityFactory entityFactory;
        readonly IScreenWindowLayer layer;
        readonly IScreenWindowStateStore stateStore;
        readonly IInputLayerController inputLayerController;
        readonly ScreenWindowSortingBand sortingBand;
        readonly ScreenWindowInputSettings inputSettings;

        // Order = front-to-back. The last entry is frontmost (focused).
        readonly List<ScreenWindowEntity> entries = new();
        readonly HashSet<ScreenWindowKey> inFlightKeys = new();
        readonly Dictionary<Transform, ScreenWindowKey> keysByRoot = new();
        readonly List<RaycastResult> raycastResultsBuffer = new();
        readonly CancellationTokenSource disposeCancellationTokenSource = new();

        ScreenWindowInputLayer inputLayer;
        PointerEventData pointerEventData;
        int openSequence;

        [Inject]
        public ScreenWindowManager(
            IScreenWindowEntityFactory entityFactory,
            IScreenWindowLayer layer,
            IScreenWindowStateStore stateStore,
            IInputLayerController inputLayerController,
            ScreenWindowSortingBand sortingBand,
            ScreenWindowInputSettings inputSettings)
        {
            this.entityFactory = entityFactory ?? throw new ArgumentNullException(nameof(entityFactory));
            this.layer = layer ?? throw new ArgumentNullException(nameof(layer));
            this.stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
            this.inputLayerController =
                inputLayerController ?? throw new ArgumentNullException(nameof(inputLayerController));
            this.sortingBand = sortingBand;
            this.inputSettings = inputSettings ?? throw new ArgumentNullException(nameof(inputSettings));
        }

        public async UniTask Open(IScreenWindowData screenWindowData)
        {
            if (screenWindowData == null)
            {
                throw new ArgumentNullException(nameof(screenWindowData));
            }

            var key = screenWindowData.Key;
            if (TryFindEntry(key, out _))
            {
                // One window per key. A second Open only focuses.
                Focus(key);
                return;
            }

            if (inFlightKeys.Contains(key))
            {
                // Being created. It becomes frontmost when done, so do nothing.
                return;
            }

            inFlightKeys.Add(key);
            ScreenWindowEntity entity;
            try
            {
                entity = await entityFactory.CreateAsync(
                    screenWindowData,
                    disposeCancellationTokenSource.Token);
            }
            finally
            {
                inFlightKeys.Remove(key);
            }

            var window = entity.ScreenWindow;
            layer.AddChild(window);
            ScreenWindowCanvasSortingNormalizer.Normalize(window.RectTransform, sortingBand);
            window.Bind(key, layer.Area, OnCloseRequested, OnWindowPositionChanged);
            await window.OnInitialize();

            // Order: Setup (in the entity factory) -> RestoreState -> clamped position -> frontmost.
            var position = ResolveInitialPosition(key, window);
            window.SetPosition(position);

            entries.Add(entity);
            keysByRoot[window.RectTransform] = key;
            if (entries.Count == 1)
            {
                PushInputLayer();
            }

            FocusInternal(entries.Count - 1);

            window.ResetInAnimation();
            await window.PlayInAnimation();
            window.EndInAnimation();

            // Save the initial placement too (write-through), so every save path has the position.
            SaveToStore(entity);
        }

        public async UniTask Close(ScreenWindowKey key)
        {
            if (!TryFindEntry(key, out var index))
            {
                return;
            }

            var entity = entries[index];
            var window = entity.ScreenWindow;
            SaveToStore(entity);

            window.ResetOutAnimation();
            await window.PlayOutAnimation();
            window.EndOutAnimation();

            entries.RemoveAt(index);
            keysByRoot.Remove(window.RectTransform);
            window.Dispose();

            if (entries.Count == 0)
            {
                PopInputLayer();
                return;
            }

            // Focus moves to the next frontmost window.
            FocusInternal(entries.Count - 1);
        }

        public void Focus(ScreenWindowKey key)
        {
            if (!TryFindEntry(key, out var index))
            {
                return;
            }

            if (index == entries.Count - 1)
            {
                return;
            }

            var entity = entries[index];
            entries.RemoveAt(index);
            entries.Add(entity);
            FocusInternal(entries.Count - 1);
        }

        public bool IsOpen(ScreenWindowKey key)
        {
            return TryFindEntry(key, out _);
        }

        public void CaptureAll()
        {
            foreach (var entity in entries)
            {
                SaveToStore(entity);
            }
        }

        public bool CloseFocusedWindow()
        {
            if (entries.Count == 0)
            {
                return false;
            }

            var focusedKey = entries[entries.Count - 1].ScreenWindowData.Key;
            Close(focusedKey).Forget();
            return true;
        }

        public void FocusAtScreenPosition(Vector2 screenPosition)
        {
            if (entries.Count == 0 || EventSystem.current == null)
            {
                return;
            }

            pointerEventData ??= new PointerEventData(EventSystem.current);
            pointerEventData.position = screenPosition;
            raycastResultsBuffer.Clear();
            EventSystem.current.RaycastAll(pointerEventData, raycastResultsBuffer);
            if (raycastResultsBuffer.Count == 0)
            {
                return;
            }

            // Focus the window whose root is an ancestor of the frontmost hit.
            // Walk the transforms and match registered roots instead of GetComponentInParent.
            for (var current = raycastResultsBuffer[0].gameObject.transform;
                 current != null;
                 current = current.parent)
            {
                if (keysByRoot.TryGetValue(current, out var key))
                {
                    Focus(key);
                    return;
                }
            }
        }

        public void Dispose()
        {
            disposeCancellationTokenSource.Cancel();
            disposeCancellationTokenSource.Dispose();

            foreach (var entity in entries)
            {
                entity.ScreenWindow.Dispose();
            }

            entries.Clear();
            keysByRoot.Clear();
            PopInputLayer();
        }

        void FocusInternal(int focusedIndex)
        {
            for (var index = 0; index < entries.Count; index++)
            {
                entries[index].ScreenWindow.SetFocused(index == focusedIndex);
            }

            entries[focusedIndex].ScreenWindow.RectTransform.SetAsLastSibling();
        }

        Vector2 ResolveInitialPosition(ScreenWindowKey key, IScreenWindow window)
        {
            if (stateStore.TryGet(key.ToPersistenceKey(), out var persistentState))
            {
                if (persistentState.State != null)
                {
                    window.RestoreState(persistentState.State);
                }

                return persistentState.Position;
            }

            // Without a saved position, offset each new window slightly from the center.
            var offset = new Vector2(24f, -24f) * (openSequence % 8);
            openSequence++;
            return offset;
        }

        void SaveToStore(ScreenWindowEntity entity)
        {
            var window = entity.ScreenWindow;
            stateStore.Save(
                entity.ScreenWindowData.Key.ToPersistenceKey(),
                new ScreenWindowPersistentState(window.Position, window.CaptureState()));
        }

        void OnCloseRequested(ScreenWindowKey key)
        {
            Close(key).Forget();
        }

        void OnWindowPositionChanged(ScreenWindowKey key)
        {
            if (!TryFindEntry(key, out var index))
            {
                return;
            }

            SaveToStore(entries[index]);
        }

        void PushInputLayer()
        {
            inputLayer ??= new ScreenWindowInputLayer(inputSettings, this);
            inputLayerController.PushLayer(inputLayer, inputSettings.ActionMap);
        }

        void PopInputLayer()
        {
            if (inputLayer == null)
            {
                return;
            }

            inputLayerController.PopLayer(inputLayer);
        }

        bool TryFindEntry(ScreenWindowKey key, out int index)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].ScreenWindowData.Key.Equals(key))
                {
                    index = i;
                    return true;
                }
            }

            index = -1;
            return false;
        }
    }
}
