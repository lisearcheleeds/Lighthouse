using System;
using System.Collections;
using LighthouseExtends.UIComponent.ExclusiveInput;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace LighthouseExtends.UIComponent.Tests.PlayMode
{
    public class ExclusiveInputServiceTest
    {
        GameObject scopeObject;

        [TearDown]
        public void TearDown()
        {
            if (scopeObject != null)
            {
                Object.DestroyImmediate(scopeObject);
                scopeObject = null;
            }

            // Instance is static: never let one test's service leak into the next.
            if (ExclusiveInputService.Instance is IDisposable leaked)
            {
                leaked.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator RegisterExclusiveInput_InstanceIsSetWithoutResolve()
        {
            scopeObject = CreateScope();
            yield return null;

            Assert.IsNotNull(ExclusiveInputService.Instance);
        }

        [UnityTest]
        public IEnumerator RegisterExclusiveInput_ResolvesTheSameServiceAsInstance()
        {
            scopeObject = CreateScope();
            yield return null;

            var resolved = scopeObject.GetComponent<ExclusiveInputScope>().Container.Resolve<IExclusiveInputService>();

            Assert.AreSame(ExclusiveInputService.Instance, resolved);
        }

        [UnityTest]
        public IEnumerator ScopeDestroyed_InstanceIsCleared()
        {
            scopeObject = CreateScope();
            yield return null;

            Object.Destroy(scopeObject);
            scopeObject = null;
            yield return null;

            Assert.IsNull(ExclusiveInputService.Instance);
        }

        [Test]
        public void DisposingOlderInstance_DoesNotClearNewerInstance()
        {
            var older = new ExclusiveInputService();
            var newer = new ExclusiveInputService();
            ((IInitializable)older).Initialize();
            ((IInitializable)newer).Initialize();

            ((IDisposable)older).Dispose();

            Assert.AreSame(newer, ExclusiveInputService.Instance);
        }

        static GameObject CreateScope()
        {
            var gameObject = new GameObject(nameof(ExclusiveInputScope));
            gameObject.AddComponent<ExclusiveInputScope>();
            return gameObject;
        }

        class ExclusiveInputScope : LifetimeScope
        {
            protected override void Configure(IContainerBuilder builder)
            {
                builder.RegisterExclusiveInput();
            }
        }
    }
}
