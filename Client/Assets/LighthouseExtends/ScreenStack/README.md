# Lighthouse Extends — ScreenStack

Dialog and overlay stack management with system/default layers, input blocking, and scene suspend/resume. Open/Close operations are queued and executed sequentially.

**Version:** 1.1.0 · **Unity:** 6000.0+

---

## Dependencies

| Package | Version |
|---|---|
| lighthouse | >= 1.1.0 |
| lighthouse-extends.uicomponent | >= 1.1.0 |
| UniTask | >= 2.5.10 |
| VContainer | >= 1.17.0 |

---

## Quick Start

Dialogs live in a module scene of their own. The [setup guide (step 9)](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/setup/step9.md) builds this scene and a first dialog.

### Define Screen Data

```csharp
public class SampleDialogData : IScreenStackData
{
    public bool IsSystem => false;
    public bool IsOverlayOpen => false;
    public string Message { get; }
    public SampleDialogData(string message) => Message = message;
}
```

### Implement a Dialog

`IScreenStackSetup<TData>` connects the dialog with its data. The generated `ScreenStackEntityFactory` knows only the dialogs that implement it.

```csharp
public class SampleDialog : ScreenStackBase, IScreenStackSetup<SampleDialogData>
{
    [SerializeField] TMP_Text messageText;

    // Called once, before OnInitialize and OnEnter
    public void Setup(SampleDialogData screenStackData)
    {
        messageText.text = screenStackData.Message;
    }
}
```

**Lighthouse > Generate > Open ScreenStack scripts generator** creates both classes, together with a view and a presenter. It asks before it overwrites files that have changed.

### Usage

```csharp
// Open a dialog
await screenStackModule.Open(new SampleDialogData("Hello"));

// Close the top dialog
await screenStackModule.Close();

// Close a specific dialog by its data reference
await screenStackModule.Close(myDialogData);

// Clear all dialogs
await screenStackModule.ClearAll();
```

### Scene Suspend / Resume

Inherit from `ScreenStackModuleSceneBase` to automatically save and restore the stack across scene transitions.

---

## Documentation

[https://github.com/lisearcheleeds/Lighthouse](https://github.com/lisearcheleeds/Lighthouse)

## License

[MIT License](https://github.com/lisearcheleeds/Lighthouse/blob/master/LICENSE)
