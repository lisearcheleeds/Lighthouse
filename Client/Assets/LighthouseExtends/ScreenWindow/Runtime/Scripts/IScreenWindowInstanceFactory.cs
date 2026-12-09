using System.Threading;
using Cysharp.Threading.Tasks;

namespace LighthouseExtends.ScreenWindow
{
    /// <summary>
    /// Creates a window instance from an address. Implemented by the product.
    /// Instantiate through DI so that [Inject] reaches the window. Counterpart of IScreenStackInstanceFactory.
    /// </summary>
    public interface IScreenWindowInstanceFactory
    {
        UniTask<TScreenWindow> CreateInstanceAsync<TScreenWindow>(
            string screenWindowAddress,
            IScreenWindowData data,
            CancellationToken ct);
    }
}
