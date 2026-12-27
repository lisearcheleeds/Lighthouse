using System;

namespace LighthouseExtends.Addressable
{
    internal sealed class AssetHandle<T> : IAssetHandle<T> where T : UnityEngine.Object
    {
        // Raised once.
        internal event Action Disposed;

        bool disposed;

        public T Asset { get; }

        UnityEngine.Object IAssetHandle.Asset => Asset;

        public bool IsDisposed => disposed;

        internal AssetHandle(T asset, Action onDispose)
        {
            Asset = asset;
            Disposed += onDispose;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            Disposed?.Invoke();
        }
    }
}
