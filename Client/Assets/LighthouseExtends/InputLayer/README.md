# Lighthouse Extends — InputLayer

Stack-based input dispatch over `InputActionAsset`. Events are dispatched from the top layer downward and stop when consumed (`return true`) or blocked (`BlocksAllInput = true`). The `canceled` of an action always reaches the layers that received its `started` or `performed`. An `InputActionMap` is disabled on pop only when no remaining layer uses it.

**Version:** 1.2.0 · **Unity:** 6000.0+

---

## Dependencies

| Package | Version |
|---|---|
| Input System | >= 1.17.0 |
| VContainer | >= 1.17.0 |

---

## Quick Start

### Register with VContainer

Create an asset with **Assets > Create > Input Actions**, and turn on **Generate C# Class** in its Inspector.

```csharp
// InputActions is the C# class that Unity generates from your Input Actions asset
var inputActions = new InputActions();
builder.RegisterInstance(inputActions);
builder.RegisterInstance(inputActions.asset); // the InputActionAsset that the controller listens to
builder.RegisterDisposeCallback(_ => inputActions.Dispose());
builder.Register<InputLayerController>(Lifetime.Singleton).AsImplementedInterfaces();
```

With Lighthouse, replace the last line. The layers then ignore keys while the input is blocked, for example during a scene transition:

```csharp
// IInputBlocker is in the namespace Lighthouse.Input
builder.Register<IInputLayerController>(container =>
{
    var inputBlocker = container.Resolve<IInputBlocker>();
    return new InputLayerController(inputActions.asset, () => inputBlocker.IsBlocked);
}, Lifetime.Singleton);
```

### Implement IInputLayer

```csharp
public class HomeInputLayer : IInputLayer
{
    public bool BlocksAllInput => false;

    public bool OnActionStarted(InputAction.CallbackContext ctx) => false;

    public bool OnActionPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.action.name == "Back")
        {
            HandleBack();
            return true; // consumed — lower layers do not receive this event
        }
        return false;
    }

    public bool OnActionCanceled(InputAction.CallbackContext ctx) => false;
}
```

### Push / Pop

```csharp
inputLayerController.PushLayer(myLayer, myActionMap);           // ActionMap auto-enabled. The layer receives every enabled action, also of other maps
inputLayerController.PushLayer(myLayer, myActionMap, 1);        // the higher priority is on top (default: 0), for example a dialog that opens during a transition
inputLayerController.PopLayer();                                // removes the layer that was pushed last
inputLayerController.PopLayer(myLayer);                         // removes specific layer by reference
```

---

## Documentation

[https://github.com/lisearcheleeds/Lighthouse](https://github.com/lisearcheleeds/Lighthouse)

## License

[MIT License](https://github.com/lisearcheleeds/Lighthouse/blob/master/LICENSE)
