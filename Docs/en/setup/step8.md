# Step 8: Connect the Scenes and Start the App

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

This step connects the generated scripts with the scenes. At the end of section 8-5 the app runs.

### 8-1. Build the Scene Objects

Each scene (main and module) has its own dedicated `LifetimeScope`.  
The scene's `LifetimeScope` is automatically configured as a child scope of `ProductLifetimeScope`.

Open `Home.unity` and create these objects:

```
HomeScene                HomeScene, HomeLifetimeScope, Canvas Group, SceneCanvasInitializer
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster, HomeView
```

1. Create an empty GameObject **at the root of the scene**. Lighthouse looks for the scene class only on root objects.
2. Add the scene class (`HomeScene`) and the scope (`HomeLifetimeScope`). The Canvas Group and the `SceneCanvasInitializer` are added together with the scene class.
3. Create **GameObject > UI (Canvas) > Canvas** as its child. Delete the EventSystem that Unity adds to the scene: the app uses the one in `CanvasSceneObject.prefab`.
4. Add the view (`HomeView`) to the Canvas.
5. Assign the fields:

| Component | Field | Value |
|---|---|---|
| HomeScene | Canvas Group, Canvas Initializer | The components of the same GameObject |
| HomeLifetimeScope | Home Scene | `HomeScene` |
| HomeLifetimeScope | Home View | `Canvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas`. A Canvas that is not in this list is not shown by the UI camera |

Do the same in `Title.unity` with the scripts of `Title`, and in `Background.unity` with `BackgroundModuleScene`, `BackgroundLifetimeScope` and `BackgroundView`.  
In `Background.unity`, set **Order in Layer** of the Canvas to `-100`, so that it lies behind the main scenes, and add an Image that fills the Canvas. The field is called **Sort Order** while the Render Mode is **Screen Space - Overlay**.

Save the scenes. The app loads them from their files, so a change that is not saved is missing in Play Mode.

### 8-2. Add a Button to the Title Scene

The view holds the button, and the presenter decides what it does. Replace the generated files with:

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Title/ITitleView.cs
using UnityEngine.Events;

namespace YourProduct.View.Scene.MainScene.Title
{
    public interface ITitleView
    {
        void SubscribeStartButtonClick(UnityAction onClick);
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Title/TitleView.cs
using LighthouseExtends.UIComponent.Button;
using UnityEngine;
using UnityEngine.Events;

namespace YourProduct.View.Scene.MainScene.Title
{
    public sealed class TitleView : MonoBehaviour, ITitleView
    {
        [SerializeField] LHButton startButton;

        void ITitleView.SubscribeStartButtonClick(UnityAction onClick)
        {
            startButton.onClick.AddListener(onClick);
        }
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Title/TitlePresenter.cs
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using VContainer;
using YourProduct.View.Scene.MainScene.Home;

namespace YourProduct.View.Scene.MainScene.Title
{
    public sealed class TitlePresenter : ITitlePresenter
    {
        ITitleView titleView;
        ISceneManager sceneManager;

        [Inject]
        public void Construct(ITitleView titleView, ISceneManager sceneManager)
        {
            this.titleView = titleView;
            this.sceneManager = sceneManager;
        }

        void ITitlePresenter.Setup()
        {
            titleView.SubscribeStartButtonClick(OnClickStartButton);
        }

        void ITitlePresenter.OnEnter()
        {
        }

