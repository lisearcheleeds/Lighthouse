using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.Scripting;

namespace LighthouseExtends.Addressable
{
    [Preserve]
    public sealed class AssetManager : IAssetManager
    {
        class Entry
        {
            public AsyncOperationHandle Handle { get; set; }
            public int RefCount { get; set; }
        }

        // By the type of the result as well: an address can have a Texture2D and a Sprite, and a label can have the name of an address.
        readonly Dictionary<(Type, string), Entry> entries = new();

        bool disposed;

        public IAssetScope CreateScope()
        {
            return new AssetScope(this);
        }

        internal async UniTask<AssetHandle<T>> LoadInternalAsync<T>(string address, CancellationToken ct)
            where T : UnityEngine.Object
        {
            var key = (typeof(T), address);
            var asset = await LoadSharedAsync(key, () => Addressables.LoadAssetAsync<T>(address), ct);
            return new AssetHandle<T>(asset, () => Release(key));
        }

        internal async UniTask<AssetListHandle<T>> LoadAssetsInternalAsync<T>(string label, CancellationToken ct)
            where T : UnityEngine.Object
        {
            var key = (typeof(IList<T>), label);
            var assets = await LoadSharedAsync(key, () => Addressables.LoadAssetsAsync<T>(label, null), ct);
            return new AssetListHandle<T>(assets, () => Release(key));
        }

        internal async UniTask<bool> ExistsInternalAsync<T>(string address, CancellationToken ct)
            where T : UnityEngine.Object
        {
            ThrowIfDisposed();

            var handle = Addressables.LoadResourceLocationsAsync(address, typeof(T));

            try
            {
                await handle.ToUniTask(cancellationToken: ct);
                if (handle.Status != AsyncOperationStatus.Succeeded)
                {
                    throw handle.OperationException
                        ?? new InvalidOperationException($"Addressables location lookup failed for '{address}'.");
                }

                return handle.Result != null && 0 < handle.Result.Count;
            }
            finally
            {
                // On cancellation the lookup may still be running; release it once it completes.
                if (handle.IsDone)
                {
                    Addressables.Release(handle);
                }
                else
                {
                    handle.Completed += h => Addressables.Release(h);
                }
            }
        }

        // Every load that ends without an exception needs one call of Release.
        async UniTask<TResult> LoadSharedAsync<TResult>((Type type, string name) key, Func<AsyncOperationHandle<TResult>> load, CancellationToken ct)
        {
            ThrowIfDisposed();

            if (!entries.TryGetValue(key, out var entry))
            {
                entry = new Entry { Handle = load() };
                entries[key] = entry;
            }

            entry.RefCount++;

            try
            {
                // ct cancels this await but not the underlying Addressables load;
                // other callers may share the same handle.
                await entry.Handle.ToUniTask(cancellationToken: ct);

                // Dispose has released the handle.
                ThrowIfDisposed();

                if (entry.Handle.Status != AsyncOperationStatus.Succeeded)
                {
                    throw entry.Handle.OperationException
                        ?? new InvalidOperationException($"Addressables load failed for '{key.name}'.");
                }

                return (TResult)entry.Handle.Result;
            }
            catch
            {
                Release(key);
                throw;
            }
        }

        void Release((Type, string) key)
        {
            if (!entries.TryGetValue(key, out var entry))
            {
                return;
            }

            entry.RefCount--;

            if (entry.RefCount <= 0)
            {
                Addressables.Release(entry.Handle);
                entries.Remove(key);
            }
        }

        void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(AssetManager));
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            foreach (var entry in entries.Values)
            {
                Addressables.Release(entry.Handle);
            }

            entries.Clear();
        }
    }
}
