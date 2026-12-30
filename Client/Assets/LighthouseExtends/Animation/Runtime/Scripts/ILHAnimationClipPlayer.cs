using System;
using Cysharp.Threading.Tasks;

namespace LighthouseExtends.Animation
{
    /// <summary>
    /// Interface for an AnimationClip player. Supports synchronous and asynchronous playback
    /// as well as reset, stop, and skip operations.
    /// Every call ends a play that is still running. That play ends normally: onComplete is called, and the task completes without an exception.
    /// </summary>
    public interface ILHAnimationClipPlayer
    {
        public void PlayAnimation(bool isRestart, bool isEndEvaluate, Action onComplete);
        public UniTask PlayAnimationAsync(bool isRestart, bool isEndEvaluate);
        public void ResetAnimation();
        public void Stop();
        public void Skip();
    }
}