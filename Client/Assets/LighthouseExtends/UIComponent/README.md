# Lighthouse Extends — UIComponent

General-purpose UI components for Lighthouse-based projects. Includes an exclusive-tap button, input blocker, transparent raycast target, and canvas scene object binding.

**Version:** 1.2.0 · **Unity:** 6000.0+

---

## Dependencies

| Package | Version |
|---|---|
| lighthouse | >= 1.2.0 |
| Unity UI | >= 2.0.0 |
| VContainer | >= 1.17.0 |

---

## Components

### LHButton

Extends `UnityEngine.UI.Button`. Integrates with `ExclusiveInputService` to accept only the first simultaneous tap in multi-touch environments.

```csharp
// Register ExclusiveInputService to enable exclusive-tap behaviour.
// This is the only way to register it; it is created when the scope is built.
builder.RegisterExclusiveInput();
```

Without `ExclusiveInputService`, a second finger can press another button, as with a standard `Button`.

A key or a gamepad does not press the button while an `LHInputBlocker` or an `LHRaycastTargetObject` covers the center and the corners of its visible part, as during a scene transition or behind a dialog. A standard `Button` reacts there.

### LHButtonHitChecker

Presses an `LHButton` from code, like a tap on the center of its visible part or on its pivot. Nothing happens when the button is not interactable or something covers it.

```csharp
// For example for the back button of Android. Returns whether the button was pressed.
LHButtonHitChecker.TryClick(closeButton);
```

### LHInputBlocker

The `IInputBlocker` that the scene system of Lighthouse needs. Covers the screen at a configurable canvas sort order. Supports system and normal tiers.

```csharp
// inputBlocker is IInputBlocker (namespace Lighthouse.Input). Input is blocked while at least one block is held.
using (inputBlocker.Block<HomePresenter>())
{
    await LoadAsync();
}
```

`Block<T>()` and `UnBlock<T>()` can also be called in pairs. Each block is released once, by whichever comes first. `IsBlocked` tells whether a block is held. An implementation of your own has to implement it too, otherwise keys are not blocked.

### LHRaycastTargetObject

A transparent `Graphic` that receives raycasts without rendering. Use it to define hit areas without an image asset.

### LHCanvasSceneObject

The `ICanvasSceneObject` that the scene system of Lighthouse needs. Holds the UI camera and the EventSystem that all scenes share.

The [setup guide](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/setup.md) builds the Prefabs of `LHInputBlocker` and `LHCanvasSceneObject`.

---

## Documentation

[https://github.com/lisearcheleeds/Lighthouse](https://github.com/lisearcheleeds/Lighthouse)

## License

[MIT License](https://github.com/lisearcheleeds/Lighthouse/blob/master/LICENSE)
