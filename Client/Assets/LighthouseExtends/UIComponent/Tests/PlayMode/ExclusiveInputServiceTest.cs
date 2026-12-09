using System.Collections;
using LighthouseExtends.UIComponent.ExclusiveInput;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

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
                Object.Destroy(scopeObject);
            }
        }

        [UnityTest]
        public IEnumerator RegisteredWithAsImplementedInterfaces_InstanceIsSetWithoutResolve()
        {
            scopeObject = new GameObject(nameof(ExclusiveInputScope));
            scopeObject.AddComponent<ExclusiveInputScope>();
            yield return null;

            Assert.IsNotNull(ExclusiveInputService.Instance);
        }

        [UnityTest]
        public IEnumerator ScopeDestroyed_InstanceIsCleared()
        {
            scopeObject = new GameObject(nameof(ExclusiveInputScope));
            scopeObject.AddComponent<ExclusiveInputScope>();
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

            older.Dispose();

            Assert.AreSame(newer, ExclusiveInputService.Instance);
            newer.Dispose();
            Assert.IsNull(ExclusiveInputService.Instance);
        }

        class ExclusiveInputScope : LifetimeScope
        {
            protected override void Configure(IContainerBuilder builder)
            {
                builder.Register<ExclusiveInputService>(Lifetime.Singleton).AsImplementedInterfaces();
            }
        }
    }
}
