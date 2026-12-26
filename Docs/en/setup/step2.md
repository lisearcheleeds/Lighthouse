# Step 2: ScreenStack Settings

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

> Skip this step if you are not using ScreenStack.

Select **Lighthouse > Settings > ScreenStackGenerateSettings** from the Unity menu.

`Assets/Settings/Lighthouse/ScreenStackGenerateSettings.asset` will be created.

Configure the following fields in the Inspector:

| Field | Description | In this guide |
|---|---|---|
| Screen Stack Entity Factory Directory Asset | Output folder for the dialog factory | `Scripts/LighthouseGenerated` |
| Screen Stack Entity Factory Class Name | Class name of the generated factory | Leave the default (`ScreenStackEntityFactory`) |
| Screen Stack Entity Factory Namespace | Namespace of the generated factory | `YourProduct.LighthouseGenerated` |
| Screen Stack Entity Factory Template | Template asset for factory generation | Leave the default |
| Screen Stack Dialog Script Output Directory Asset | Output folder for generated dialog scripts | `Scripts/View/Dialog` |
| Screen Stack Dialog Script Namespace | Namespace for generated dialog scripts | `YourProduct.View.Dialog` |
| Screen Stack Script Templates | Template assets for dialog script generation | Leave the default |

The first dialog is created in [step 9](./step9.md). The factory is generated together with it.
