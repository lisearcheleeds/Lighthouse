# Lighthouse Extends — ScreenWindow

Non-modal, movable windows. Use it for screens the player looks at while still playing (lists, details); keep exclusive screens (confirmations, settings) on ScreenStack.

- One window per `ScreenWindowKey`. Opening an open key only focuses it; opening a key that is still being created does nothing.
- Dragging by the header. A header-sized square always stays inside the layer, so the window can always be grabbed.
- Focus = front-to-back sibling order inside the layer. The focused window is the last sibling; sortingOrder is never changed.
- Position and window-defined state are written to a product-provided store (on open, drag end, close and `CaptureAll`). Whether a window was open is not stored.
- Esc (the close action) closes the frontmost window through InputLayer. The layer does not block input below it.

**Version:** 1.0.0 · **Unity:** 6000.0+

---

## Dependencies

| Package | Version |
|---|---|
| lighthouse-extends.inputlayer | >= 1.0.0 |
| UniTask | >= 2.5.10 |
| VContainer | >= 1.17.0 |
| Input System | >= 1.17.0 |
| uGUI | >= 2.0.0 |

---

## Quick Start

### Define Window Data

```csharp
public class ItemListWindowData : IScreenWindowData
{
    public ScreenWindowKey Key => ScreenWindowKey.FromType<ItemListWindow>();
}
```

### Implement a Window

```csharp
public class ItemListWindow : ScreenWindowBase, IScreenWindowSetup<ItemListWindowData>
{
    public void Setup(ItemListWindowData data) { /* fill the content */ }

    // Optional: save and restore window-defined state ([Serializable] concrete class).
    public override IScreenWindowState CaptureState() => new TabState { tab = currentTab };
    public override void RestoreState(IScreenWindowState state) => currentTab = ((TabState)state).tab;
}
```

The window prefab needs a `ScreenWindowHeader` assigned to `ScreenWindowBase.header`, and a background with `raycastTarget` on the window root. Nested Canvases with `overrideSorting` are clamped into the sorting band on open (with a warning); each nested Canvas needs its own `GraphicRaycaster`.

### Register with VContainer

Place a `ScreenWindowLayer` anywhere under a Canvas. Its rect is the area windows can be placed in.

```csharp
ScreenWindowInstaller.Install(
    builder,
    screenWindowLayer,
    new ScreenWindowSortingBand(minInclusive: 100, maxExclusive: 200),
    closeAction,                          // e.g. UI/Cancel
    new[] { leftClickAction, rightClickAction });

// Provided by the product:
builder.Register<ProductScreenWindowEntityFactory>(Lifetime.Singleton).As<IScreenWindowEntityFactory>();
builder.Register<ProductScreenWindowInstanceFactory>(Lifetime.Singleton).As<IScreenWindowInstanceFactory>();
builder.Register<ProductScreenWindowStateStore>(Lifetime.Singleton).As<IScreenWindowStateStore>();
// IInputLayerController must be resolvable from this scope.
```

### Open / Close

```csharp
await screenWindowModule.Open(new ItemListWindowData());
await screenWindowModule.Close(ScreenWindowKey.FromType<ItemListWindow>());
screenWindowModule.CaptureAll(); // before saving
```

Do not call `Open` while a modal (`BlocksAllInput = true`) layer is shown: InputLayer orders layers by push time, so the window layer would end up above the modal.

---

## Documentation

[https://github.com/lisearcheleeds/Lighthouse](https://github.com/lisearcheleeds/Lighthouse)

## License

[MIT License](https://github.com/lisearcheleeds/Lighthouse/blob/master/LICENSE)
