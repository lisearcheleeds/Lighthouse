using System;
using VContainer;
using VContainer.Unity;

namespace LighthouseExtends.UIComponent.ExclusiveInput
{
    /// <summary>
    /// Allows only one pointer at a time across LHButtons.
    /// LHButton is a MonoBehaviour that is not always injected (prefabs, scene objects), so it reads the static Instance.
    /// Register it only with IContainerBuilder.RegisterExclusiveInput: the type is internal so that no other registration
    /// (for example one that is never resolved and so never sets Instance) can be written.
    /// </summary>
    sealed class ExclusiveInputService : IExclusiveInputService, IInitializable, IDisposable
    {
        public static IExclusiveInputService Instance { get; private set; }

        int? activePointerId;

        [Inject]
        public ExclusiveInputService()
        {
        }

        void IInitializable.Initialize()
        {
            Instance = this;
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

        void IDisposable.Dispose()
        {
            // Disposing an older scope must not clear the Instance set by a newer one.
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
