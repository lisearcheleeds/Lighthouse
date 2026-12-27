using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LighthouseExtends.Animation
{
    /// <summary>
    /// MonoBehaviour wrapper for LHAnimationClipPlayer.
    /// Configures Animator and AnimationClips in the Inspector; the internal player is lazily initialized on first use.
    /// </summary>
    public class LHAnimationClipPlayerComponent : MonoBehaviour, ILHAnimationClipPlayer
    {
        [Tooltip("The Animator on this GameObject is used when this is empty.")]
        [SerializeField] Animator animator;
        [SerializeField] AnimationClip[] animationClips;

        LHAnimationClipPlayer animationClipPlayer;

        public void PlayAnimation(bool isRestart, bool isEndEvaluate, Action onComplete)
        {
            InitializeIfNeeded();
            animationClipPlayer.PlayAnimation(isRestart, isEndEvaluate, onComplete);
        }

        public UniTask PlayAnimationAsync(bool isRestart, bool isEndEvaluate)
        {
            InitializeIfNeeded();
            return animationClipPlayer.PlayAnimationAsync(isRestart, isEndEvaluate);
        }

        public void ResetAnimation()
        {
            InitializeIfNeeded();
            animationClipPlayer.ResetAnimation();
        }

        public void Stop()
        {
            InitializeIfNeeded();
            animationClipPlayer.Stop();
        }

        public void Skip()
        {
            InitializeIfNeeded();
            animationClipPlayer.Skip();
        }

        void InitializeIfNeeded()
        {
            if (animationClipPlayer == null)
            {
                animationClipPlayer = new LHAnimationClipPlayer(animator, animationClips, this);
            }
        }

        void OnDestroy()
        {
            animationClipPlayer?.Dispose();
        }
    }
}