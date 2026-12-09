using System;
using VContainer.Unity;

namespace LighthouseExtends.UIComponent.ExclusiveInput
{
    /// <summary>
    /// Allows only one pointer at a time across LHButtons. LHButton reads it through the static Instance.
    /// IInitializable makes VContainer create this service when the scope is built, so Instance is set even if nothing resolves it
    /// (requires registration with AsImplementedInterfaces or RegisterEntryPoint).
    /// </summary>
    public sealed class ExclusiveInputService : IExclusiveInputService, IInitializable, IDisposable
    {
        public static IExclusiveInputService Instance { get; private set; }

        int? activePointerId;

        public ExclusiveInputService()
        {
            Instance = this;
        }

        void IInitializable.Initialize()
        {
        }

        bool IExclusiveInputService.TryUsePointerId(int pointerId)
        {
            if (activePointerId.HasValue)
            {
                return false;
            }

            activePointerId = pointerId;
            return true;
        }

        void IExclusiveInputService.ReleasePointerId(int pointerId)
        {
            if (activePointerId == pointerId)
            {
                activePointerId = null;
            }
        }

        public void Dispose()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
