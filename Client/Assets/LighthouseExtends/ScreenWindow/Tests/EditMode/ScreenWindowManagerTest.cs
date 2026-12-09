using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LighthouseExtends.InputLayer;
using LighthouseExtends.ScreenWindow;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace LighthouseExtends.ScreenWindow.Tests.EditMode
{
    public class ScreenWindowManagerTest
    {
        static readonly ScreenWindowKey KeyA = new ScreenWindowKey("A");
        static readonly ScreenWindowKey KeyB = new ScreenWindowKey("B");

        readonly List<GameObject> createdObjects = new();

        StubEntityFactory entityFactory;
        StubLayer layer;
        StubStateStore stateStore;
        StubInputLayerController inputLayerController;
        InputActionMap actionMap;
        ScreenWindowManager manager;

        [SetUp]
        public void SetUp()
        {
            entityFactory = new StubEntityFactory(createdObjects);
            layer = new StubLayer(CreateRect("Layer", new Vector2(1000f, 600f)));
            stateStore = new StubStateStore();
            inputLayerController = new StubInputLayerController();
            actionMap = new InputActionMap("ScreenWindowTest");
            var closeAction = actionMap.AddAction("Close");
            var pressAction = actionMap.AddAction("Press");

            manager = new ScreenWindowManager(
                entityFactory,
                layer,
                stateStore,
                inputLayerController,
                new ScreenWindowSortingBand(100, 200),
                new ScreenWindowInputSettings(closeAction, new[] { pressAction }));
        }

        [TearDown]
        public void TearDown()
        {
            manager.Dispose();
            actionMap.Dispose();
            foreach (var go in createdObjects)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            createdObjects.Clear();
        }

        GameObject CreateRect(string name, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            ((RectTransform)go.transform).sizeDelta = size;
            createdObjects.Add(go);
            return go;
        }

        [UnityTest]
        public IEnumerator Open_SameKeyAgain_DoesNotCreateAndFocuses() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(new TestData(KeyA));
            await manager.Open(new TestData(KeyB));

            await manager.Open(new TestData(KeyA));

            Assert.AreEqual(2, entityFactory.CreateCount);
            Assert.IsTrue(entityFactory.Windows[KeyA].IsFocused);
            Assert.IsFalse(entityFactory.Windows[KeyB].IsFocused);
            Assert.AreEqual(1, entityFactory.Windows[KeyA].RectTransform.GetSiblingIndex());
        });

        [UnityTest]
        public IEnumerator Open_SameKeyWhileCreating_CreatesOnce() => UniTask.ToCoroutine(async () =>
        {
            var hold = new UniTaskCompletionSource();
            entityFactory.Hold = hold;

            var first = manager.Open(new TestData(KeyA));
            await manager.Open(new TestData(KeyA));

            hold.TrySetResult();
            await first;

            Assert.AreEqual(1, entityFactory.CreateCount);
            Assert.IsTrue(manager.IsOpen(KeyA));
        });

        [UnityTest]
        public IEnumerator Open_WithSavedState_RestoresStateAndPosition() => UniTask.ToCoroutine(async () =>
        {
            var savedState = new TestState { value = 7 };
            stateStore.Values[KeyA.ToPersistenceKey()] = new ScreenWindowPersistentState(new Vector2(5f, 6f), savedState);

            await manager.Open(new TestData(KeyA));

            var window = entityFactory.Windows[KeyA];
            Assert.AreSame(savedState, window.RestoredState);
            Assert.AreEqual(new Vector2(5f, 6f), window.Position);
        });

        [UnityTest]
        public IEnumerator Open_WritesInitialPlacementToStore() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(new TestData(KeyA));

            Assert.IsTrue(stateStore.Values.ContainsKey(KeyA.ToPersistenceKey()));
        });

        [UnityTest]
        public IEnumerator InputLayer_PushedOnFirstOpen_PoppedOnLastClose() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(new TestData(KeyA));
            await manager.Open(new TestData(KeyB));
            Assert.AreEqual(1, inputLayerController.PushCount);

            await manager.Close(KeyA);
            Assert.AreEqual(0, inputLayerController.PopCount);

            await manager.Close(KeyB);
            Assert.AreEqual(1, inputLayerController.PopCount);
        });

        [UnityTest]
        public IEnumerator Close_SavesAndFocusesNextWindow() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(new TestData(KeyA));
            await manager.Open(new TestData(KeyB));
            stateStore.Values.Clear();

            await manager.Close(KeyB);

            Assert.IsTrue(stateStore.Values.ContainsKey(KeyB.ToPersistenceKey()));
            Assert.IsFalse(manager.IsOpen(KeyB));
            Assert.IsTrue(entityFactory.Windows[KeyB].IsDisposed);
            Assert.IsTrue(entityFactory.Windows[KeyA].IsFocused);
        });

        [UnityTest]
        public IEnumerator CloseFocusedWindow_ClosesFrontmostOrReturnsFalse() => UniTask.ToCoroutine(async () =>
        {
            Assert.IsFalse(manager.CloseFocusedWindow());

            await manager.Open(new TestData(KeyA));
            await manager.Open(new TestData(KeyB));

            Assert.IsTrue(manager.CloseFocusedWindow());
            Assert.IsFalse(manager.IsOpen(KeyB));
            Assert.IsTrue(manager.IsOpen(KeyA));
        });

        [UnityTest]
        public IEnumerator CaptureAll_SavesEveryOpenWindow() => UniTask.ToCoroutine(async () =>
        {
            await manager.Open(new TestData(KeyA));
            await manager.Open(new TestData(KeyB));
            stateStore.Values.Clear();

            manager.CaptureAll();

            Assert.AreEqual(2, stateStore.Values.Count);
        });

        // ---- stubs ----

        [Serializable]
        sealed class TestState : IScreenWindowState
        {
            public int value;
        }

        sealed class TestData : IScreenWindowData
        {
            public TestData(ScreenWindowKey key)
            {
                Key = key;
            }

            public ScreenWindowKey Key { get; }
        }

        sealed class StubWindow : IScreenWindow
        {
            public StubWindow(GameObject gameObject)
            {
                RectTransform = (RectTransform)gameObject.transform;
            }

            public RectTransform RectTransform { get; }
            public ScreenWindowHeader Header => null;
            public Vector2 Position => RectTransform.anchoredPosition;
            public bool IsFocused { get; private set; }
            public bool IsDisposed { get; private set; }
            public IScreenWindowState RestoredState { get; private set; }

            public void SetParent(Transform parentTransform) => RectTransform.SetParent(parentTransform, false);

            public void Bind(ScreenWindowKey key, RectTransform layerArea, Action<ScreenWindowKey> closeRequested, Action<ScreenWindowKey> positionChanged)
            {
            }

            public UniTask OnInitialize() => UniTask.CompletedTask;
            public IScreenWindowState CaptureState() => RestoredState;
            public void RestoreState(IScreenWindowState state) => RestoredState = state;
            public void SetPosition(Vector2 layerLocalPosition) => RectTransform.anchoredPosition = layerLocalPosition;
            public void SetFocused(bool isFocused) => IsFocused = isFocused;
            public void ResetInAnimation() { }
            public UniTask PlayInAnimation() => UniTask.CompletedTask;
            public void EndInAnimation() { }
            public void ResetOutAnimation() { }
            public UniTask PlayOutAnimation() => UniTask.CompletedTask;
            public void EndOutAnimation() { }
            public void Dispose() => IsDisposed = true;
        }

        sealed class StubEntityFactory : IScreenWindowEntityFactory
        {
            readonly List<GameObject> createdObjects;

            public StubEntityFactory(List<GameObject> createdObjects)
            {
                this.createdObjects = createdObjects;
            }

            public int CreateCount { get; private set; }
            public UniTaskCompletionSource Hold { get; set; }
            public Dictionary<ScreenWindowKey, StubWindow> Windows { get; } = new();

            public async UniTask<ScreenWindowEntity> CreateAsync(IScreenWindowData data, CancellationToken ct)
            {
                CreateCount++;
                if (Hold != null)
                {
                    await Hold.Task;
                }

                var go = new GameObject(data.Key.ToPersistenceKey(), typeof(RectTransform));
                ((RectTransform)go.transform).sizeDelta = new Vector2(200f, 100f);
                createdObjects.Add(go);
                var window = new StubWindow(go);
                Windows[data.Key] = window;
                return new ScreenWindowEntity(window, data);
            }
        }

        sealed class StubLayer : IScreenWindowLayer
        {
            public StubLayer(GameObject gameObject)
            {
                Area = (RectTransform)gameObject.transform;
            }

            public RectTransform Area { get; }

            public void AddChild(IScreenWindow screenWindow) => screenWindow.SetParent(Area);
        }

        sealed class StubStateStore : IScreenWindowStateStore
        {
            public Dictionary<string, ScreenWindowPersistentState> Values { get; } = new();

            public bool TryGet(string persistenceKey, out ScreenWindowPersistentState state) => Values.TryGetValue(persistenceKey, out state);

            public void Save(string persistenceKey, ScreenWindowPersistentState state) => Values[persistenceKey] = state;
        }

        sealed class StubInputLayerController : IInputLayerController
        {
            public int PushCount { get; private set; }
            public int PopCount { get; private set; }

            public void PushLayer(IInputLayer layer, InputActionMap actionMap) => PushCount++;
            public void PopLayer() => PopCount++;
            public void PopLayer(IInputLayer target) => PopCount++;
            public void Dispose() { }
        }
    }
}
