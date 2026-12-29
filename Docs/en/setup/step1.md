# Step 1: Generate Settings Assets

## Setup Guide — Table of Contents

- [Step 1: Generate settings assets](./step1.md)
- [Step 2: ScreenStack settings](./step2.md)
- [Step 3: TextTable settings](./step3.md)
- [Step 4: VContainer LifetimeScope implementation](./step4.md)
- [Step 5: Launcher scene and launch process](./step5.md)
- [Step 6: Create scene files and register them in Build Settings](./step6.md)
- [Step 7: Generate scene scripts](./step7.md)
- [Step 8: Scene LifetimeScope and base class implementation](./step8.md)
- [Step 9: Dialogs (ScreenStack)](./step9.md)

---

### 1-1. Create the Folders and the Assembly Definition

Create these folders:

```
Assets/
└── YourProduct/
    └── Runtime/
        ├── Scene/
        ├── Scripts/
        │   ├── LighthouseGenerated/   ← generated scene ids and dialog factory
        │   └── View/
        │       ├── Dialog/            ← generated dialog scripts
        │       └── Scene/             ← generated scene scripts
        └── StaticResources/
```

Create an assembly definition named `YourProduct.Runtime` in `Assets/YourProduct/Runtime/Scripts` and give it this content:

```json
{
    "name": "YourProduct.Runtime",
    "references": [
        "Lighthouse.Runtime",
        "LighthouseExtends.Addressable.Runtime",
        "LighthouseExtends.Animation.Runtime",
        "LighthouseExtends.Font.Runtime",
        "LighthouseExtends.InputLayer.Runtime",
        "LighthouseExtends.Language.Runtime",
        "LighthouseExtends.ScreenStack.Runtime",
        "LighthouseExtends.TextMeshPro.Runtime",
        "LighthouseExtends.TextTable.Runtime",
        "LighthouseExtends.UIComponent.Runtime",
        "UniTask",
        "VContainer",
        "Unity.InputSystem",
        "Unity.TextMeshPro",
        "UnityEngine.UI"
    ]
}
```

> The assembly definition is required. Unity does not reference the Lighthouse assemblies automatically, so scripts outside of an assembly definition cannot use them (`CS0246`). The generated scripts have to be inside this folder for the same reason.  
> References to packages that are not installed do no harm.

### 1-2. Generate GenerateSettings

Select **Lighthouse > Settings > GenerateSettings** from the Unity menu.

`Assets/Settings/Lighthouse/GenerateSettings.asset` will be created.

Configure the following fields in the Inspector:

| Field | Description | In this guide |
|---|---|---|
| Product Name Space | Root namespace for generated classes | `YourProduct` |
| Generated File Directory Asset | Output folder for the generated scene ids. No ids are generated while it is empty | `Scripts/LighthouseGenerated` |
| Main Scene Id Prefix | Prefix for the MainSceneId class name | `YourProduct` |
| Module Scene Id Prefix | Prefix for the ModuleSceneId class name | `YourProduct` |
| Scene Script Output Directory Asset | Output folder for generated scene scripts | `Scripts/View/Scene` |
| Scene Script Templates | Template assets used for scene script generation | Leave the default |

Drag and drop the folders into the two folder fields.

### 1-3. Generate SceneEditSettings

Select **Lighthouse > Settings > SceneEditSettings** from the Unity menu.

`Assets/Settings/Lighthouse/SceneEditSettings.asset` will be created.

> **Note:** `SceneEditSettings` may also be auto-created on editor startup.  
> If the file already exists, it will not be overwritten.

Confirm or configure the following fields in the Inspector:

| Field | Description | Default |
|---|---|---|
| Enable Scene Edit Process | Enable/disable automatic updates during scene editing | `true` |
| Canvas Scene Editor Only Object | Editor-only object Prefab for Canvas scene editing (see below) | none |
| Editor Only Object Name | Name of the object placed in the scene | `__EditorOnly__` |

### 1-4. Create the CanvasSceneObject and CanvasSceneEditorOnlyObject Prefabs

The app has one UI camera and one EventSystem, which all scenes share. They come from a Prefab, so that the editor can show the same camera while you edit a scene.

**1. Create `CanvasSceneObject.prefab`** in `Assets/YourProduct/Runtime/StaticResources/LighthouseImplement`:

```
CanvasSceneObject        LHCanvasSceneObject
├── SceneCamera          Camera, SceneCamera, UICameraFallback
└── EventSystem          EventSystem, InputSystemUIInputModule
```

| Component | Field | Value |
|---|---|---|
| Camera | Projection | Orthographic |
| Camera | Background Type | Solid Color |
| Camera | Culling Mask | `UI`. With other layers, 3D objects would be drawn a second time |
| SceneCamera | Scene Camera Type | `CameraUI` |
| SceneCamera | Bind Camera | The Camera of the same GameObject |
| UICameraFallback | Background Color | Black. Between two scenes, the UI is drawn on this color if one of them has a camera of its own |
| LHCanvasSceneObject | Ui Camera | `SceneCamera` |
| LHCanvasSceneObject | Ui Event System | `EventSystem` |

> **GameObject > UI (Canvas) > Event System** creates the EventSystem with the right input module. An app needs exactly one Audio Listener: keep the one that Unity adds to a new camera, unless the cameras of your scenes have their own.

**2. Create `CanvasSceneEditorOnlyObject.prefab`** in the same folder. It contains the first Prefab:

```
CanvasSceneEditorOnlyObject      DefaultCanvasSceneEditorOnlyObject
└── CanvasSceneObject            (instance of CanvasSceneObject.prefab)
```

Assign the child to **Lh Canvas Scene Object** of `DefaultCanvasSceneEditorOnlyObject`.

**3. Assign `CanvasSceneEditorOnlyObject.prefab`** to **Canvas Scene Editor Only Object** of `SceneEditSettings`.

> When you open a scene that has a `CanvasMainSceneBase` or `CanvasModuleSceneBase` ([step 8](./step8.md)), the editor places this Prefab in it, so that you see its UI through the UI camera. The object is not saved with the scene and does not exist in Play Mode. `CanvasSceneObject.prefab` is used again at runtime in [step 4](./step4.md).
