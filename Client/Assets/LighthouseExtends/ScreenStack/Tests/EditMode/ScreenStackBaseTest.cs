using NUnit.Framework;
using UnityEngine;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    public class ScreenStackBaseTest
    {
        [Test]
        public void Dispose_AfterItsSceneIsGone_DoesNothing()
        {
            var screenStack = new GameObject("ScreenStack").AddComponent<TestScreenStack>();
            Object.DestroyImmediate(screenStack.gameObject);

            Assert.DoesNotThrow(screenStack.Dispose);
        }

        class TestScreenStack : ScreenStackBase
        {
        }
    }
}
