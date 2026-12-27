using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace LighthouseExtends.InputLayer
{
    /// <summary>
    /// Manages the input layer stack. PopLayer(target) allows removal of a specific layer
    /// without requiring it to be at the top of the stack.
    /// </summary>
    public interface IInputLayerController : IDisposable
    {
        /// <summary>
        /// Enables the map. The layer receives every enabled action, also of other maps. Its priority is 0.
        /// </summary>
        void PushLayer(IInputLayer layer, InputActionMap actionMap);

        /// <summary>
        /// Enables only these actions, and the layer receives no others. They can also be a whole InputActionMap.
        /// A layer is above all layers with a lower priority, whichever was pushed last. With the same priority, the last one is on top.
        /// </summary>
        void PushLayer(IInputLayer layer, IEnumerable<InputAction> actions, int priority = 0)
        {
            throw new NotSupportedException($"{GetType().Name} cannot push a layer with single actions.");
        }

        /// <summary>
        /// Removes the layer that was pushed last, whatever its priority is.
        /// </summary>
        void PopLayer();

        void PopLayer(IInputLayer target);
    }
}
