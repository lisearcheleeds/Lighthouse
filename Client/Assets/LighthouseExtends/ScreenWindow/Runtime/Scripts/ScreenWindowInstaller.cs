using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using VContainer;

namespace LighthouseExtends.ScreenWindow
{
    // Registers ScreenWindow. Counterpart of ScreenStackLifetimeScopeBase, but a static installer
    // instead of a base class, because ScreenWindow has no scene of its own and is added
    // to any existing LifetimeScope.
    //
    // The product must also register IScreenWindowEntityFactory, IScreenWindowInstanceFactory
    // and IScreenWindowStateStore. IInputLayerController must be resolvable from the scope.
    public static class ScreenWindowInstaller
    {
        public static void Install(
            IContainerBuilder builder,
            ScreenWindowLayer screenWindowLayer,
            ScreenWindowSortingBand sortingBand,
            InputAction closeAction,
            IReadOnlyList<InputAction> pointerPressActions)
        {
            builder.RegisterInstance(screenWindowLayer).As<IScreenWindowLayer>();
            builder.RegisterInstance(sortingBand);
            builder.RegisterInstance(new ScreenWindowInputSettings(closeAction, pointerPressActions));
            builder.Register<ScreenWindowManager>(Lifetime.Singleton)
                .As<IScreenWindowManager>()
                .AsSelf();
            builder.Register<ScreenWindowModule>(Lifetime.Singleton).As<IScreenWindowModule>();
        }

        public static void Install(
            IContainerBuilder builder,
            ScreenWindowLayer screenWindowLayer,
            ScreenWindowSortingBand sortingBand,
            Func<IObjectResolver, ScreenWindowInputSettings> createInputSettings)
        {
            builder.RegisterInstance(screenWindowLayer).As<IScreenWindowLayer>();
            builder.RegisterInstance(sortingBand);
            builder.Register(createInputSettings, Lifetime.Singleton);
            builder.Register<ScreenWindowManager>(Lifetime.Singleton)
                .As<IScreenWindowManager>()
                .AsSelf();
            builder.Register<ScreenWindowModule>(Lifetime.Singleton).As<IScreenWindowModule>();
        }
    }
}
