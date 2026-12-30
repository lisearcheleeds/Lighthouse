using LighthouseExtends.UIComponent.ExclusiveInput;
using LighthouseExtends.UIComponent.InputBlocker;
using UnityEngine.EventSystems;

namespace LighthouseExtends.UIComponent.Button
{
    public class LHButton : UnityEngine.UI.Button
    {
        // The press was accepted and can still end in a click. This outlives holding the pointer:
        // the pointer is given back on release, and the click arrives right after it.
        bool isUsing;
        int currentPointerId;

        public override void OnPointerDown(PointerEventData eventData)
        {
            var service = ExclusiveInputService.Instance;
            if (service != null && !service.TryUsePointerId(eventData.pointerId))
            {
                return;
            }

            isUsing = true;
            currentPointerId = eventData.pointerId;
            base.OnPointerDown(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);

            // A press that turned into a drag ends here, without a click or an exit.
            ExclusiveInputService.Instance?.ReleasePointerId(eventData.pointerId);
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            if (!isUsing)
            {
                return;
            }

            base.OnPointerClick(eventData);
            Release();
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            base.OnPointerExit(eventData);

            if (isUsing)
            {
                Release();
            }
        }

        // Keys and gamepads press the selected button without a raycast, also during a scene transition.
        public override void OnSubmit(BaseEventData eventData)
        {
            if (!LHInputBlocker.IsBlocking(this))
            {
                base.OnSubmit(eventData);
            }
        }

        // Selectable calls this when it drops the pressed state without a pointer event:
        // the button was hidden or destroyed, or the application lost focus. No pointer event may follow.
        protected override void InstantClearState()
        {
            base.InstantClearState();

            if (isUsing)
            {
                Release();
            }
        }

        void OnApplicationPause(bool pause)
        {
            if (!pause || !isUsing)
            {
                return;
            }

            InstantClearState();
        }

        void Release()
        {
            ExclusiveInputService.Instance?.ReleasePointerId(currentPointerId);
            isUsing = false;
        }
    }
}
