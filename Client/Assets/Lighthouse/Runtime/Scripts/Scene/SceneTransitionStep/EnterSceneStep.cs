using System.Threading;
using Cysharp.Threading.Tasks;

namespace Lighthouse.Scene.SceneTransitionStep
{
    /// <summary>
    /// Step that sequentially executes the Enter process on the main scene and module scenes,
    /// then resets their in-animations.
    /// </summary>
    public sealed class EnterSceneStep : ISceneTransitionStep
    {
        async UniTask ISceneTransitionStep.Run(
            ISceneTransitionContext context,
            CancellationToken cancelToken)
        {
            await context.MainSceneManager.Enter(context, cancelToken);
            context.MainSceneManager.ResetInAnimation(context);

            // Cancelled when another step has failed or the app ends. The module scenes may be gone then.
            cancelToken.ThrowIfCancellationRequested();
            await context.ModuleSceneManager.Enter(context, cancelToken);
            context.ModuleSceneManager.ResetAnimation(context);
        }
    }
}
