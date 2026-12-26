using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.Animation.Tests.PlayMode
{
    public class LHTransitionAnimatorTest : AnimationTestBase
    {
        const float DelaySeconds = 0.2f;

        LHTransitionAnimator animator;

        [SetUp]
        public void SetUp()
        {
            animator = Root.AddComponent<LHTransitionAnimator>();
        }

        [UnityTest]
        public IEnumerator InAnimation_NoClipsAssigned_CompletesImmediately() => UniTask.ToCoroutine(async () =>
        {
            await animator.InAnimation();
        });

        [UnityTest]
        public IEnumerator OutAnimation_NoClipsAssigned_CompletesImmediately() => UniTask.ToCoroutine(async () =>
        {
            await animator.OutAnimation();
        });

        [Test]
        public void ResetInAnimation_NoClipsAssigned_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => animator.ResetInAnimation());
        }

        [Test]
        public void ResetOutAnimation_NoClipsAssigned_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => animator.ResetOutAnimation());
        }

        [Test]
        public void EndInAnimation_NoClipsAssigned_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => animator.EndInAnimation());
        }

        [Test]
        public void EndOutAnimation_NoClipsAssigned_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => animator.EndOutAnimation());
        }

        [UnityTest]
        public IEnumerator Animation_WithDelay_IsPlayedInRealTime([Values] bool isIn, [Values(0f, 0.01f)] float gameSpeed) => UniTask.ToCoroutine(async () =>
        {
            SetUpClips();
            Time.timeScale = gameSpeed;
            var startedAt = Time.unscaledTime;

            await InTime(isIn ? animator.InAnimation() : animator.OutAnimation());

            Assert.AreEqual(isIn ? 2f : 4f, X, 0.001f);
            Assert.LessOrEqual(DelaySeconds, Time.unscaledTime - startedAt + 0.001f);
        });

        [UnityTest]
        public IEnumerator Animation_WithDelay_IsNotStartedByOneLongFrame([Values] bool isIn) => UniTask.ToCoroutine(async () =>
        {
            SetUpClips();
            Time.maximumDeltaTime = DelaySeconds * 0.25f;
            var calledIn = Time.frameCount;
            var task = isIn ? animator.InAnimation() : animator.OutAnimation();

            Thread.Sleep((int)(DelaySeconds * 2000f));
            await UniTask.WaitWhile(() => X == 0f);

            // The delay is as long as four frames of the maximum length.
            Assert.LessOrEqual(4, Time.frameCount - calledIn);
            await InTime(task);
        });

        public enum Call
        {
            ResetInAnimation,
            InAnimation,
            EndInAnimation,
            ResetOutAnimation,
            OutAnimation,
            EndOutAnimation
        }

        [UnityTest]
        public IEnumerator Animation_WithDelay_IsReplacedByTheNextCall([Values(Call.InAnimation, Call.OutAnimation)] Call first, [Values] Call next) => UniTask.ToCoroutine(async () =>
        {
            SetUpClips();
            var firstTask = Do(first);
            await WaitUnscaled(DelaySeconds * 0.5f);

            var calledAt = Time.unscaledTime;
            var x = X;
            var nextTask = Do(next).Preserve();
            if (next is Call.InAnimation or Call.OutAnimation)
            {
                // Nothing moves before the delay of the second call is over.
                await UniTask.WaitWhile(() => Mathf.Approximately(x, X) && !nextTask.Status.IsCompleted());
                Assert.LessOrEqual(DelaySeconds, Time.unscaledTime - calledAt + 0.001f);
            }

            await InTime(nextTask);
            await InTime(firstTask);

            var end = calledAt + 3f * DelaySeconds;
            while (Time.unscaledTime < end)
            {
                Assert.AreEqual(PositionAfter(next), X, 0.001f);
                await UniTask.Yield();
            }
        });

        [UnityTest]
        public IEnumerator Animation_ThatIsPlaying_IsReplacedByTheNextCall([Values(Call.InAnimation, Call.OutAnimation)] Call first, [Values] Call next) => UniTask.ToCoroutine(async () =>
        {
            // The clips that come first are so long that the test only ends in time when they are stopped.
            SetUpClips(delaySeconds: 0f, clipSeconds: 60f);
            var firstTask = Do(first);
            await WaitUnscaled(ClipSeconds);
            Assert.Less(PositionAfter(first) - 1f, X);
            Assert.Less(X, PositionAfter(first));

            var nextTask = Do(next);
            await InTime(firstTask);

            if (next is not (Call.InAnimation or Call.OutAnimation))
            {
                await WaitUnscaled(ClipSeconds);
                Assert.AreEqual(PositionAfter(next), X, 0.001f);
            }

            Object.Destroy(Root);
            await InTime(nextTask);
        });

        [UnityTest]
        public IEnumerator Animation_EndsWhenTheObjectIsDestroyed([Values] bool isIn, [Values] bool isDelayed) => UniTask.ToCoroutine(async () =>
        {
            SetUpClips(delaySeconds: isDelayed ? 60f : 0f, clipSeconds: 60f);
            var task = isIn ? animator.InAnimation() : animator.OutAnimation();
            await UniTask.Yield();

            Object.Destroy(Root);

            await InTime(task);
        });

        [UnityTest]
        public IEnumerator Animation_WithNegativeDelay_IsPlayedAtOnce([Values] bool isIn) => UniTask.ToCoroutine(async () =>
        {
            SetUpClips(delaySeconds: -1f);

            await InTime(isIn ? animator.InAnimation() : animator.OutAnimation());

            Assert.AreEqual(isIn ? 2f : 4f, X, 0.001f);
        });

        [UnityTest]
        public IEnumerator Animation_WithoutAssignedAnimator_UsesTheOneOnTheSameObject() => UniTask.ToCoroutine(async () =>
        {
            SetUpClips();
            SetField(animator, "animator", null);

            await InTime(animator.InAnimation());
            Assert.AreEqual(2f, X, 0.001f);

            await InTime(animator.OutAnimation());
            Assert.AreEqual(4f, X, 0.001f);
        });

        [UnityTest]
        public IEnumerator Animation_WithoutAnimator_IsReportedAndPlaysNothing() => UniTask.ToCoroutine(async () =>
        {
            SetField(animator, "inAnimationClips", new[] { CreateClip(1f, 2f) });
            LogAssert.Expect(LogType.Error, new Regex("No Animator to play 'From1To2' with"));

            animator.ResetInAnimation();
            await InTime(animator.InAnimation());
            animator.EndInAnimation();

            Assert.AreEqual(0f, X);
        });

