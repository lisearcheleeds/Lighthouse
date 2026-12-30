using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
        static readonly MainSceneId LastMainId = new MainSceneId(4, "SceneLoadSetupTestLastMain");
        static readonly ModuleSceneId LastModuleId = new ModuleSceneId(4, "SceneLoadSetupTestLastModule");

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

            foreach (var sceneName in new[] { MainId.Name, ModuleId.Name, LastMainId.Name, LastModuleId.Name })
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

        // The LifetimeScopes of the other scenes need their parent until they are loaded.
        [UnityTest]
        public IEnumerator Load_WhenTheFirstSceneFails_KeepsTheParentForTheOthers_AndHidesThem(
            [Values] bool isModule, [Values] bool isInTheBuild) => UniTask.ToCoroutine(async () =>
        {
            var firstName = isModule ? ModuleId.Name : MainId.Name;
            var lastName = isModule ? LastModuleId.Name : LastMainId.Name;
            if (isInTheBuild)
            {
                sceneApi.Register(firstName, _ => { });
            }
            else
            {
                LogAssert.Expect(LogType.Error, new Regex(firstName));
            }

            sceneApi.Register(lastName, root => root.AddComponent(isModule ? typeof(LastModuleScene) : typeof(LastMainScene)));
            var isLastSceneLoaded = false;
            var parent = new Parent(() => isLastSceneLoaded = UnitySceneManager.GetSceneByName(lastName).isLoaded);

            var exception = await (isModule ? LoadModuleScene(true, parent) : LoadMainScene(true, parent));

            AssertSetupError(exception, firstName);
            Assert.IsTrue(isLastSceneLoaded);
            await UniTask.NextFrame();
            Assert.IsFalse(sceneApi.GetRoots().Single(root => root.name == lastName).activeSelf);
        });

        static UniTask<Exception> LoadMainScene(bool hasLastScenes = false, IDisposable parent = null)
        {
            IMainSceneManager manager = new MainSceneManager();
            manager.SetEnqueueParentLifetimeScope(() => parent);
            return CatchException(manager.Load(CreateContext(hasLastScenes)));
        }

        static UniTask<Exception> LoadModuleScene(bool hasLastScenes = false, IDisposable parent = null)
        {
            IModuleSceneManager manager = new ModuleSceneManager();
            manager.SetEnqueueParentLifetimeScope(() => parent);
            return CatchException(manager.Load(CreateContext(hasLastScenes)));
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

        static ISceneTransitionContext CreateContext(bool hasLastScenes)
        {
            var moduleIds = new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { MainId, new[] { ModuleId } }
            };
            if (hasLastScenes)
            {
                moduleIds[MainId] = new[] { ModuleId, LastModuleId };
                moduleIds.Add(LastMainId, Array.Empty<ModuleSceneId>());
            }

            var diff = new SceneTransitionDiff(null, null, new SceneGroup(moduleIds), MainId);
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

        class LastMainScene : MainSceneBase
        {
            public override MainSceneId MainSceneId => LastMainId;
        }

        class LastModuleScene : ModuleSceneBase
        {
            public override ModuleSceneId ModuleSceneId => LastModuleId;
        }

        class Parent : IDisposable
        {
            readonly Action onDispose;

            public Parent(Action onDispose)
            {
                this.onDispose = onDispose;
            }

            public void Dispose()
            {
                onDispose();
            }
        }
    }
}
