using LighthouseExtends.InputLayer;
using UnityEngine.InputSystem;

namespace LighthouseExtends.ScreenWindow
{
    // Receives the close action and pointer presses (for focus).
    //
    // BlocksAllInput is false, so input below (e.g. world input) is not blocked.
    // While a modal layer (BlocksAllInput = true) is above, input does not reach this layer,
    // so windows cannot be touched while a modal is open.
    //
    // Note: opening a window from code while a modal is shown pushes this layer above the modal
    // (InputLayer is ordered by push time). Callers must not Open while a modal is shown.
    public sealed class ScreenWindowInputLayer : IInputLayer
    {
        readonly ScreenWindowInputSettings settings;
        readonly IScreenWindowManager manager;

        public ScreenWindowInputLayer(ScreenWindowInputSettings settings, IScreenWindowManager manager)
        {
            this.settings = settings;
            this.manager = manager;
        }

        public bool BlocksAllInput
        {
            get
            {
                return false;
            }
        }

        public bool OnActionStarted(InputAction.CallbackContext callbackContext)
        {
            return false;
        }

        public bool OnActionPerformed(InputAction.CallbackContext callbackContext)
        {
            if (callbackContext.action.id == settings.CloseAction.id)
            {
                // Close the frontmost window. If none, pass it to the layers below.
                return manager.CloseFocusedWindow();
            }

            foreach (var pressAction in settings.PointerPressActions)
            {
                if (callbackContext.action.id != pressAction.id)
                {
                    continue;
                }

                // Only resolve focus; do not consume (the click still reaches its normal handlers).
                // Presses over a window hit the window background's raycastTarget, so world input below
                // rejects them with IsPointerOverGameObject and they are not handled twice.
                if (callbackContext.control.device is Pointer pointerDevice)
                {
                    manager.FocusAtScreenPosition(pointerDevice.position.ReadValue());
                }

                return false;
            }

            return false;
        }

        public bool OnActionCanceled(InputAction.CallbackContext callbackContext)
        {
            return false;
        }
    }
}
