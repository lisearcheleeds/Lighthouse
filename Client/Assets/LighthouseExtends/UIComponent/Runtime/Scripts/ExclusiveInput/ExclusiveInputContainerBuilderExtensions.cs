using VContainer;
using VContainer.Unity;

namespace LighthouseExtends.UIComponent.ExclusiveInput
{
    /// <summary>
    /// The only way to register ExclusiveInputService.
    /// It is registered as an entry point, so it is created and becomes LHButton's Instance when the scope is built,
    /// even if nothing resolves IExclusiveInputService.
    /// </summary>
    public static class ExclusiveInputContainerBuilderExtensions
    {
        public static void RegisterExclusiveInput(this IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<ExclusiveInputService>();
        }
    }
}
