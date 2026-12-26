using System.Collections;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LighthouseExtends.Animation.Tests.PlayMode
{
    public class LHAnimationClipPlayerTest : AnimationTestBase
    {
        [UnityTest]
        public IEnumerator Clips_ArePlayedAtTheSameTime() => UniTask.ToCoroutine(async () =>
        {
            using var player = new LHAnimationClipPlayer(Root.AddComponent<Animator>(), new[] { CreateClip(1f, 2f), CreateClip(3f, 4f, property: "localPosition.y") });
            player.ResetAnimation();
            Assert.AreEqual(new Vector2(1f, 3f), Position);

            var task = player.PlayAnimationAsync(true, true).Preserve();
            while (!task.Status.IsCompleted())
            {
                Assert.AreEqual(Position.x + 2f, Position.y, 0.001f);
                await UniTask.Yield();
            }

            Assert.AreEqual(new Vector2(2f, 4f), Position);
        });

        [UnityTest]
        public IEnumerator Clips_EndAtTheirLastFrame([Values] bool isLoop) => UniTask.ToCoroutine(async () =>
        {
            // New clips of the Animation window have Loop Time.
            using var player = new LHAnimationClipPlayer(
                Root.AddComponent<Animator>(),
                new[] { CreateClip(1f, 2f, isLoop: isLoop), CreateClip(3f, 4f, 2f * ClipSeconds, "localPosition.y", isLoop) });

            await InTime(player.PlayAnimationAsync(true, true));
            Assert.AreEqual(2f, Position.x, 0.001f);
            Assert.AreEqual(4f, Position.y, 0.001f);

            player.ResetAnimation();
            Assert.AreEqual(new Vector2(1f, 3f), Position);

            player.Skip();
            Assert.AreEqual(2f, Position.x, 0.001f);
            Assert.AreEqual(4f, Position.y, 0.001f);
        });

        public enum Call
        {
            ResetAnimation,
            PlayAnimation,
            Stop,
            Skip
        }

        [UnityTest]
        public IEnumerator Play_EndsNormallyWithTheNextCall([Values] Call next) => UniTask.ToCoroutine(async () =>
        {
            using var player = new LHAnimationClipPlayer(Root.AddComponent<Animator>(), new[] { CreateClip(1f, 2f, 60f) });
            var completed = 0;
            player.PlayAnimation(true, true, () => completed++);
            var task = player.PlayAnimationAsync(true, true);
            await UniTask.DelayFrame(2);
            Assert.AreEqual(1, completed);

            switch (next)
            {
                case Call.ResetAnimation:
                    player.ResetAnimation();
                    break;
                case Call.PlayAnimation:
                    player.PlayAnimation(true, true, () => completed++);
                    break;
                case Call.Stop:
                    player.Stop();
                    break;
                default:
                    player.Skip();
                    break;
            }

            await InTime(task);
            Assert.AreEqual(1, completed);
        });

        [UnityTest]
        public IEnumerator EmptySlots_AreSkipped() => UniTask.ToCoroutine(async () =>
        {
            using var player = new LHAnimationClipPlayer(Root.AddComponent<Animator>(), new[] { null, CreateClip(1f, 2f) });

            await InTime(player.PlayAnimationAsync(true, true));

            Assert.AreEqual(2f, X, 0.001f);
        });

        [UnityTest]
        public IEnumerator NothingToPlay_EndsAtOnce([Values(null, 0, 1)] int? emptySlots) => UniTask.ToCoroutine(async () =>
        {
            using var player = new LHAnimationClipPlayer(null, emptySlots == null ? null : new AnimationClip[emptySlots.Value]);

            player.ResetAnimation();
            Assert.IsTrue(player.PlayAnimationAsync(true, true).Status.IsCompleted());
            player.Skip();
            player.Stop();
            await UniTask.CompletedTask;
        });

        [UnityTest]
        public IEnumerator Animator_ThatIsDestroyed_EndsThePlay([Values] bool isPlaying) => UniTask.ToCoroutine(async () =>
        {
            var animator = Root.AddComponent<Animator>();
            using var player = new LHAnimationClipPlayer(animator, new[] { CreateClip(1f, 2f) });
            player.ResetAnimation();
            var task = isPlaying ? player.PlayAnimationAsync(true, true) : UniTask.CompletedTask;

            Object.Destroy(animator);
            await UniTask.Yield();
            await InTime(task);

            player.ResetAnimation();
            Assert.IsTrue(player.PlayAnimationAsync(true, true).Status.IsCompleted());
            player.Skip();
            player.Stop();
        });

        [UnityTest]
        public IEnumerator Component_WithoutAnimator_UsesTheOneOnItsObject([Values] bool hasOne) => UniTask.ToCoroutine(async () =>
        {
            if (hasOne)
            {
                Root.AddComponent<Animator>();
            }
            else
            {
                LogAssert.Expect(LogType.Error, new Regex("No Animator to play 'From1To2' with"));
            }

            var player = Root.AddComponent<LHAnimationClipPlayerComponent>();
            SetField(player, "animationClips", new[] { CreateClip(1f, 2f) });

            await InTime(player.PlayAnimationAsync(true, true));
            player.Skip();

            Assert.AreEqual(hasOne ? 2f : 0f, X, 0.001f);
        });

        [UnityTest]
        public IEnumerator Component_WithAnAssignedAnimator_UsesThatOne() => UniTask.ToCoroutine(async () =>
        {
            // The one on the object itself does not know the path of the clip.
            var owner = new GameObject("Owner", typeof(Animator));
            owner.transform.SetParent(Root.transform);
            var player = owner.AddComponent<LHAnimationClipPlayerComponent>();
            SetField(player, "animator", Root.AddComponent<Animator>());
            SetField(player, "animationClips", new[] { CreateClip(1f, 2f) });

            await InTime(player.PlayAnimationAsync(true, true));

            Assert.AreEqual(2f, X, 0.001f);
        });

        Vector2 Position => Root.transform.Find("Target").localPosition;
    }
}
