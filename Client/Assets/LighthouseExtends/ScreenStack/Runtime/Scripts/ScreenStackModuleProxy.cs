using System;
using Cysharp.Threading.Tasks;
using Lighthouse;
using VContainer;

namespace LighthouseExtends.ScreenStack
{
    public sealed class ScreenStackModuleProxy : IScreenStackModule, IScreenStackModuleProxy
    {
        IScreenStackModuleImpl module;

        [Inject]
        public ScreenStackModuleProxy()
        {
        }

        UniTask IScreenStackModule.Enqueue(IScreenStackData screenStackData)
        {
            return module?.Enqueue(screenStackData) ?? IgnoreWithoutModule(nameof(IScreenStackModule.Enqueue));
        }

        UniTask IScreenStackModule.Open()
        {
            return module?.Open() ?? IgnoreWithoutModule(nameof(IScreenStackModule.Open));
        }

        UniTask IScreenStackModule.Open(IScreenStackData screenStackData)
        {
            return module?.Open(screenStackData) ?? IgnoreWithoutModule(nameof(IScreenStackModule.Open));
        }

        UniTask IScreenStackModule.Close()
        {
            return module?.Close() ?? UniTask.CompletedTask;
        }

        UniTask IScreenStackModule.Close(IScreenStackData screenStackData)
        {
            return module?.Close(screenStackData) ?? UniTask.CompletedTask;
        }

        UniTask IScreenStackModule.ClearAll()
        {
            return module?.ClearAll() ?? UniTask.CompletedTask;
        }

        UniTask IScreenStackModule.ClearCurrentAll()
        {
            return module?.ClearCurrentAll() ?? UniTask.CompletedTask;
        }

        // Close and Clear stay silent: without the module scene there is nothing to close.
        static UniTask IgnoreWithoutModule(string call)
        {
            LHLogger.LogWarning(
                $"[ScreenStackModuleProxy] {call} did nothing, because the module scene of ScreenStack is not loaded. " +
                "Add its ModuleSceneId to the SceneGroup of this main scene.");
            return UniTask.CompletedTask;
        }

        void IScreenStackModuleProxy.RegisterModule(IScreenStackModuleImpl module)
        {
            if (this.module != null)
            {
                throw new ArgumentException($"Duplicate register");
            }

            this.module = module;
        }

        void IScreenStackModuleProxy.UnregisterModule(IScreenStackModuleImpl module)
        {
            if (this.module != module)
            {
                throw new ArgumentException($"No match impl");
            }

            this.module = null;
        }
    }
}