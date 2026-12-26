# Step 6: Create Scene Files and Register Them in Build Settings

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

### 6-1. Create the Scene Files

Create three scenes from the **Empty** template and save them in `Assets/YourProduct/Runtime/Scene`:

```
Scene/
├── Launcher.unity                       (step 5)
├── MainScene/
│   ├── Title/Title.unity
│   └── Home/Home.unity
└── ModuleScene/
    └── Background/Background.unity
```

A main scene is the content of a screen. A module scene is a part that several screens share, such as a background or a header.

> Use the **Empty** template. Other templates add a camera that is not in the camera stack of Lighthouse, and a second Audio Listener. How a scene with a 3D or 2D world gets its camera is described in [SceneCameraManager](../readme.md#scenecameramanager).

Lighthouse's `SceneIdGenerator` determines the type of a scene from its path:

| Type | Required keyword in path | Example |
|---|---|---|
| Main scene | `MainScene` | `Assets/.../Scene/MainScene/Home/Home.unity` |
| Module scene | `ModuleScene` | `Assets/.../Scene/ModuleScene/Background/Background.unity` |

The keyword can be anywhere in the path. A scene with both keywords in its path gets an id of both types. The one that you do not need does no harm.

### 6-2. Register the Scenes

1. Open **File > Build Profiles** from the Unity menu and select **Scene List**. This list is what this guide calls Build Settings.
2. Drag and drop the scene files into the list.
3. Place the `Launcher` scene at **index 0**.

```
Scene List:
  0: Assets/.../Scene/Launcher.unity          ← must be first
  1: Assets/.../Scene/MainScene/Title/Title.unity
  2: Assets/.../Scene/MainScene/Home/Home.unity
  3: Assets/.../Scene/ModuleScene/Background/Background.unity
```

> When this list changes, `SceneIdGenerator` automatically regenerates the `YourProductMainSceneId` / `YourProductModuleSceneId` classes in the `LighthouseGenerated` folder. The names of the ids are the names of the scene files. Their numbers follow the order in this list and can change, so save the `Name` of an id, not its number.

### 6-3. Manual Generation

If automatic generation does not trigger, you can run it manually from the following menus:

- **Lighthouse > Generate > Auto > Generate "MainSceneId" manually**
- **Lighthouse > Generate > Auto > Generate "ModuleSceneId" manually**
