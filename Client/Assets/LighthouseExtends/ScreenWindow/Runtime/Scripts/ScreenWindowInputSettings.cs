using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace LighthouseExtends.ScreenWindow
{
    // Input actions passed to the InputLayer. The product supplies them through ScreenWindowInstaller,
    // so this package does not depend on the product's InputActions.
    public sealed class ScreenWindowInputSettings
    {
        public ScreenWindowInputSettings(InputAction closeAction, IReadOnlyList<InputAction> pointerPressActions)
        {
            CloseAction = closeAction;
            PointerPressActions = pointerPressActions;
        }

        public InputAction CloseAction { get; }

        // Pointer press actions used for focus (e.g. left and right click).
        public IReadOnlyList<InputAction> PointerPressActions { get; }

        // The map required by PushLayer, taken from the close action.
        // Pushing enables the whole map.
        public InputActionMap ActionMap
        {
            get
            {
                return CloseAction.actionMap;
            }
        }
    }
}
