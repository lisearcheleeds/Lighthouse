using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.ScreenStack.Tests.EditMode
{
    public class ScreenStackModuleProxyTest
    {
        [Test]
        public void WithoutTheModuleScene_OnlyOpeningIsAMistake()
        {
            IScreenStackModule proxy = new ScreenStackModuleProxy();
            LogAssert.Expect(LogType.Warning, new Regex("Enqueue did nothing"));
            LogAssert.Expect(LogType.Warning, new Regex("Open did nothing"));
            LogAssert.Expect(LogType.Warning, new Regex("Open did nothing"));

            proxy.Enqueue(null).Forget();
            proxy.Open().Forget();
            proxy.Open(null).Forget();
            proxy.Close().Forget();
            proxy.Close(null).Forget();
            proxy.ClearAll().Forget();
            proxy.ClearCurrentAll().Forget();

            LogAssert.NoUnexpectedReceived();
        }
    }
}
