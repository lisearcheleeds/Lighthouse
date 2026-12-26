using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.Addressable.Tests.PlayMode
{
    public class AssetScopeLoadTest : AssetTestBase
    {
        public enum LoadKind
        {
            Address,
            Addresses,
            IfExists,
            Label,
            Parallel
        }

        // Loads the texture in one of the ways that a scope offers.
        UniTask Load(LoadKind kind, CancellationToken ct = default)
        {
            switch (kind)
            {
                case LoadKind.Address:
                    return Scope.LoadAsync<Texture2D>("texture", ct);
                case LoadKind.Addresses:
                    return Scope.LoadAsync<Texture2D>(new[] { "texture" }, ct);
                case LoadKind.IfExists:
                    return Scope.LoadIfExistsAsync<Texture2D>("texture", ct);
                case LoadKind.Label:
                    return Scope.LoadByLabelAsync<Texture2D>("label", ct);
                default:
                    var data = new ParallelLoadData();
                    data.Add<Texture2D>("texture");
                    return Scope.TryLoadAsync(data, ct);
            }
        }

        [UnityTest]
        public IEnumerator Load_KeepsTheAssetUntilTheScopeIsDisposed([Values] LoadKind kind) => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture", "label");
            var load = Load(kind);
            Complete(texture);
            Assert.That(await GetException(load), Is.Null);
            Assert.That(ReleasedAssets, Is.Empty);

            Scope.Dispose();
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
        });

        [UnityTest]
        public IEnumerator Load_ThatIsCanceled_ThrowsAndReleasesTheAsset([Values] LoadKind kind) => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture", "label");
            using var cancellation = new CancellationTokenSource();
            var load = Load(kind, cancellation.Token);
            cancellation.Cancel();
            Assert.That(await GetException(load), Is.TypeOf<OperationCanceledException>());

            // Addressables goes on, and releases the asset afterwards.
            Complete(texture);
            await UniTask.DelayFrame(3);
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
        });

        [UnityTest]
        public IEnumerator Load_WhenTheScopeIsDisposedMeanwhile_ThrowsAndReleasesTheAsset([Values] LoadKind kind) => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture", "label");
            var load = Load(kind);
            Scope.Dispose();
            Complete(texture);
            Assert.That(await GetException(load), Is.TypeOf<ObjectDisposedException>());
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
        });

        [UnityTest]
        public IEnumerator Load_WhenTheManagerIsDisposedMeanwhile_Throws(
            [Values(LoadKind.Address, LoadKind.Addresses, LoadKind.IfExists, LoadKind.Label)] LoadKind kind) => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture", "label");
            var load = Load(kind);
            Manager.Dispose();
            Complete(texture);
            Assert.That(await GetException(load), Is.TypeOf<ObjectDisposedException>());
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
        });

        [UnityTest]
        public IEnumerator Load_WithADisposedScope_ThrowsAndLoadsNothing([Values] LoadKind kind) => UniTask.ToCoroutine(async () =>
        {
            RegisterTexture("texture", "label");
            Scope.Dispose();
            Assert.That(await GetException(Load(kind)), Is.TypeOf<ObjectDisposedException>());
            Assert.That(LoadCount, Is.Zero);
        });

        [UnityTest]
        public IEnumerator Load_WithADisposedManager_ThrowsAndLoadsNothing(
            [Values(LoadKind.Address, LoadKind.Addresses, LoadKind.IfExists, LoadKind.Label)] LoadKind kind) => UniTask.ToCoroutine(async () =>
        {
            RegisterTexture("texture", "label");
            Manager.Dispose();
            Assert.That(await GetException(Load(kind)), Is.TypeOf<ObjectDisposedException>());
            Assert.That(LoadCount, Is.Zero);
        });

        [UnityTest]
        public IEnumerator Load_ThatFails_ThrowsAndCanBeRepeated(
            [Values(LoadKind.Address, LoadKind.Addresses, LoadKind.IfExists, LoadKind.Label)] LoadKind kind) => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture", "label");
            var load = Load(kind);
            Fail(texture);
            Assert.That((await GetException(load))?.ToString(), Does.Contain(FailMessage));

            load = Load(kind);
            Complete(texture);
            Assert.That(await GetException(load), Is.Null);
        });

        [UnityTest]
        public IEnumerator Load_AfterACanceledLoad_WaitsForItsOwnAsset() => UniTask.ToCoroutine(async () =>
        {
            var first = RegisterTexture("first");
            var second = RegisterTexture("second");
            using var cancellation = new CancellationTokenSource();
            var canceledLoad = Scope.LoadAsync<Texture2D>("first", cancellation.Token);
            cancellation.Cancel();
            Assert.That(await GetException(canceledLoad), Is.TypeOf<OperationCanceledException>());

            var load = Scope.LoadAsync<Texture2D>("second");
            Complete(first);
            await UniTask.DelayFrame(3);
            Assert.That(load.Status, Is.EqualTo(UniTaskStatus.Pending));

            Complete(second);
            Assert.That((await load).Asset, Is.SameAs(second));
        });

        [UnityTest]
        public IEnumerator Load_ThatIsCanceled_GoesOnForOthers() => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture");
            using var cancellation = new CancellationTokenSource();
            var canceledLoad = Scope.LoadAsync<Texture2D>("texture", cancellation.Token);
            var load = Manager.CreateScope().LoadAsync<Texture2D>("texture");
            cancellation.Cancel();
            Assert.That(await GetException(canceledLoad), Is.TypeOf<OperationCanceledException>());

            Complete(texture);
            Assert.That((await load).Asset, Is.SameAs(texture));
            Assert.That(ReleasedAssets, Is.Empty);
        });

        [UnityTest]
        public IEnumerator Load_OfTwoTypesAtOneAddress_ReturnsBoth() => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("image");
            var sprite = RegisterSprite("image");
            var textureLoad = Scope.LoadAsync<Texture2D>("image");
            var spriteLoad = Scope.LoadAsync<Sprite>("image");
            Complete(texture);
            Complete(sprite);
            var textureHandle = await textureLoad;
            var spriteHandle = await spriteLoad;
            Assert.That(textureHandle.Asset, Is.SameAs(texture));
            Assert.That(spriteHandle.Asset, Is.SameAs(sprite));

            textureHandle.Dispose();
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
        });

        [UnityTest]
        public IEnumerator Load_OfTwoTypesWithOneLabel_ReturnsBoth() => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture", "label");
            var sprite = RegisterSprite("sprite", "label");
            var textureLoad = Scope.LoadByLabelAsync<Texture2D>("label");
            var spriteLoad = Scope.LoadByLabelAsync<Sprite>("label");
            Complete(texture);
            Complete(sprite);
            Assert.That(await textureLoad, Is.EqualTo(new[] { texture }));
            Assert.That(await spriteLoad, Is.EqualTo(new[] { sprite }));
        });

        [UnityTest]
        public IEnumerator Load_OfAnAddressAndALabelWithTheSameName_ReturnsBoth() => UniTask.ToCoroutine(async () =>
        {
            var first = RegisterTexture("first", "name");
            var addressLoad = Scope.LoadAsync<Texture2D>("name");
            var labelLoad = Scope.LoadByLabelAsync<Texture2D>("name");
            Complete(first);
            Assert.That((await addressLoad).Asset, Is.SameAs(first));
            Assert.That(await labelLoad, Is.EqualTo(new[] { first }));
        });

        [UnityTest]
        public IEnumerator Handles_ShareTheAssetUntilTheLastOneIsDisposed() => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture");
            var otherScope = Manager.CreateScope();
            var load = Scope.LoadAsync<Texture2D>("texture");
            var otherLoad = otherScope.LoadAsync<Texture2D>("texture");
            Complete(texture);
            var handle = await load;
            var otherHandle = await otherLoad;

            handle.Dispose();
            handle.Dispose();
            Assert.That(handle.IsDisposed, Is.True);
            Assert.That(otherHandle.IsDisposed, Is.False);
            Assert.That(ReleasedAssets, Is.Empty);

            otherScope.Dispose();
            Assert.That(otherHandle.IsDisposed, Is.True);
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
        });

        [UnityTest]
        public IEnumerator Handle_ThatIsDisposed_LeavesTheScope() => UniTask.ToCoroutine(async () =>
        {
            var first = RegisterTexture("first");
            var second = RegisterTexture("second");
            var firstLoad = Scope.LoadAsync<Texture2D>("first");
            var secondLoad = Scope.LoadAsync<Texture2D>("second");
            Complete(first);
            Complete(second);
            var handle = await firstLoad;
            await secondLoad;
            Assert.That(CountHandles(), Is.EqualTo(2));

            handle.Dispose();
            Assert.That(CountHandles(), Is.EqualTo(1));
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { first }));

            Scope.Dispose();
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { first, second }));
        });

        // A scope can live for a long time, and a handle keeps its asset in memory.
        int CountHandles()
        {
            var handles = Scope.GetType().GetField("handles", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Scope);
            return ((IEnumerable)handles).Cast<object>().Count();
        }

        [UnityTest]
        public IEnumerator LoadOfSeveralAddresses_WhenOneFails_ReleasesTheOthers() => UniTask.ToCoroutine(async () =>
        {
            var first = RegisterTexture("first");
            var second = RegisterTexture("second");
            RegisterTexture("third");
            var load = Scope.LoadAsync<Texture2D>(new[] { "first", "second", "third" });
            Complete(first);
            await UniTask.DelayFrame(2);
            Fail(second);
            Assert.That((await GetException(load))?.ToString(), Does.Contain(FailMessage));
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { first }));
            Assert.That(LoadCount, Is.EqualTo(2), "The third one must not be loaded any more.");
        });

        [UnityTest]
        public IEnumerator LoadIfExists_WithoutAnAssetOfTheType_ReturnsNull() => UniTask.ToCoroutine(async () =>
        {
            RegisterTexture("texture");
            Assert.That(await Scope.LoadIfExistsAsync<Texture2D>("unknown"), Is.Null);
            Assert.That(await Scope.LoadIfExistsAsync<Sprite>("texture"), Is.Null);
            Assert.That(await Scope.ExistsAsync<Sprite>("texture"), Is.False);
            Assert.That(await Scope.ExistsAsync<Texture2D>("texture"), Is.True);
            Assert.That(LoadCount, Is.Zero);
        });

        [UnityTest]
        public IEnumerator TryLoad_ReportsWhatHasFailed() => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture");
            var sprite = RegisterSprite("sprite");
            var canceledSprite = RegisterSprite("canceled");
            var data = new ParallelLoadData();
            var textureRequest = data.Add<Texture2D>("texture");
            var spriteRequest = data.Add<Sprite>("sprite");
            var canceledRequest = data.Add<Sprite>("canceled");
            using var cancellation = new CancellationTokenSource();
            var load = Scope.TryLoadAsync(data, cancellation.Token);
            Fail(sprite);
            Complete(texture);

            // Not by the token of the caller.
            Fail(canceledSprite, new OperationCanceledException(FailMessage));
            var result = await load;
            Assert.That(result.IsSuccess(textureRequest), Is.True);
            Assert.That(result.Get(textureRequest).Asset, Is.SameAs(texture));
            Assert.That(result.IsSuccess(spriteRequest), Is.False);
            Assert.That(result.IsSuccess(canceledRequest), Is.False);
            Assert.That(ReleasedAssets, Is.Empty);

            result.Get(textureRequest).Dispose();
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
        });

        [UnityTest]
        public IEnumerator TryLoad_ThatIsCanceled_ReleasesWhatIsLoadedAlready() => UniTask.ToCoroutine(async () =>
        {
            var texture = RegisterTexture("texture");
            RegisterSprite("sprite");
            var data = new ParallelLoadData();
            data.Add<Sprite>("sprite");
            data.Add<Texture2D>("texture");
            using var cancellation = new CancellationTokenSource();
            var load = Scope.TryLoadAsync(data, cancellation.Token);
            Complete(texture);
            await UniTask.DelayFrame(2);
            Assert.That(ReleasedAssets, Is.Empty);

            cancellation.Cancel();
            Assert.That(await GetException(load), Is.TypeOf<OperationCanceledException>());
            Assert.That(ReleasedAssets, Is.EqualTo(new[] { texture }));
            Assert.That(CountHandles(), Is.Zero);
        });
    }
}
