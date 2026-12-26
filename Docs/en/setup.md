# Lighthouse — Setup Guide

This guide takes a new project to a running app: a title scene, a home scene with a background module, and a dialog.  
Follow the steps from top to bottom. The project compiles at the end of every step, and the generator windows need that.

## Before You Start

- Create a URP project with Unity 6000.0 or later, for example from the **Universal 3D** template.
- Install the packages as described in the [README](../../README.md#installation), in version 1.2.0 or later. This guide uses all of them. The smallest set is **Lighthouse** and **UIComponent**, which has the UI camera object and the input blocker that Lighthouse needs.
- In older versions of Unity 6, the menu **GameObject > UI (Canvas)** is called **GameObject > UI**.
- The code uses the name `YourProduct`. Replace it with the name of your product.

### Leaving Out Optional Packages

In the code of this guide, the name of a package marks what belongs to that package:

- A comment at the end of a line marks this line, for example `using LighthouseExtends.Language; // Language`.
- A comment on a line of its own marks the block of code below it.
- A `#region` marks everything up to its `#endregion`.

When you do not use a package, leave out what it marks. Step 2 and step 9 are only for ScreenStack, step 3 only for TextTable.

## Starter Project

[LighthouseQuickPackage](https://github.com/lisearcheleeds/LighthouseQuickPackage) is an empty project that is already set up: steps 1 to 5 are done, and it has a first scene and the module scene for dialogs. Clone it, replace `YourProduct`, and add your own scenes from step 6 on.

---

## Table of Contents

- [Step 1: Generate settings assets](./setup/step1.md)
- [Step 2: ScreenStack settings](./setup/step2.md)
- [Step 3: TextTable settings](./setup/step3.md)
- [Step 4: VContainer LifetimeScope implementation](./setup/step4.md)
- [Step 5: Launcher scene and launch process](./setup/step5.md)
- [Step 6: Create scene files and register them in Build Settings](./setup/step6.md)
- [Step 7: Generate scene scripts](./setup/step7.md)
- [Step 8: Scene LifetimeScope and base class implementation](./setup/step8.md)
- [Step 9: Dialogs (ScreenStack)](./setup/step9.md)
