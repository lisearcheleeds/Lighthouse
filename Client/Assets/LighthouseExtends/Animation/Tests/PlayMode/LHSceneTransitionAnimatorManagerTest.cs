using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.Animation.Tests.PlayMode
{
    public class LHSceneTransitionAnimatorManagerTest : AnimationTestBase
    {
        static readonly List<string> Calls = new();

        LHSceneTransitionAnimatorManager manager;

        [SetUp]
        public void SetUp()
        {
            Calls.Clear();
            AddAnimator("All", true, true, true);
            AddAnimator("NoReset", false, true, true);
            AddAnimator("NoIn", true, false, true);
            AddAnimator("NoOut", true, true, false);
            manager = Root.AddComponent<LHSceneTransitionAnimatorManager>();
            manager.CollectAnimators();
        }

        [UnityTest]
        public IEnumerator Calls_LeaveOutTheAnimatorsWhoseFlagIsOff() => UniTask.ToCoroutine(async () =>
        {
            manager.ResetInAnimation();
            await manager.InAnimation();
            await manager.OutAnimation();

            CollectionAssert.AreEqual(
                new[]
                {
                    "All.ResetInAnimation", "NoIn.ResetInAnimation", "NoOut.ResetInAnimation",
                    "All.InAnimation", "NoReset.InAnimation", "NoOut.InAnimation",
                    "All.OutAnimation", "NoReset.OutAnimation", "NoIn.OutAnimation"
                },
                Calls);
        });

        [UnityTest]
        public IEnumerator Calls_LeaveOutTheAnimatorsThatHaveBeenDestroyed() => UniTask.ToCoroutine(async () =>
        {
            Object.Destroy(Root.transform.Find("All").gameObject);
            await UniTask.Yield();

            manager.ResetInAnimation();
            await manager.InAnimation();
            await manager.OutAnimation();

            Assert.AreEqual(6, Calls.Count);
            Assert.IsFalse(Calls.Any(x => x.StartsWith("All.")));
        });

        [Test]
        public void Flags_AreOnByDefault()
        {
            var animator = Root.AddComponent<LHSceneTransitionAnimator>();

            Assert.IsTrue(animator.InvokeResetInAnimation);
            Assert.IsTrue(animator.InvokeInAnimation);
            Assert.IsTrue(animator.InvokeOutAnimation);
        }

        void AddAnimator(string name, bool invokeResetInAnimation, bool invokeInAnimation, bool invokeOutAnimation)
        {
            var child = new GameObject(name);
            child.transform.SetParent(Root.transform);
            var animator = child.AddComponent<RecordingAnimator>();
            animator.InvokeResetInAnimation = invokeResetInAnimation;
            animator.InvokeInAnimation = invokeInAnimation;
            animator.InvokeOutAnimation = invokeOutAnimation;
        }

        class RecordingAnimator : MonoBehaviour, ILHSceneTransitionAnimator
        {
            public bool InvokeResetInAnimation { get; set; }
            public bool InvokeInAnimation { get; set; }
            public bool InvokeOutAnimation { get; set; }

            public void ResetInAnimation()
            {
                Record(nameof(ResetInAnimation));
            }

            public UniTask InAnimation()
            {
                Record(nameof(InAnimation));
                return UniTask.CompletedTask;
            }

            public void EndInAnimation()
            {
                Record(nameof(EndInAnimation));
            }

            public void ResetOutAnimation()
            {
                Record(nameof(ResetOutAnimation));
            }

            public UniTask OutAnimation()
            {
                Record(nameof(OutAnimation));
                return UniTask.CompletedTask;
            }

            public void EndOutAnimation()
            {
                Record(nameof(EndOutAnimation));
            }

            void Record(string call)
            {
                Calls.Add($"{gameObject.name}.{call}");
            }
        }
    }
}
