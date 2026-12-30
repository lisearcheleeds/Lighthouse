# Step 7: Generate Scene Scripts

## Setup Guide — Table of Contents

- [Step 1: Generate settings assets](./step1.md)
- [Step 2: ScreenStack settings](./step2.md)
- [Step 3: TextTable settings](./step3.md)
- [Step 4: VContainer LifetimeScope implementation](./step4.md)
- [Step 5: Launcher scene and launch process](./step5.md)
- [Step 6: Create scene files and register them in Build Settings](./step6.md)
- [Step 7: Generate scene scripts](./step7.md)
- [Step 8: Connect the scenes and start the app](./step8.md)
- [Step 9: Dialogs (ScreenStack)](./step9.md)

---

### 7-1. Generate the Scripts

Lighthouse includes an editor window for generating scene boilerplate.

Open **Lighthouse > Generate > Open Scene scripts generator** and press **Generate** for each of these scenes:

| Scene Type | Template Preset | Base Class | Scene Name |
|---|---|---|---|
| `MainScene` | The default for main scenes | `CanvasMainSceneBase` | `Title` |
| `MainScene` | The default for main scenes | `CanvasMainSceneBase` | `Home` |
| `ModuleScene` | The default for module scenes | `CanvasModuleSceneBase` | `Background` |

The scene name must be the name of the scene file of [step 6](./step6.md), because the scripts use the generated id with this name.

Use `CanvasMainSceneBase` / `CanvasModuleSceneBase` for scenes with a UI, and `MainSceneBase` / `ModuleSceneBase` for scenes without a Canvas.

> The window does not work while the project has compile errors, because it reads the base classes from the compiled scripts.

### 7-2. The Generated Files

The scripts are generated in the folder of **Scene Script Output Directory Asset**. For the scene `Home`:

| File in `MainScene/Home/` | Role |
|---|---|
| `HomeScene.cs` | The scene class. Holds the id and the transition data (`HomeScene.HomeTransitionData`), and calls the presenter when the scene is set up and entered |
| `HomeLifetimeScope.cs` | The DI scope of the scene. Registers the three other classes |
| `HomePresenter.cs`, `IHomePresenter.cs` | The logic of the scene. `Setup()` is called once, `OnEnter()` every time the scene is entered |
| `HomeView.cs`, `IHomeView.cs` | The references to the UI of the scene |

A module scene has the same files. Its scene class is `BackgroundModuleScene`, and it has no transition data: a module scene follows the transitions of the main scenes.

These files are yours, so change them as you like. If you press **Generate** again for a scene that you have changed, a dialog lists the files that would be overwritten. **Cancel** keeps all of them.

> Your own abstract base classes appear in **Base Class** by themselves.  
> To generate another structure, create a template with **Assets > Create > Lighthouse > Scene Script Template** and add it to **Scene Script Templates** of `GenerateSettings`. The Inspector of the template lists the placeholders.
