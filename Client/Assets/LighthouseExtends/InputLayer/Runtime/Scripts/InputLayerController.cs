using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Interactions;
using VContainer;

namespace LighthouseExtends.InputLayer
{
    /// <summary>
    /// Implements IInputLayerController. Subscribes to all actions in the InputActionAsset and dispatches
    /// from the top of the stack downward, stopping on consumption or BlocksAllInput.
    /// Below that point, the layers that received a press still receive its canceled.
    /// An action is disabled on Pop only when no remaining layer uses it.
    /// </summary>
    public class InputLayerController : IInputLayerController, IDisposable
    {
        readonly InputActionAsset inputActionAsset;
        readonly Func<bool> isBlocked;

        // The top layer is first. A push or pop makes a new array, because a layer may do that while an event goes through the layers.
        LayerEntry[] layers = Array.Empty<LayerEntry>();
        int pushCount;

        // The events that go through the layers now. More than one when a layer disables another action that is pressed.
        readonly List<ActionEvent> currentEvents = new();

        // The actions whose last started came while the input was blocked.
        readonly HashSet<InputAction> ignoredActions = new();

        readonly struct ActionEvent
        {
            // Cannot be read any more after the action has been disabled.
            public InputAction.CallbackContext Context { get; }

            public InputAction Action { get; }

            // The phase of the context is another one when an earlier callback of the same event has disabled the action.
            public InputActionPhase Phase { get; }

            public bool HasInteraction { get; }

            // The canceled, or the performed of a tap. The Input System sends no canceled after that.
            public bool IsEndOfPress { get; }

            public ActionEvent(InputAction.CallbackContext context, InputActionPhase phase)
            {
                Context = context;
                Action = context.action;
                Phase = phase;
                HasInteraction = context.interaction != null;
                IsEndOfPress = phase == InputActionPhase.Canceled
                    || (phase == InputActionPhase.Performed && context.interaction is TapInteraction or SlowTapInteraction or MultiTapInteraction);
            }
        }

        sealed class LayerEntry
        {
            // The actions that the layer received started or performed of, until the press ends.
            readonly HashSet<InputAction> pressedActions = new();

            public IInputLayer Layer { get; }

            // Null for a layer that receives only its own actions.
            public InputActionMap ActionMap { get; }

            public IReadOnlyList<InputAction> Actions { get; }
            public int Priority { get; }
            public int PushOrder { get; }
            public bool IsPopped { get; set; }

            public LayerEntry(IInputLayer layer, InputActionMap actionMap, IReadOnlyList<InputAction> actions, int priority, int pushOrder)
            {
                Layer = layer;
                ActionMap = actionMap;
                Actions = actions;
                Priority = priority;
                PushOrder = pushOrder;
            }

            public bool Receives(InputAction action)
            {
                return ActionMap != null || Actions.Contains(action);
            }

            public bool HasPress(InputAction action)
            {
                return !IsPopped && pressedActions.Contains(action);
            }

            public bool Call(in ActionEvent actionEvent)
            {
                // Before the call, because the layer may disable the action, and that cancels it before the call returns.
                if (actionEvent.IsEndOfPress)
                {
                    pressedActions.Remove(actionEvent.Action);
                }
                else
                {
                    pressedActions.Add(actionEvent.Action);
                }

                try
                {
                    return actionEvent.Phase switch
                    {
                        InputActionPhase.Started => Layer.OnActionStarted(actionEvent.Context),
                        InputActionPhase.Performed => Layer.OnActionPerformed(actionEvent.Context),
                        _ => Layer.OnActionCanceled(actionEvent.Context),
                    };
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    return false;
                }
            }
        }

        [Inject]
        public InputLayerController(InputActionAsset inputActionAsset) : this(inputActionAsset, () => false)
        {
        }

        /// <summary>
        /// While isBlocked returns true, the layers receive only what they would receive below a layer with BlocksAllInput: the canceled
        /// of a press that they received before. A press that begins then is ignored, also when isBlocked returns false before it ends.
        /// </summary>
        public InputLayerController(InputActionAsset inputActionAsset, Func<bool> isBlocked)
        {
            this.inputActionAsset = inputActionAsset;
            this.isBlocked = isBlocked;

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

            Push(layer, actionMap, actionMap.actions, 0);
            actionMap.Enable();
        }

