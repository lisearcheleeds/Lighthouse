using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace LighthouseExtends.Addressable
{
    public interface IAssetScope : IDisposable
    {
        UniTask<IAssetHandle<T>> LoadAsync<T>(string address, CancellationToken ct = default) where T : UnityEngine.Object;

        // True when an asset of type T is registered at the address. Does not load the asset.
        UniTask<bool> ExistsAsync<T>(string address, CancellationToken ct = default) where T : UnityEngine.Object;

        // Loads the asset when an asset of type T is registered at the address; otherwise returns null without an error log.
        UniTask<IAssetHandle<T>> LoadIfExistsAsync<T>(string address, CancellationToken ct = default) where T : UnityEngine.Object;

        UniTask<IReadOnlyList<IAssetHandle<T>>> LoadAsync<T>(IReadOnlyList<string> addresses, CancellationToken ct = default) where T : UnityEngine.Object;

        UniTask<IReadOnlyList<T>> LoadByLabelAsync<T>(string label, CancellationToken ct = default) where T : UnityEngine.Object;

        UniTask<ParallelLoadResult> TryLoadAsync(ParallelLoadData data, CancellationToken ct = default);
    }
}
