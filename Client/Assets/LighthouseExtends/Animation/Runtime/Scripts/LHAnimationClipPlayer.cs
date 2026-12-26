using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace LighthouseExtends.Animation
{
    /// <summary>
    /// Non-MonoBehaviour AnimationClip player backed by a PlayableGraph.
    /// Supports cancellable async playback and end-frame evaluation via isEndEvaluate; call Dispose to release the graph.
    /// </summary>
    public sealed class LHAnimationClipPlayer : ILHAnimationClipPlayer, IAnimationClipSource, IDisposable
    {
        readonly Animator animator;
        readonly AnimationClip[] animationClips;

        PlayableGraph playableGraph;

        CancellationTokenSource playCts;

        public LHAnimationClipPlayer(Animator animator, AnimationClip[] animationClips) : this(animator, animationClips, null)
        {
        }

        /// <summary>
        /// For a component: takes the Animator on the same GameObject when none is assigned.
        /// </summary>
        internal LHAnimationClipPlayer(Animator animator, AnimationClip[] animationClips, Component owner)
        {
            this.animator = animator == null && owner != null ? owner.GetComponent<Animator>() : animator;
            this.animationClips = animationClips;

            var clip = animationClips?.FirstOrDefault(x => x != null);
            if (clip != null && this.animator == null)
            {
                Debug.LogError($"[LHAnimationClipPlayer] No Animator to play '{clip.name}' with. Assign an Animator, or add one to the GameObject of the component.", owner);
            }
        }

        public void PlayAnimation(bool isRestart, bool isEndEvaluate, Action onComplete)
        {
            PlayAnimationInner().Forget();

            async UniTask PlayAnimationInner()
            {
                await PlayAnimationAsync(isRestart, isEndEvaluate);
                onComplete?.Invoke();
            }
        }

        public async UniTask PlayAnimationAsync(bool isRestart, bool isEndEvaluate)
        {
            SetupContent();

            if (!CanPlay())
            {
                return;
            }

            CancelCurrentPlay();

            var cts = new CancellationTokenSource();
            playCts = cts;
            var token = cts.Token;

            try
            {
                if (isRestart)
                {
                    ResetAnimationInternal();
                }

                animator.enabled = true;
                playableGraph.Play();

                await UniTask.WaitUntil(() => !playableGraph.IsValid() || playableGraph.IsDone(), cancellationToken: token);

                if (!CanPlay())
                {
                    return;
                }

                if (isEndEvaluate && !token.IsCancellationRequested && ReferenceEquals(playCts, cts))
                {
                    SetToEnd(ref playableGraph);
                    playableGraph.Evaluate();
                }
                animator.enabled = false;
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                var isCurrent = ReferenceEquals(playCts, cts);
                if (isCurrent)
                {
                    if (playableGraph.IsValid())
                    {
                        playableGraph.Stop();
                    }

                    playCts = null;
                }

                cts.Dispose();
            }
        }

        public void ResetAnimation()
        {
            SetupContent();
            Stop();
            ResetAnimationInternal();
        }

        public void Stop()
        {
            CancelCurrentPlay();

            if (playableGraph.IsValid())
            {
                playableGraph.Stop();
            }
        }

        public void Skip()
        {
            SetupContent();
            CancelCurrentPlay();

            if (CanPlay())
            {
                animator.enabled = true;

                SetToEnd(ref playableGraph);
                playableGraph.Evaluate();
                playableGraph.Stop();

                animator.enabled = false;
            }
        }

        public void Dispose()
        {
            CancelCurrentPlay();
            if (playableGraph.IsValid())
            {
                playableGraph.Destroy();
            }
        }

        void IAnimationClipSource.GetAnimationClips(List<AnimationClip> results)
        {
            if (animationClips != null)
            {
                results.AddRange(animationClips);
            }
        }

        void CancelCurrentPlay()
        {
            if (playCts == null)
            {
                return;
            }

            var cts = playCts;
            playCts = null;
            cts.Cancel();
        }

        // Not without a clip, and not without an Animator. The Animator can also have been destroyed in the meantime.
        bool CanPlay()
        {
            return playableGraph.IsValid() && animator != null;
        }

        void SetupContent()
        {
            if (!playableGraph.IsValid() && animator != null)
            {
                CreatePlayableGraph(ref playableGraph, animator, animationClips);
            }
        }

        void ResetAnimationInternal()
        {
            if (!CanPlay())
            {
                return;
            }

            animator.enabled = true;

            SetTime(ref playableGraph, 0);
            playableGraph.Evaluate();

            animator.enabled = false;
        }

        static void CreatePlayableGraph(ref PlayableGraph playableGraph, Animator animator, AnimationClip[] animationClips)
        {
            // A slot in the Inspector can be empty.
            var clips = animationClips?.Where(x => x != null).ToArray();
            if (clips == null || clips.Length == 0)
            {
                return;
            }

            if (!playableGraph.IsValid())
            {
                playableGraph = PlayableGraph.Create(animator.transform.name);
            }

            var mixer = AnimationMixerPlayable.Create(playableGraph, clips.Length);
            var duration = 0f;

            for (var i = 0; i < clips.Length; i++)
            {
                var clip = clips[i];
                var playable = AnimationClipPlayable.Create(playableGraph, clip);
                mixer.ConnectInput(i, playable, 0, 1);
                duration = clip.length > duration ? clip.length : duration;
            }

            mixer.SetDuration(duration);
            AnimationPlayableOutput.Create(playableGraph, "output", animator).SetSourcePlayable(mixer);
            playableGraph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);
        }

        static void SetToEnd(ref PlayableGraph graph)
        {
            SetTime(ref graph, float.MaxValue);

            // A clip with Loop Time is at its first frame again when its end is reached. It has to stop just before.
            var root = graph.GetRootPlayable(0);
            for (var i = 0; i < root.GetInputCount(); i++)
            {
                var playable = root.GetInput(i);
                var clip = ((AnimationClipPlayable)playable).GetAnimationClip();
                if (clip != null && clip.isLooping)
                {
                    playable.SetTime(clip.length * 0.999999f);
                }
            }
        }

        static void SetTime(ref PlayableGraph graph, float time)
        {
            var root = graph.GetRootPlayable(0);
            root.SetTime(time);
            root.SetDone(false);

            for (var i = 0; i < root.GetInputCount(); i++)
            {
                var playable = root.GetInput(i);
                playable.SetTime(time);
                playable.SetDone(false);
            }
        }
    }
}
