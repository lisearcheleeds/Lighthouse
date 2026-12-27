using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LighthouseExtends.Addressable
{
    internal sealed class AssetScope : IAssetScope
    {
        readonly AssetManager manager;

        // Without the ones that have been disposed, because a handle keeps its asset in memory.
        readonly HashSet<IDisposable> handles = new();

        bool disposed;

        internal AssetScope(AssetManager manager)
        {
            this.manager = manager;
        }

        public async UniTask<IAssetHandle<T>> LoadAsync<T>(string address, CancellationToken ct = default) where T : UnityEngine.Object
        {
            ThrowIfDisposed();

            var handle = await manager.LoadInternalAsync<T>(address, ct);
            Add(handle);
            handle.Disposed += () => handles.Remove(handle);
            return handle;
        }

        public async UniTask<bool> ExistsAsync<T>(string address, CancellationToken ct = default) where T : UnityEngine.Object
        {
            ThrowIfDisposed();

            var exists = await manager.ExistsInternalAsync<T>(address, ct);

            ThrowIfDisposed();
            return exists;
        }

        public async UniTask<IAssetHandle<T>> LoadIfExistsAsync<T>(string address, CancellationToken ct = default) where T : UnityEngine.Object
        {
            // Check first: loading an unregistered address makes Addressables log an error.
            if (!await ExistsAsync<T>(address, ct))
            {
                return null;
            }

            return await LoadAsync<T>(address, ct);
        }

        public async UniTask<IReadOnlyList<IAssetHandle<T>>> LoadAsync<T>(IReadOnlyList<string> addresses, CancellationToken ct = default) where T : UnityEngine.Object
        {
            ThrowIfDisposed();

            var acquired = new List<IAssetHandle<T>>(addresses.Count);

            try
            {
                for (var i = 0; i < addresses.Count; i++)
                {
                    acquired.Add(await LoadAsync<T>(addresses[i], ct));
                }
            }
            catch
            {
                foreach (var handle in acquired)
                {
                    handle.Dispose();
                }
                throw;
            }

            return acquired;
        }

        public async UniTask<IReadOnlyList<T>> LoadByLabelAsync<T>(string label, CancellationToken ct = default) where T : UnityEngine.Object
        {
            ThrowIfDisposed();

            var handle = await manager.LoadAssetsInternalAsync<T>(label, ct);
            Add(handle);
            return handle.Assets;
        }

        public async UniTask<ParallelLoadResult> TryLoadAsync(ParallelLoadData data, CancellationToken ct = default)
        {
            ThrowIfDisposed();

            var count = data.loaders.Count;

            var tasks = new UniTask<IAssetHandle>[count];
            for (var i = 0; i < count; i++)
            {
                tasks[i] = data.loaders[i](this, ct);
            }

            var loaded = new IAssetHandle[count];
            var succeeded = new bool[count];
            var isCanceled = false;

            for (var i = 0; i < count; i++)
            {
                try
                {
                    loaded[i] = await tasks[i];
                    succeeded[i] = true;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    isCanceled = true;
                }
                catch
                {
                    succeeded[i] = false;
                }
            }

            if (isCanceled)
            {
                foreach (var handle in loaded)
                {
                    handle?.Dispose();
                }

                ct.ThrowIfCancellationRequested();
            }

            ThrowIfDisposed();
            return new ParallelLoadResult(loaded, succeeded);
        }

        // The scope may have been disposed while the asset was loading. Then the handle is disposed immediately.
        void Add(IDisposable handle)
        {
            if (disposed)
            {
                handle.Dispose();
                ThrowIfDisposed();
            }

            handles.Add(handle);
        }

        void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AssetScope));
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            // A copy, because the handles leave the scope.
            foreach (var handle in handles.ToArray())
            {
                handle.Dispose();
            }

            handles.Clear();
        }
    }
}
