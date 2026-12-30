using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LighthouseExtends.Animation
{
    /// <summary>
    /// Aggregates ILHSceneTransitionAnimator components on child objects and drives them as a unit.
    /// In/OutAnimation are executed in parallel via WhenAll. An animator whose Invoke flag is off does not take part in that call.
    /// When IsAutoCollect is true the animator list is refreshed automatically in OnValidate.
    /// </summary>
    public class LHSceneTransitionAnimatorManager : MonoBehaviour
    {
#pragma warning disable CS0414 // Only read in the editor.
        [SerializeField] bool isAutoCollect = true;
#pragma warning restore CS0414

        [SerializeField] MonoBehaviour[] sceneTransitionAnimatorList;

        public void ResetInAnimation()
        {
            foreach (var sceneTransitionAnimator in GetAnimators().Where(x => x.InvokeResetInAnimation))
            {
                sceneTransitionAnimator.ResetInAnimation();
            }
        }

        public async UniTask InAnimation()
        {
            await UniTask.WhenAll(GetAnimators().Where(x => x.InvokeInAnimation).Select(x => x.InAnimation()));
        }

        public async UniTask OutAnimation()
        {
            await UniTask.WhenAll(GetAnimators().Where(x => x.InvokeOutAnimation).Select(x => x.OutAnimation()));
        }

        public void CollectAnimators()
        {
            var beforeCount = sceneTransitionAnimatorList?.Length ?? 0;
            sceneTransitionAnimatorList = GetComponentsInChildren<MonoBehaviour>()
                .Where(x => x is ILHSceneTransitionAnimator)
                .ToArray();

            if (beforeCount != sceneTransitionAnimatorList.Length)
            {
                Debug.Log($"[LHSceneTransitionAnimatorManager] Collected ILHSceneTransitionAnimator: {sceneTransitionAnimatorList.Length}");
            }
        }

        // Without the ones that have been destroyed since they were collected.
        IEnumerable<ILHSceneTransitionAnimator> GetAnimators()
        {
            return sceneTransitionAnimatorList.Where(x => x != null).Cast<ILHSceneTransitionAnimator>();
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            if (isAutoCollect)
            {
                CollectAnimators();
            }
        }
#endif
    }
}
