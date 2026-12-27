using UnityEngine.InputSystem;

namespace LighthouseExtends.InputLayer
{
    /// <summary>
    /// Represents a single layer in the input stack. Returning true from a callback marks the input as consumed.
    /// </summary>
    public interface IInputLayer
    {
        /// <summary>
        /// While true, nothing reaches the lower layers regardless of the return value, except the canceled
        /// of an action whose started or performed they have already received.
        /// </summary>
        bool BlocksAllInput { get; }

        bool OnActionStarted(InputAction.CallbackContext callbackContext);

        bool OnActionPerformed(InputAction.CallbackContext callbackContext);

        /// <summary>
        /// Always called with the canceled of an action whose started or performed this layer received, even if an upper layer
        /// consumed the event or blocks all input. Not called after the layer is popped.
        /// A layer that starts something on release has to expect this call while an upper layer blocks all input.
        /// The Input System sends no canceled after the performed of a Tap, SlowTap or MultiTap, and none for a PassThrough action.
        /// A layer that misses this performed receives the next canceled of the action, if there is one.
        /// </summary>
        bool OnActionCanceled(InputAction.CallbackContext callbackContext);
    }
}
