using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Lighthouse.Tests.PlayMode
{
    /// <summary>
    /// Mistakes in the project setup must fail with an exception that names the cause.
    /// </summary>
    public class SceneLoadSetupTest
    {
        static readonly MainSceneId MainId = new MainSceneId(2, "SceneLoadSetupTestMain");
        static readonly ModuleSceneId ModuleId = new ModuleSceneId(2, "SceneLoadSetupTestModule");

        RuntimeSceneApi sceneApi;

        [SetUp]
        public void SetUp()
        {
            sceneApi = new RuntimeSceneApi();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            sceneApi.Dispose();

            foreach (var sceneName in new[] { MainId.Name, ModuleId.Name })
            {
                if (UnitySceneManager.GetSceneByName(sceneName).IsValid())
                {
                    yield return UnitySceneManager.UnloadSceneAsync(sceneName);
                }
            }
        }

        [UnityTest]
        public IEnumerator Load_ScenesWithMatchingIds_Succeeds() => UniTask.ToCoroutine(async () =>
        {
            sceneApi.Register(MainId.Name, root => root.AddComponent<MainScene>());
            sceneApi.Register(ModuleId.Name, root => root.AddComponent<ModuleScene>());

            Assert.IsNull(await LoadMainScene());
            Assert.IsNull(await LoadModuleScene());
        });

        [UnityTest]
        public IEnumerator Load_MainSceneThatIsNotInTheBuild_Throws() => UniTask.ToCoroutine(async () =>
        {
            LogAssert.Expect(LogType.Error, new Regex(MainId.Name));

            AssertSetupError(await LoadMainScene(), nameof(MainSceneManager), MainId.Name, "scene list");
        });

        [UnityTest]
        public IEnumerator Load_ModuleSceneThatIsNotInTheBuild_Throws() => UniTask.ToCoroutine(async () =>
        {
            LogAssert.Expect(LogType.Error, new Regex(ModuleId.Name));

            AssertSetupError(await LoadModuleScene(), nameof(ModuleSceneManager), ModuleId.Name, "scene list");
        });

        [UnityTest]
        public IEnumerator Load_MainSceneWithoutSceneBase_Throws() => UniTask.ToCoroutine(async () =>
        {
            sceneApi.Register(MainId.Name, _ => { });

            AssertSetupError(await LoadMainScene(), nameof(MainSceneManager), MainId.Name, nameof(MainSceneBase));
        });

        [UnityTest]
        public IEnumerator Load_ModuleSceneWithoutSceneBase_Throws() => UniTask.ToCoroutine(async () =>
        {
            sceneApi.Register(ModuleId.Name, _ => { });

            AssertSetupError(await LoadModuleScene(), nameof(ModuleSceneManager), ModuleId.Name, nameof(ModuleSceneBase));
        });

        [UnityTest]
        public IEnumerator Load_MainSceneThatReturnsAnotherId_Throws() => UniTask.ToCoroutine(async () =>
        {
            sceneApi.Register(MainId.Name, root => root.AddComponent<MainSceneWithAnotherId>());

            AssertSetupError(await LoadMainScene(), nameof(MainSceneManager), MainId.ToString(), nameof(MainSceneWithAnotherId), "Another(3)");
        });

        [UnityTest]
        public IEnumerator Load_ModuleSceneThatReturnsAnotherId_Throws() => UniTask.ToCoroutine(async () =>
        {
            sceneApi.Register(ModuleId.Name, root => root.AddComponent<ModuleSceneWithAnotherId>());

            AssertSetupError(await LoadModuleScene(), nameof(ModuleSceneManager), ModuleId.ToString(), nameof(ModuleSceneWithAnotherId), "Another(3)");
        });

        static UniTask<Exception> LoadMainScene()
        {
            IMainSceneManager manager = new MainSceneManager();
            manager.SetEnqueueParentLifetimeScope(() => null);
            return CatchException(manager.Load(CreateContext()));
        }

        static UniTask<Exception> LoadModuleScene()
        {
            IModuleSceneManager manager = new ModuleSceneManager();
            manager.SetEnqueueParentLifetimeScope(() => null);
            return CatchException(manager.Load(CreateContext()));
        }

        static async UniTask<Exception> CatchException(UniTask task)
        {
            try
            {
                await task;
                return null;
            }
            catch (Exception e)
            {
                return e;
            }
        }

        static ISceneTransitionContext CreateContext()
        {
            var group = new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { MainId, new[] { ModuleId } }
            });
            var diff = new SceneTransitionDiff(null, null, group, MainId);
            return new SceneTransitionContext(null, TransitionDirectionType.Forward, TransitionType.Exclusive, diff, null, null, null, null, null);
        }

        static void AssertSetupError(Exception exception, params string[] expectedTexts)
        {
            Assert.IsInstanceOf<InvalidOperationException>(exception);
            foreach (var text in expectedTexts)
            {
                StringAssert.Contains(text, exception.Message);
            }
        }

        class MainScene : MainSceneBase
        {
            public override MainSceneId MainSceneId => MainId;
        }

        class MainSceneWithAnotherId : MainSceneBase
        {
            public override MainSceneId MainSceneId => new MainSceneId(3, "Another");
        }

        class ModuleScene : ModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => ModuleId;
        }

        class ModuleSceneWithAnotherId : ModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => new ModuleSceneId(3, "Another");
        }
    }
}
