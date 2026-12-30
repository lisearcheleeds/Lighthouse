using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using NUnit.Framework;

namespace Lighthouse.Tests.EditMode
{
    /// <summary>
    /// The other setup mistakes need Play mode: see SceneLoadSetupTest.
    /// </summary>
    public class SceneManagersSetupTest
    {
        [Test]
        public void MainSceneManager_LoadWithoutAParentScope_ThrowsWithTheCause()
        {
            IMainSceneManager manager = new MainSceneManager();

            var exception = Assert.Throws<InvalidOperationException>(() => manager.Load(CreateContext()).GetAwaiter().GetResult());

            StringAssert.Contains("IMainSceneManager.SetEnqueueParentLifetimeScope", exception.Message);
        }

        [Test]
        public void ModuleSceneManager_LoadWithoutAParentScope_ThrowsWithTheCause()
        {
            IModuleSceneManager manager = new ModuleSceneManager();

            var exception = Assert.Throws<InvalidOperationException>(() => manager.Load(CreateContext()).GetAwaiter().GetResult());

            StringAssert.Contains("IModuleSceneManager.SetEnqueueParentLifetimeScope", exception.Message);
        }

        static ISceneTransitionContext CreateContext()
        {
            var id = new MainSceneId(2, "A");
            var group = new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { id, new[] { new ModuleSceneId(2, "X") } }
            });
            var diff = new SceneTransitionDiff(null, null, group, id);
            return new SceneTransitionContext(null, TransitionDirectionType.Forward, TransitionType.Exclusive, diff, null, null, null, null, null);
        }
    }
}