        void IInputLayerController.PushLayer(IInputLayer layer, IEnumerable<InputAction> actions, int priority)
        {
            var ownActions = actions?.ToArray();
            if (layer == null || ownActions == null || ownActions.Contains(null))
            {
                throw new ArgumentException("[InputLayer] The layer, the actions or one of them is null");
            }

            Push(layer, null, ownActions, priority);
            foreach (var action in ownActions)
            {
                action.Enable();
            }
        }

        void IInputLayerController.PopLayer()
        {
            var entry = layers.OrderBy(e => e.PushOrder).LastOrDefault();
            if (entry != null)
            {
                Pop(entry);
            }
        }

        void IInputLayerController.PopLayer(IInputLayer target)
        {
            var entry = layers.FirstOrDefault(e => e.Layer == target);
            if (entry != null)
            {
                Pop(entry);
            }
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

        void Push(IInputLayer layer, InputActionMap actionMap, IReadOnlyList<InputAction> actions, int priority)
        {
            pushCount++;
            var entry = new LayerEntry(layer, actionMap, actions, priority, pushCount);

            // The new layer is above the ones with the same priority.
            layers = layers.Prepend(entry).OrderByDescending(e => e.Priority).ToArray();
        }

        void Pop(LayerEntry entry)
        {
            entry.IsPopped = true;
            layers = layers.Where(e => e != entry).ToArray();
            var unusedActions = entry.Actions.Where(a => !IsUsed(a)).ToArray();

            // When a layer is popped in OnActionCanceled: the context cannot be read any more after the action has been disabled.
            foreach (var actionEvent in currentEvents.Where(e => e.Phase == InputActionPhase.Canceled && unusedActions.Contains(e.Action)).ToArray())
            {
                SendToLayersWithPress(actionEvent);
            }

            if (entry.ActionMap != null && unusedActions.Length == entry.Actions.Count)
            {
                entry.ActionMap.Disable();
            }
            else
            {
                foreach (var action in unusedActions)
                {
                    action.Disable();
                }
            }

            // Disabling an action that is pressed cancels it. A layer that is pushed then finds the action still enabled.
            foreach (var action in unusedActions.Where(IsUsed))
            {
                action.Enable();
            }
        }

        bool IsUsed(InputAction action)
        {
            return layers.Any(e => e.Actions.Contains(action));
        }

        void OnActionStarted(InputAction.CallbackContext context)
        {
            OnAction(new ActionEvent(context, InputActionPhase.Started));
        }

        void OnActionPerformed(InputAction.CallbackContext context)
        {
            OnAction(new ActionEvent(context, InputActionPhase.Performed));
        }

        void OnActionCanceled(InputAction.CallbackContext context)
        {
            OnAction(new ActionEvent(context, InputActionPhase.Canceled));
        }

        void OnAction(in ActionEvent actionEvent)
        {
            currentEvents.Add(actionEvent);
            try
            {
                if (!IsIgnored(actionEvent))
                {
                    Dispatch(actionEvent);
                }

                if (actionEvent.Phase == InputActionPhase.Canceled)
                {
                    SendToLayersWithPress(actionEvent);
                }
            }
            finally
            {
                currentEvents.RemoveAt(currentEvents.Count - 1);
            }
        }

        bool IsIgnored(in ActionEvent actionEvent)
        {
            if (isBlocked())
            {
                if (actionEvent.Phase == InputActionPhase.Started)
                {
                    ignoredActions.Add(actionEvent.Action);
                }

                return true;
            }

            // Without an interaction, performed comes at the moment of a press, and with every new value of a stick.
            if (actionEvent.Phase == InputActionPhase.Started || (actionEvent.Phase == InputActionPhase.Performed && !actionEvent.HasInteraction))
            {
                ignoredActions.Remove(actionEvent.Action);
            }

            return ignoredActions.Contains(actionEvent.Action);
        }

        void Dispatch(in ActionEvent actionEvent)
        {
            var phase = actionEvent.Action.phase;
            var currentLayers = layers;
            foreach (var entry in currentLayers)
            {
                if (entry.IsPopped)
                {
                    continue;
                }

                var isConsumed = entry.Receives(actionEvent.Action) && entry.Call(actionEvent);

                // A pop can disable the action. The layers below have received canceled then.
                var isEnded = layers != currentLayers && actionEvent.Action.phase != phase;
                if (isConsumed || entry.Layer.BlocksAllInput || isEnded)
                {
                    return;
                }
            }
        }

        void SendToLayersWithPress(in ActionEvent actionEvent)
        {
            foreach (var entry in layers)
            {
                if (entry.HasPress(actionEvent.Action))
                {
                    entry.Call(actionEvent);
                }
            }
        }
    }
}
