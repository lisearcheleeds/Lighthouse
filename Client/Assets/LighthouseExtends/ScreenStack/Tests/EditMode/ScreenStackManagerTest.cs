using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer.Unity;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    public class ScreenStackManagerTest
    {
        static readonly SceneHistoryEntryId VisitA = new SceneHistoryEntryId(1);

        IScreenStackManager CreateManager(out StubScreenStackEntityFactory factory)
        {
            factory = new StubScreenStackEntityFactory();
            var screenStackManager = new ScreenStackManager();
            screenStackManager.Construct(
                new StubScreenStackCanvasController(),
                factory,
                new StubScreenStackBackgroundInputBlocker(),
                new StubInputBlocker(),
                new StubSceneHistory());
            return screenStackManager;
        }

        // ---- open / close ----

        [UnityTest]
        public IEnumerator Open_SingleScreen_CallsOnInitializeAndOnEnter() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out var factory);
            var data = new TestScreenStackData();

            await manager.Open(data);

            Assert.AreEqual(1, factory.Created.Count);
            var screen = factory.Created[0].Screen;
            Assert.AreEqual(1, screen.OnInitializeCallCount);
            Assert.AreEqual(1, screen.OnEnterCallCount);
            Assert.IsFalse(screen.LastOnEnterIsResume);
        });

        [UnityTest]
        public IEnumerator Open_SecondScreen_PreviousReceivesOnLeave() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out var factory);

            await manager.Open(new TestScreenStackData());
            await manager.Open(new TestScreenStackData());

            var first = factory.Created[0].Screen;
            Assert.AreEqual(1, first.OnLeaveCallCount);
        });

        [UnityTest]
        public IEnumerator Close_AfterTwoOpens_TopScreenDisposedAndPreviousResumes() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out var factory);

            await manager.Open(new TestScreenStackData());
            await manager.Open(new TestScreenStackData());
            await manager.Close();

            var first = factory.Created[0].Screen;
            var second = factory.Created[1].Screen;

            Assert.AreEqual(1, second.DisposeCallCount);
            Assert.AreEqual(2, first.OnEnterCallCount); // initial + resume
            Assert.IsTrue(first.LastOnEnterIsResume);
        });

        [UnityTest]
        public IEnumerator Close_EmptyStack_DoesNotThrow() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out _);
            await manager.Close();
        });

        [UnityTest]
        public IEnumerator ClearAll_AfterTwoOpens_AllScreensDisposed() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out var factory);

            await manager.Open(new TestScreenStackData());
            await manager.Open(new TestScreenStackData());
            await manager.ClearAll();

            foreach (var (_, screen) in factory.Created)
            {
                Assert.AreEqual(1, screen.DisposeCallCount);
            }
        });

        // ---- overlay open ----

        [UnityTest]
        public IEnumerator Open_OverlayScreen_PreviousDoesNotPlayOutAnimation() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out var factory);

            await manager.Open(new TestScreenStackData());
            await manager.Open(new TestScreenStackData { IsOverlayOpen = true });

            var first = factory.Created[0].Screen;
            Assert.AreEqual(0, first.PlayOutAnimationCallCount);
            Assert.AreEqual(1, first.OnLeaveCallCount);
        });

        // ---- suspend / resume ----

        [UnityTest]
        public IEnumerator SuspendAndResume_RecreatesEntitiesForSavedData() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out var factory);
            var data = new TestScreenStackData();

            await manager.Enqueue(data);
            await manager.Suspend(VisitA);
            Assert.AreEqual(0, factory.Created.Count);

            await manager.Resume(VisitA, false);
            Assert.AreEqual(1, factory.Created.Count);
        });

        [UnityTest]
        public IEnumerator ClearAll_AfterSuspend_SuspendedDataIsAlsoCleared() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateManager(out var factory);

            await manager.Enqueue(new TestScreenStackData());
            await manager.Suspend(VisitA);
            await manager.ClearAll();
            await manager.Resume(VisitA, false);

            Assert.AreEqual(0, factory.Created.Count);
        });

        [UnityTest]
        public IEnumerator Resume_SameSceneVisitedTwice_RestoresEachVisit() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateInspectableManager(out var factory, out _, out _);
            var firstVisitA = new SceneHistoryEntryId(1);
            var firstVisitB = new SceneHistoryEntryId(2);
            var secondVisitA = new SceneHistoryEntryId(3);
            var secondVisitB = new SceneHistoryEntryId(4);
            var firstA = new TestScreenStackData();
            var firstB = new TestScreenStackData();
            var secondA = new TestScreenStackData();
            var secondB = new TestScreenStackData();

            // A -> B -> A -> B -> (next scene)
            await manager.Enqueue(firstA);
            await manager.Suspend(firstVisitA);
            await manager.Enqueue(firstB);
            await manager.Suspend(firstVisitB);
            await manager.Enqueue(secondA);
            await manager.Suspend(secondVisitA);
            await manager.Enqueue(secondB);
            await manager.Suspend(secondVisitB);

            // Back four times: every visit gets its own stack back, including the older visits of the same scene.
            await manager.Resume(secondVisitB, false);
            Assert.AreSame(secondB, factory.Created[^1].Data);

            await manager.ClearCurrentAll();
            await manager.Resume(secondVisitA, false);
            Assert.AreSame(secondA, factory.Created[^1].Data);

            await manager.ClearCurrentAll();
            await manager.Resume(firstVisitB, false);
            Assert.AreSame(firstB, factory.Created[^1].Data);

            await manager.ClearCurrentAll();
            await manager.Resume(firstVisitA, false);
            Assert.AreSame(firstA, factory.Created[^1].Data);
        });

        [UnityTest]
        public IEnumerator HistoryEntriesRemoved_DiscardsTheirSaves() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateInspectableManager(out var factory, out var inspectable, out _);
            var removedVisit = new SceneHistoryEntryId(1);
            var keptVisit = new SceneHistoryEntryId(2);
            var keptData = new TestScreenStackData();

            await manager.Enqueue(new TestScreenStackData());
            await manager.Suspend(removedVisit);
            await manager.Enqueue(keptData);
            await manager.Suspend(keptVisit);

            ((ISceneHistoryObserver)inspectable).OnHistoryEntriesRemoved(new[] { removedVisit });

            Assert.AreEqual(1, inspectable.SuspendedCount);

            await manager.Resume(removedVisit, false);
            Assert.AreEqual(0, factory.Created.Count);

            await manager.Resume(keptVisit, false);
            Assert.AreSame(keptData, factory.Created[^1].Data);
        });

        [UnityTest]
        public IEnumerator ForwardCycle_SavesDoNotOutliveTheHistory() => UniTask.ToCoroutine(async () =>
        {
            var manager = CreateInspectableManager(out _, out var inspectable, out _);
            var visits = new List<SceneHistoryEntryId>();

            for (var i = 0; i < 10; i++)
            {
                var visit = new SceneHistoryEntryId(i + 1);
                visits.Add(visit);
                await manager.Enqueue(new TestScreenStackData());
                await manager.Suspend(visit);
            }

            // The history owner trims everything but the newest visit.
            ((ISceneHistoryObserver)inspectable).OnHistoryEntriesRemoved(visits.GetRange(0, 9));

            Assert.AreEqual(1, inspectable.SuspendedCount);
        });

        [Test]
        public void Initialize_RegistersAsHistoryObserver_DisposeUnregisters()
        {
            CreateInspectableManager(out _, out var inspectable, out var sceneHistory);

            ((IInitializable)inspectable).Initialize();
            CollectionAssert.Contains(sceneHistory.Observers, inspectable);

            ((IDisposable)inspectable).Dispose();
            CollectionAssert.IsEmpty(sceneHistory.Observers);
        }

        IScreenStackManager CreateInspectableManager(
            out StubScreenStackEntityFactory factory,
            out InspectableScreenStackManager inspectable,
            out StubSceneHistory sceneHistory)
        {
            factory = new StubScreenStackEntityFactory();
            var screenStackManager = new InspectableScreenStackManager();
            inspectable = screenStackManager;
            screenStackManager.Construct(
                new StubScreenStackCanvasController(),
                factory,
                new StubScreenStackBackgroundInputBlocker(),
                new StubInputBlocker(),
                sceneHistory = new StubSceneHistory());
            return screenStackManager;
        }

        // ---- stubs ----

        class InspectableScreenStackManager : ScreenStackManager
        {
            public int SuspendedCount => SuspendedScreenStackDataMap.Count;
        }

        class StubSceneHistory : ISceneHistory
        {
            public List<ISceneHistoryObserver> Observers { get; } = new();

            public void AddObserver(ISceneHistoryObserver observer) => Observers.Add(observer);
            public void RemoveObserver(ISceneHistoryObserver observer) => Observers.Remove(observer);
        }

        class TestScreenStackData : IScreenStackData
        {
            public bool IsSystem { get; set; }
            public bool IsOverlayOpen { get; set; }
        }

        class StubScreenStack : IScreenStack
        {
            public int OnInitializeCallCount;
            public int OnEnterCallCount;
            public int OnLeaveCallCount;
            public int DisposeCallCount;
            public int PlayOutAnimationCallCount;
            public bool LastOnEnterIsResume;

            public void SetParent(Transform t) { }
            public UniTask OnInitialize() { OnInitializeCallCount++; return UniTask.CompletedTask; }
            public UniTask OnEnter(bool isResume) { OnEnterCallCount++; LastOnEnterIsResume = isResume; return UniTask.CompletedTask; }
            public UniTask OnLeave() { OnLeaveCallCount++; return UniTask.CompletedTask; }
            public void ResetInAnimation() { }
            public UniTask PlayInAnimation() => UniTask.CompletedTask;
            public void EndInAnimation() { }
            public void ResetOutAnimation() { }
            public UniTask PlayOutAnimation() { PlayOutAnimationCallCount++; return UniTask.CompletedTask; }
            public void EndOutAnimation() { }
            public void Dispose() { DisposeCallCount++; }
        }

        class StubScreenStackEntityFactory : IScreenStackEntityFactory
        {
            public List<(IScreenStackData Data, StubScreenStack Screen)> Created = new();

            public UniTask<ScreenStackEntity> CreateAsync(IScreenStackData data, CancellationToken ct)
            {
                var screen = new StubScreenStack();
                Created.Add((data, screen));
                return UniTask.FromResult(new ScreenStackEntity(screen, data));
            }
        }

        class StubScreenStackCanvasController : IScreenStackCanvasController
        {
            public void AddChild(IScreenStack s, bool isSystem) { }
            public void AddChild(IScreenStackBackgroundInputBlocker b, bool isSystem) { }
        }

        class StubScreenStackBackgroundInputBlocker : IScreenStackBackgroundInputBlocker
        {
            public void Setup() { }
            public void SetParent(Transform t) { }
            public void BlockScreenStackBackground(bool isSystem) { }
            public void UnBlock() { }
        }

        class StubInputBlocker : IInputBlocker
        {
            public IDisposable Block<T>(bool isSystemLayer = false) => new NullDisposable();
            public void UnBlock<T>(bool isSystemLayer = false) { }

            class NullDisposable : IDisposable
            {
                public void Dispose() { }
            }
        }
    }
}