        void OnClickStartButton()
        {
            sceneManager.TransitionScene(new HomeScene.HomeTransitionData()).Forget();
        }
    }
}
```

Then add the button to the Canvas of `Title.unity` and assign it to **Start Button** of `TitleView`:

```
Canvas
└── StartButton          Image, LHButton
    └── Label            LHTextMeshPro   (Text Key: TitleStart)
```

> `LHTextMeshPro` shows the text of the key in the current language. Without the TextMeshPro package, use **Text - TextMeshPro** and write the text yourself.  
> Import the TMP Essential Resources when Unity asks for them. Images and texts are both white at first, so change the color of one of them.

### 8-3. SceneGroupProvider Implementation

`ISceneGroupProvider` defines which module scenes belong to a main scene, and which main scenes are loaded together as a `SceneGroup`.

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/SceneGroupProvider.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouse.Scene;
using YourProduct.LighthouseGenerated;

namespace YourProduct.Core
{
    public sealed class SceneGroupProvider : ISceneGroupProvider
    {
        // Module scenes that always accompany every scene
        static readonly ModuleSceneId[] RequireModuleSceneIds =
        {
        };

        // Module scenes of a single main scene. Main scenes without an entry have none.
        static readonly IReadOnlyDictionary<MainSceneId, ModuleSceneId[]> SceneModuleMap =
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { YourProductMainSceneId.Home, new[] { YourProductModuleSceneId.Background } },
            };

        // Definition of main scene groups to cache simultaneously
        static readonly MainSceneId[][] MainSceneGroupList =
        {
            new[] { YourProductMainSceneId.Title },
            new[] { YourProductMainSceneId.Home },
        };

        static readonly SceneGroup[] SceneGroupList = CreateSceneGroups();

        // Returns null for a scene that is in no group. Lighthouse reports this with the name of the scene.
        SceneGroup ISceneGroupProvider.GetSceneGroup(MainSceneId mainSceneId)
        {
            return SceneGroupList.FirstOrDefault(group => group.MainSceneIds.Contains(mainSceneId));
        }

        static SceneGroup[] CreateSceneGroups()
        {
#if UNITY_EDITOR
            // Detect scenes assigned to more than one group at edit time.
            var duplicates = MainSceneGroupList
                .SelectMany(group => group)
                .GroupBy(id => id.Name)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToArray();
            if (duplicates.Length > 0)
            {
                throw new Exception($"Duplicate scenes in MainSceneGroupList: {string.Join(", ", duplicates)}");
            }
#endif
            return MainSceneGroupList.Select(CreateSceneGroup).ToArray();
        }

        static SceneGroup CreateSceneGroup(MainSceneId[] mainSceneIds)
        {
            return new SceneGroup(mainSceneIds.ToDictionary(
                id => id,
                id => RequireModuleSceneIds
                    .Concat(SceneModuleMap.GetValueOrDefault(id, Array.Empty<ModuleSceneId>()))
                    .ToArray()));
        }
    }
}
```

> The `MainSceneGroupList` definition determines the scene caching strategy.  
> Scenes in the same group are loaded and cached simultaneously. A scene must appear in exactly one group — the editor-mode duplicate check catches misconfiguration early.

Add every new main scene to `MainSceneGroupList`, and to `SceneModuleMap` if it has module scenes of its own.

### 8-4. LaunchProcess Implementation

`IApplicationLaunchProcess` ([step 5](./step5.md)) names the first scene:

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/LaunchProcess.cs
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using YourProduct.View.Scene.MainScene.Title;

namespace YourProduct.Core
{
    public sealed class LaunchProcess : IApplicationLaunchProcess
    {
        UniTask IApplicationLaunchProcess.OnFirstLaunch(CancellationToken cancellationToken)
        {
            // one-time initialization (cache building, etc.)
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
        {
            // per-launch initialization (master data loading, etc.)
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
        {
            // cleanup before rebooting (disconnecting from the server, discarding game state, etc.); called after the scene on screen has been saved
            return UniTask.CompletedTask;
        }

        TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
        {
            return new TitleScene.TitleTransitionData();
        }
    }
}
```

Now remove the comment marks of these two lines in `ProductLifetimeScope`:

```csharp
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

### 8-5. Play

Open `Launcher.unity` and press Play. The title scene appears, and its button opens the home scene in front of the background.

To start from the Launcher scene no matter which scene is open, select **Lighthouse > Settings > PlayModeStartSceneSettings**, turn on **Enable Play Mode Start Scene**, and assign `Launcher.unity` to **Start Scene**.

### 8-6. Managed Code Stripping

The container creates your presenters and services by reflection. With a **Managed Stripping Level** above **Minimal** (**Project Settings > Player > Other Settings**), Unity does not see that and can remove their constructors. The player then stops at the start with `Type does not found injectable constructor`. Keep your assembly and VContainer with a file `Assets/link.xml`:

```xml
<linker>
    <assembly fullname="YourProduct.Runtime" preserve="all"/>
    <assembly fullname="VContainer" preserve="all"/>
</linker>
```

With **Minimal**, the default of IL2CPP, you do not need this file. The packages of Lighthouse need no entry at any level.
