using System.Threading;
using Cysharp.Threading.Tasks;

namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Creates a window entity from data (address resolution and Setup call). Implemented by the product.
    /// Counterpart of IScreenStackEntityFactory.
    /// </summary>
    public interface IScreenWindowEntityFactory
    {
        UniTask<ScreenWindowEntity> CreateAsync(IScreenWindowData data, CancellationToken ct);
    }
}
