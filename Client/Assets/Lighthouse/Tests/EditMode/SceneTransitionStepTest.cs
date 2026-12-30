using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneCamera;
using Lighthouse.Scene.SceneTransitionStep;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Lighthouse.Tests.EditMode
{
    /// <summary>
    /// The steps that run the main scenes first and the module scenes after them.
    /// </summary>
    public class SceneTransitionStepTest
    {
        static readonly ISceneTransitionStep[] Steps = { new LoadSceneGroupStep(), new UnloadSceneGroupStep(), new EnterSceneStep(), new LeaveSceneStep() };

        [UnityTest]
        public IEnumerator Step_LeavesTheModuleScenesAlone_WhenTheTransitionHasEndedInTheMeantime(
            [ValueSource(nameof(Steps))] ISceneTransitionStep step, [Values] bool hasEnded) => UniTask.ToCoroutine(async () =>
        {
            using var transition = new CancellationTokenSource();
            var calls = new List<string>();
            var mainSceneManager = new MainSceneManager(async () =>
            {
                await UniTask.Yield();
                calls.Add("Main");
                if (hasEnded)
                {
                    transition.Cancel();
                }
            });
            var moduleSceneManager = new ModuleSceneManager(() =>
            {
                calls.Add("Module");
                return UniTask.CompletedTask;
            });
            var context = new SceneTransitionContext(null, default, default, null, null, null, mainSceneManager, moduleSceneManager, null);

            var isCancelled = false;
            try
            {
                await step.Run(context, transition.Token);
            }
            catch (OperationCanceledException)
            {
                isCancelled = true;
            }

            Assert.AreEqual(hasEnded, isCancelled);
            CollectionAssert.AreEqual(hasEnded ? new[] { "Main" } : new[] { "Main", "Module" }, calls);
        });

        class MainSceneManager : IMainSceneManager
        {
            readonly Func<UniTask> call;

            public MainSceneManager(Func<UniTask> call)
            {
                this.call = call;
            }

            public void SetEnqueueParentLifetimeScope(Func<IDisposable> e) { }
            public UniTask Load(ISceneTransitionContext c)
            {
                return call();
            }

            public UniTask Unload(ISceneTransitionContext c)
            {
                return call();
            }

            public UniTask Enter(ISceneTransitionContext c, CancellationToken ct)
            {
                return call();
            }

            public UniTask Leave(ISceneTransitionContext c, CancellationToken ct)
            {
                return call();
            }

            public void ResetInAnimation(ISceneTransitionContext c) { }
            public UniTask PlayInAnimation(ISceneTransitionContext c)
            {
                return UniTask.CompletedTask;
            }

            public UniTask PlayOutAnimation(ISceneTransitionContext c)
            {
                return UniTask.CompletedTask;
            }

            public UniTask SaveSceneState(ISceneTransitionContext c, CancellationToken ct)
            {
                return UniTask.CompletedTask;
            }

            public ISceneCamera[] GetSceneCameraList(SceneTransitionDiff d)
            {
                return Array.Empty<ISceneCamera>();
            }

            public void InitializeCanvas(ISceneTransitionContext c) { }
            public void OnSceneTransitionFinished(ISceneTransitionContext c) { }
            public UniTask PreReboot()
            {
                return UniTask.CompletedTask;
            }
        }

        class ModuleSceneManager : IModuleSceneManager
        {
            readonly Func<UniTask> call;

            public ModuleSceneManager(Func<UniTask> call)
            {
                this.call = call;
            }

            public void SetEnqueueParentLifetimeScope(Func<IDisposable> e) { }
            public UniTask Load(ISceneTransitionContext c)
            {
                return call();
            }

            public UniTask Unload(ISceneTransitionContext c)
            {
                return call();
            }

            public UniTask Enter(ISceneTransitionContext c, CancellationToken ct)
            {
                return call();
            }

            public UniTask Leave(ISceneTransitionContext c, CancellationToken ct)
            {
                return call();
            }

            public void ResetAnimation(ISceneTransitionContext c) { }
            public UniTask PlayInAnimation(ISceneTransitionContext c)
            {
                return UniTask.CompletedTask;
            }

            public UniTask PlayOutAnimation(ISceneTransitionContext c)
            {
                return UniTask.CompletedTask;
            }

            public ISceneCamera[] GetSceneCameraList(ModuleSceneId[] ids)
            {
                return Array.Empty<ISceneCamera>();
            }

            public void InitializeCanvas(ISceneTransitionContext c) { }
            public void OnSceneTransitionFinished(ISceneTransitionContext c) { }
            public UniTask PreReboot()
            {
                return UniTask.CompletedTask;
            }
        }
    }
}
