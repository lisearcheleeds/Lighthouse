using System;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LighthouseExtends.Animation.Tests.PlayMode
{
    /// <summary>
    /// A GameObject with a child whose position is moved by the clips of a test.
    /// </summary>
    public abstract class AnimationTestBase
    {
        protected const float ClipSeconds = 0.05f;

        protected GameObject Root { get; private set; }

        Transform target;
        float timeScale;
        float maximumDeltaTime;

        protected float X => target.localPosition.x;

        [SetUp]
        public void CreateObjects()
        {
            timeScale = Time.timeScale;
            maximumDeltaTime = Time.maximumDeltaTime;
            Root = new GameObject("TestAnimator");
            target = new GameObject("Target").transform;
            target.SetParent(Root.transform);
        }

        [TearDown]
        public void DestroyObjects()
        {
            Time.timeScale = timeScale;
            Time.maximumDeltaTime = maximumDeltaTime;
            Object.Destroy(Root);
        }

        // Moves the child from one position to another one.
        protected static AnimationClip CreateClip(float from, float to, float seconds = ClipSeconds, string property = "localPosition.x", bool isLoop = false)
        {
            var clip = new AnimationClip { name = $"From{from}To{to}" };
#if UNITY_EDITOR
            var binding = UnityEditor.EditorCurveBinding.FloatCurve("Target", typeof(Transform), property);
            UnityEditor.AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Linear(0f, from, seconds, to));
            var settings = UnityEditor.AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = isLoop;
            UnityEditor.AnimationUtility.SetAnimationClipSettings(clip, settings);
#endif
            return clip;
        }

        protected static void SetField(Component component, string name, object value)
        {
            for (var type = component.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    field.SetValue(component, value);
                    return;
                }
            }

            throw new ArgumentException($"{component.GetType().Name} has no field '{name}'.");
        }

        // In real time, so that a test also ends when the game time stands still.
        protected static UniTask InTime(UniTask task)
        {
            return task.Timeout(TimeSpan.FromSeconds(5), DelayType.Realtime);
        }

        protected static UniTask WaitUnscaled(float seconds)
        {
            return UniTask.Delay(TimeSpan.FromSeconds(seconds), DelayType.UnscaledDeltaTime);
        }
    }
}
