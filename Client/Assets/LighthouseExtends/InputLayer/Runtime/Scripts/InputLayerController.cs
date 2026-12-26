using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;

namespace LighthouseExtends.InputLayer
{
    /// <summary>
    /// Implements IInputLayerController. Subscribes to all actions in the InputActionAsset and dispatches
    /// from the top of the stack downward, stopping on consumption or BlocksAllInput.
    /// Below that point, canceled still goes to the layers that received the started or performed of the same action.
    /// An ActionMap is disabled on Pop only when no remaining layer references it.
    /// </summary>
    public class InputLayerController : IInputLayerController, IDisposable
    {
        readonly InputActionAsset inputActionAsset;

        readonly List<LayerEntry> layerStack = new();

        // The maps of the layers popped while canceled is being dispatched. They are disabled after the dispatch:
        // disabling a map resets its actions, and the context that the remaining layers read would point to another action.
        readonly List<InputActionMap> mapsToDisable = new();
        int canceledDispatchDepth;
        int pushCount;

        class LayerEntry
        {
            // The actions whose started or performed the layer received, and whose canceled it has not received yet.
            // started does not clear it: an analog button sends started again on its way back to zero, in the middle of one press.
            readonly HashSet<InputAction> heldActions = new();

            public IInputLayer Layer { get; }
            public InputActionMap ActionMap { get; }

            // Larger for a layer pushed later, so the stack is always in descending order.
            public int PushOrder { get; }

            public LayerEntry(IInputLayer layer, InputActionMap actionMap, int pushOrder)
            {
                Layer = layer;
                ActionMap = actionMap;
                PushOrder = pushOrder;
            }

            public bool IsHolding(InputAction action)
            {
                return heldActions.Contains(action);
            }

            // heldActions changes before the layer is called: a layer that pops another one can disable an ActionMap,
            // and that cancels the actions in progress before the call returns.
            public bool Press(
                InputAction action,
                InputAction.CallbackContext ctx,
                Func<IInputLayer, InputAction.CallbackContext, bool> handler)
            {
                heldActions.Add(action);
                return Call(ctx, handler);
            }

            public bool Release(InputAction action, InputAction.CallbackContext ctx)
            {
                heldActions.Remove(action);
                return Call(ctx, (layer, c) => layer.OnActionCanceled(c));
            }

            bool Call(InputAction.CallbackContext ctx, Func<IInputLayer, InputAction.CallbackContext, bool> handler)
            {
                try
                {
                    return handler(Layer, ctx);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return false;
                }
            }
        }

        [Inject]
        public InputLayerController(InputActionAsset inputActionAsset)
        {
            this.inputActionAsset = inputActionAsset;

            foreach (var map in inputActionAsset.actionMaps)
            {
                foreach (var action in map.actions)
                {
                    action.started += OnActionStarted;
                    action.performed += OnActionPerformed;
                    action.canceled += OnActionCanceled;
                }
            }
        }

        void IInputLayerController.PushLayer(IInputLayer layer, InputActionMap actionMap)
        {
            if (layer == null || actionMap == null)
            {
                throw new ArgumentException($"[InputLayer] layer or actionMap is null");
            }

            pushCount++;
            layerStack.Insert(0, new LayerEntry(layer, actionMap, pushCount));
            actionMap.Enable();
        }

        void IInputLayerController.PopLayer()
        {
            if (layerStack.Count == 0)
            {
                return;
            }

            RemoveLayerAt(0);
        }

        void IInputLayerController.PopLayer(IInputLayer target)
        {
            var index = layerStack.FindIndex(e => e.Layer == target);
            if (index < 0)
            {
                return;
            }

            RemoveLayerAt(index);
        }

        void IDisposable.Dispose()
        {
            foreach (var map in inputActionAsset.actionMaps)
            {
                foreach (var action in map.actions)
                {
                    action.started -= OnActionStarted;
                    action.performed -= OnActionPerformed;
                    action.canceled -= OnActionCanceled;
                }
            }
        }

        void RemoveLayerAt(int index)
        {
            var removedMap = layerStack[index].ActionMap;
            layerStack.RemoveAt(index);
            if (0 < canceledDispatchDepth)
            {
                mapsToDisable.Add(removedMap);
                return;
            }

            DisableIfUnused(removedMap);
        }

        void DisableIfUnused(InputActionMap actionMap)
        {
            if (layerStack.All(e => e.ActionMap != actionMap))
            {
                actionMap.Disable();
            }
        }

        void OnActionStarted(InputAction.CallbackContext ctx)
        {
            DispatchPress(ctx, (layer, c) => layer.OnActionStarted(c));
        }

        void OnActionPerformed(InputAction.CallbackContext ctx)
        {
            DispatchPress(ctx, (layer, c) => layer.OnActionPerformed(c));
        }

        void DispatchPress(InputAction.CallbackContext ctx, Func<IInputLayer, InputAction.CallbackContext, bool> handler)
        {
            var action = ctx.action;
            foreach (var entry in layerStack)
            {
                if (entry.Press(action, ctx, handler) || entry.Layer.BlocksAllInput)
                {
                    break;
                }
            }
        }

        void OnActionCanceled(InputAction.CallbackContext ctx)
        {
            canceledDispatchDepth++;
            try
            {
                DispatchCanceled(ctx);
            }
            finally
            {
                canceledDispatchDepth--;
                DisablePendingMaps();
            }
        }

        // Goes down the stack once. After a layer consumed the event or blocked all input, only the layers that received
        // the press are called. The next layer is looked up each time, because a layer may push or pop layers while it is called.
        void DispatchCanceled(InputAction.CallbackContext ctx)
        {
            var action = ctx.action;
            var isStopped = false;
            for (var entry = FindBelow(int.MaxValue); entry != null; entry = FindBelow(entry.PushOrder))
            {
                if (isStopped && !entry.IsHolding(action))
                {
                    continue;
                }

                if (entry.Release(action, ctx) || entry.Layer.BlocksAllInput)
                {
                    isStopped = true;
                }
            }
        }

        LayerEntry FindBelow(int pushOrder)
        {
            foreach (var entry in layerStack)
            {
                if (entry.PushOrder < pushOrder)
                {
                    return entry;
                }
            }

            return null;
        }

        // Does nothing while an outer dispatch of canceled is running.
        // Disabling a map can cancel other actions, whose dispatch comes back here before Disable returns.
        void DisablePendingMaps()
        {
            while (canceledDispatchDepth == 0 && 0 < mapsToDisable.Count)
            {
                var actionMap = mapsToDisable[0];
                mapsToDisable.RemoveAt(0);
                DisableIfUnused(actionMap);
            }
        }
    }
}
