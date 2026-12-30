using System;
using System.Collections;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Object = UnityEngine.Object;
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

        [Test]
        public void NothingToPlay_EndsAtOnce([Values] bool hasList)
        {
            using var player = new LHAnimationClipPlayer(null, hasList ? Array.Empty<AnimationClip>() : null);

            player.ResetAnimation();
            Assert.IsTrue(player.PlayAnimationAsync(true, true).Status.IsCompleted());
            player.Skip();
            player.Stop();
        }

#if UNITY_EDITOR
        [Test]
        public void Component_GetsTheAnimatorOfItsObjectWhenItIsAdded([Values(typeof(LHAnimationClipPlayerComponent), typeof(LHTransitionAnimator))] Type type)
        {
            var animator = Root.AddComponent<Animator>();
            var component = Root.AddComponent(type);

            // The Editor calls it when a component is added in Edit Mode.
            component.SendMessage("Reset");

            Assert.AreSame(animator, new UnityEditor.SerializedObject(component).FindProperty("animator").objectReferenceValue);
        }
#endif

        Vector2 Position => Root.transform.Find("Target").localPosition;
    }
}
