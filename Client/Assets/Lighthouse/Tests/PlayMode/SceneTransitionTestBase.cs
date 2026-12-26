using System;
using System.Collections;
using System.Reflection;
using Lighthouse.Input;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using Lighthouse.Scene.SceneCamera;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;
using SceneManager = Lighthouse.Scene.SceneManager;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// For tests that run whole transitions with the real classes, registered as in the setup guide.
    /// Only the scenes are built by code.
    /// </summary>
    public abstract class SceneTransitionTestBase
    {
        protected ISceneCamera uiCamera;
        protected LifetimeScope productScope;
        protected RuntimeSceneApi sceneApi;
        protected ISceneManager sceneManager;

        [SetUp]
        public void SetUpProduct()
        {
            sceneApi = new RuntimeSceneApi();
            uiCamera = AddCamera(new GameObject("UICamera"), SceneCameraType.CameraUI);
            productScope = LifetimeScope.Create(builder =>
            {
                builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
                builder.RegisterInstance<ISceneGroupProvider>(new SceneGroupProvider(GetSceneGroup));
                builder.RegisterInstance<ICanvasSceneObject>(new CanvasSceneObject(uiCamera));
                Configure(builder);
            });
            var container = productScope.Container;
            container.Resolve<IMainSceneManager>().SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productScope));
            container.Resolve<IModuleSceneManager>().SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productScope));
            sceneManager = container.Resolve<ISceneManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDownProduct()
        {
            foreach (var root in sceneApi.GetRoots())
            {
                yield return UnitySceneManager.UnloadSceneAsync(root.scene);
            }

            if (productScope != null)
            {
                productScope.Dispose();
            }

            Object.Destroy(uiCamera.GetCamera().gameObject);
            sceneApi.Dispose();
        }

        protected abstract SceneGroup GetSceneGroup(MainSceneId mainSceneId);

        // Registers at least IInputBlocker.
        protected abstract void Configure(IContainerBuilder builder);

        protected static void AddScene(GameObject root, Type sceneType)
        {
            root.AddComponent(sceneType);
            root.AddComponent<SceneScope>();
        }

        protected static ISceneCamera AddCamera(GameObject gameObject, SceneCameraType type)
        {
            var sceneCamera = gameObject.AddComponent<SceneCamera>();
            SetField(sceneCamera, "bindCamera", gameObject.GetComponent<Camera>());
            SetField(sceneCamera, "sceneCameraType", type);
            return sceneCamera;
        }

        protected static GameObject AddChild(GameObject root, string name = "Child", params Type[] components)
        {
            var child = new GameObject(name, components);
            child.transform.SetParent(root.transform);
            return child;
        }

        // What a user sets in the Inspector.
        protected static void SetField(Component component, string fieldName, object value)
        {
            for (var type = component.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    field.SetValue(component, value);
                    return;
                }
            }

            Assert.Fail($"{component.GetType().Name} has no field {fieldName}.");
        }

        class SceneScope : LifetimeScope
        {
            protected override void Configure(IContainerBuilder builder)
            {
                builder.RegisterComponent(GetComponent<SceneBase>());
            }
        }

        class SceneGroupProvider : ISceneGroupProvider
        {
            readonly Func<MainSceneId, SceneGroup> getSceneGroup;

            public SceneGroupProvider(Func<MainSceneId, SceneGroup> getSceneGroup)
            {
                this.getSceneGroup = getSceneGroup;
            }

            public SceneGroup GetSceneGroup(MainSceneId mainSceneId)
            {
                return getSceneGroup(mainSceneId);
            }
        }

        class CanvasSceneObject : ICanvasSceneObject
        {
            public ISceneCamera UICamera { get; }

            public EventSystem UIEventSystem => null;

            public CanvasSceneObject(ISceneCamera uiCamera)
            {
                UICamera = uiCamera;
            }
        }
    }
}
