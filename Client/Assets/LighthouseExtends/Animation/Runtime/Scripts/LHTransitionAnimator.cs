using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LighthouseExtends.Animation
{
    /// <summary>
    /// MonoBehaviour that manages In and Out animations via separate LHAnimationClipPlayers.
    /// Supports per-direction start delay and stops the opposing player before each playback to ensure mutual exclusivity.
    /// The delay is counted in unscaled time, like the clips. Every call ends a start that is still delayed, so the last call decides what is played.
    /// </summary>
    public class LHTransitionAnimator : MonoBehaviour, ILHTransitionAnimator, IAnimationClipSource
    {
        [SerializeField] Animator animator;
        [SerializeField] AnimationClip[] inAnimationClips;
        [SerializeField] int inDelayMilliSec;
        [SerializeField] AnimationClip[] outAnimationClips;
        [SerializeField] int outDelayMilliSec;

        LHAnimationClipPlayer inAnimationClipPlayer;
        LHAnimationClipPlayer outAnimationClipPlayer;

        CancellationTokenSource delayCancellationTokenSource;

#if UNITY_EDITOR
        void Reset()
        {
            animator = GetComponent<Animator>();
        }
#endif

        void Prepare()
        {
            CancelDelay();

            if (inAnimationClipPlayer == null && inAnimationClips != null)
            {
                inAnimationClipPlayer = new LHAnimationClipPlayer(animator, inAnimationClips);
            }

            if (outAnimationClipPlayer == null && outAnimationClips != null)
            {
                outAnimationClipPlayer = new LHAnimationClipPlayer(animator, outAnimationClips);
            }
        }

        public void ResetInAnimation()
        {
            Prepare();

            if (inAnimationClipPlayer == null)
            {
                return;
            }

            if (outAnimationClipPlayer != null)
            {
                outAnimationClipPlayer.Stop();
            }

            inAnimationClipPlayer.ResetAnimation();
        }

        public async UniTask InAnimation()
        {
            Prepare();

            if (inAnimationClipPlayer == null)
            {
                return;
            }

            if (outAnimationClipPlayer != null)
            {
                outAnimationClipPlayer.Stop();
            }

            if (await WaitForDelay(inDelayMilliSec))
            {
                await inAnimationClipPlayer.PlayAnimationAsync(true, true);
            }
        }

        public void EndInAnimation()
        {
            Prepare();

            if (inAnimationClipPlayer == null)
            {
                return;
            }

            if (outAnimationClipPlayer != null)
            {
                outAnimationClipPlayer.Stop();
            }

            inAnimationClipPlayer.Skip();
        }

        public void ResetOutAnimation()
        {
            Prepare();

            if (outAnimationClipPlayer == null)
            {
                return;
            }

            if (inAnimationClipPlayer != null)
            {
                inAnimationClipPlayer.Stop();
            }

            outAnimationClipPlayer.ResetAnimation();
        }

        public async UniTask OutAnimation()
        {
            Prepare();

            if (outAnimationClipPlayer == null)
            {
                return;
            }

            if (inAnimationClipPlayer != null)
            {
                inAnimationClipPlayer.Stop();
            }

            if (await WaitForDelay(outDelayMilliSec))
            {
                await outAnimationClipPlayer.PlayAnimationAsync(true, true);
            }
        }

        public void EndOutAnimation()
        {
            Prepare();

            if (outAnimationClipPlayer == null)
            {
                return;
            }

            if (inAnimationClipPlayer != null)
            {
                inAnimationClipPlayer.Stop();
            }

            outAnimationClipPlayer.Skip();
        }

        void IAnimationClipSource.GetAnimationClips(List<AnimationClip> results)
        {
            if (inAnimationClips != null)
            {
                results.AddRange(inAnimationClips);
            }

            if (outAnimationClips != null)
            {
                results.AddRange(outAnimationClips);
            }
        }

        /// <summary>
        /// Returns false when another call has come in the meantime, or when this object has been destroyed.
        /// </summary>
        async UniTask<bool> WaitForDelay(int delayMilliSec)
        {
            if (delayMilliSec <= 0)
            {
                return true;
            }

            using var cancellationTokenSource = new CancellationTokenSource();
            delayCancellationTokenSource = cancellationTokenSource;

            var remainingSeconds = delayMilliSec * 0.001f;
            while (0f < remainingSeconds)
            {
                if (await UniTask.NextFrame(cancellationTokenSource.Token).SuppressCancellationThrow())
                {
                    return false;
                }

                // Limited like Time.deltaTime. The frame in which a scene appears can be so long that it would use up the whole delay.
                remainingSeconds -= Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
            }

            delayCancellationTokenSource = null;
            return true;
        }

        void CancelDelay()
        {
            var cancellationTokenSource = delayCancellationTokenSource;
            delayCancellationTokenSource = null;
            cancellationTokenSource?.Cancel();
        }

        void OnDestroy()
        {
            CancelDelay();
            inAnimationClipPlayer?.Dispose();
            outAnimationClipPlayer?.Dispose();
        }
    }
}