#if UNITY_EDITOR
        [Test]
        public void Clips_AreOfferedToTheAnimationWindow()
        {
            SetUpClips();

            var clips = UnityEditor.AnimationUtility.GetAnimationClips(Root);

            CollectionAssert.AreEquivalent(new[] { "From1To2", "From3To4" }, clips.Select(x => x.name));
        }
#endif

        void SetUpClips(float delaySeconds = DelaySeconds, float clipSeconds = ClipSeconds)
        {
            SetField(animator, "animator", Root.AddComponent<Animator>());
            SetField(animator, "inAnimationClips", new[] { CreateClip(1f, 2f, clipSeconds) });
            SetField(animator, "outAnimationClips", new[] { CreateClip(3f, 4f, clipSeconds) });
            SetField(animator, "inDelayMilliSec", (int)(delaySeconds * 1000f));
            SetField(animator, "outDelayMilliSec", (int)(delaySeconds * 1000f));
        }

        UniTask Do(Call call)
        {
            switch (call)
            {
                case Call.InAnimation:
                    return animator.InAnimation();
                case Call.OutAnimation:
                    return animator.OutAnimation();
                case Call.ResetInAnimation:
                    animator.ResetInAnimation();
                    break;
                case Call.EndInAnimation:
                    animator.EndInAnimation();
                    break;
                case Call.ResetOutAnimation:
                    animator.ResetOutAnimation();
                    break;
                default:
                    animator.EndOutAnimation();
                    break;
            }

            return UniTask.CompletedTask;
        }

        static float PositionAfter(Call call)
        {
            return call switch
            {
                Call.ResetInAnimation => 1f,
                Call.InAnimation => 2f,
                Call.EndInAnimation => 2f,
                Call.ResetOutAnimation => 3f,
                _ => 4f
            };
        }
    }
}
