using System.IO;
using System.Linq;
using System.Xml.Linq;
using Lighthouse.Editor.ScriptGenerator;
using Lighthouse.Editor.ScriptableObject;
using Lighthouse.Scene.SceneCamera;
using LighthouseExtends.UIComponent.Button;
using LighthouseExtends.UIComponent.CanvasSceneObject;
using LighthouseExtends.UIComponent.EditorTool;
using LighthouseExtends.UIComponent.InputBlocker;
using LighthouseExtends.UIComponent.RaycastTargetObject;
using TMPro;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using VContainer.Unity;
using static InstallCheck.GuideEditor;

namespace InstallCheck
{
    /// <summary>
    /// The steps of the guide in their order. The name of a stage is the number of the section.
    /// </summary>
    static class GuideStages
    {
        const string Runtime = "Assets/YourProduct/Runtime";
        const string Scripts = Runtime + "/Scripts";
        const string Generated = Scripts + "/LighthouseGenerated";
        const string Resources = Runtime + "/StaticResources";
        const string Scenes = Runtime + "/Scene";
        const string Settings = "Assets/Settings/Lighthouse";

        static readonly bool HasScreenStack = GuideSection.IsInstalled("ScreenStack");
        static readonly bool HasTextTable = GuideSection.IsInstalled("TextTable");
        static readonly bool HasInputLayer = GuideSection.IsInstalled("InputLayer");
        static readonly bool HasAddressable = GuideSection.IsInstalled("Addressable");
        static readonly bool HasAnimation = GuideSection.IsInstalled("Animation");
        static readonly bool HasBaseClass = HasInputLayer || HasAddressable || HasAnimation;

        static GuideStage WriteFilesOf(string id)
        {
            return new GuideStage(id, () => WriteFiles(new GuideSection(id)));
        }

        static void WriteFiles(GuideSection guide)
        {
            foreach (var (path, content) in guide.GetFiles())
            {
                WriteFile(path, content);
            }
        }

        public static readonly GuideStage[] All = new[]
        {
            new GuideStage("1-1", CreateFoldersAndAssemblyDefinition),
            new GuideStage("1-2", CreateGenerateSettings),
            new GuideStage("1-3", () => ExecuteMenu(new GuideSection("1-3")["Lighthouse > Settings > SceneEditSettings"])),
            new GuideStage("1-4", CreateCanvasSceneObjects),
            HasScreenStack ? new GuideStage("2", CreateScreenStackGenerateSettings) : null,
            HasTextTable ? new GuideStage("3-1", CreateTextTableEditorSettings) : null,
            HasTextTable ? WriteFilesOf("3-2") : null,
            HasTextTable ? WriteFilesOf("3-3") : null,
            HasInputLayer ? new GuideStage("4-2", CreateInputActions) : null,
            WriteFilesOf("4-3"),
            new GuideStage("4-4", CreateInputBlocker),
            new GuideStage("4-5", CreateLifetimeScopeAssets),
            new GuideStage("5-1", () => CreateEmptyScene(new GuideSection("5-1")[$"{Scenes}/Launcher.unity"])),
            new GuideStage("6-1", CreateSceneFiles, verify: CheckSceneIds),
            new GuideStage("7-1", GenerateSceneScripts),
            new GuideStage("8-1", BuildSceneObjects),
            WriteFilesOf("8-2"),
            new GuideStage("8-2: TMP Essential Resources", ImportTextMeshPro, verify: () => CoreCheck.Check(TMP_Settings.instance != null, "The import failed.")),
            new GuideStage("8-2: button", () => AddButton("8-2", "Title", "StartButton", "Start Button", "TitleStart")),
            WriteFilesOf("8-3"),
            new GuideStage("8-4", AddLaunchProcess),
            new GuideStage("8-5", OpenLauncher, GuidePlay.TitleAndHome),
            new GuideStage("8-5: start scene", SetPlayModeStartScene),
            new GuideStage("8-5: play from another scene", OpenTitle, GuidePlay.TitleAndHome, CheckEditorOnlyObject),
            HasBaseClass ? WriteFilesOf("8-7") : null,
            HasBaseClass ? new GuideStage("8-7: scripts", ChangeBaseClass) : null,
            HasAnimation ? new GuideStage("8-7: scenes", AssignAnimatorManagers) : null,
            HasAnimation ? new GuideStage("8-7: animation", AddTransitionAnimator, GuidePlay.Animation) : null,
            new GuideStage("8-9", CreateLinkFile),
            HasScreenStack ? new GuideStage("9-1", CreateScreenStackSceneFile) : null,
            HasScreenStack ? new GuideStage("9-2", GenerateDialog, verify: () => CoreCheck.Check(File.Exists($"{Generated}/ScreenStackEntityFactory.g.cs"), "The factory was not generated.")) : null,
            HasScreenStack ? WriteFilesOf("9-3") : null,
            HasScreenStack ? new GuideStage("9-4", BuildScreenStackScene) : null,
            HasScreenStack ? WriteFilesOf("9-5") : null,
            HasScreenStack ? new GuideStage("9-5: prefab", CreateDialogPrefab) : null,
            HasScreenStack ? WriteFilesOf("9-6") : null,
            HasScreenStack ? new GuideStage("9-6: button", () => AddButton("9-6", "Home", "OpenDialogButton", "Open Dialog Button", "HomeOpenDialog")) : null,
            HasScreenStack ? new GuideStage("9-6: play", OpenLauncher, GuidePlay.Dialog) : null,
            HasScreenStack && HasInputLayer ? WriteFilesOf("9-7") : null,
            HasScreenStack && HasInputLayer ? new GuideStage("9-7: play", OpenLauncher, GuidePlay.Back) : null,
            new GuideStage("5-4: play", OpenLauncher, GuidePlay.Reboot),
            new GuideStage("examples", WriteExamples, verify: CompileCheck.Verify)
        }.Where(stage => stage != null).ToArray();

        static void CreateFoldersAndAssemblyDefinition()
        {
            var guide = new GuideSection("1-1");
            CoreCheck.CreateFolder($"{Runtime}/{guide["Scene"]}");
            CoreCheck.CreateFolder($"{Scripts}/{guide["LighthouseGenerated"]}");
            CoreCheck.CreateFolder($"{Scripts}/View/{guide["Dialog"]}");
            CoreCheck.CreateFolder($"{Scripts}/View/Scene");
            CoreCheck.CreateFolder($"{Runtime}/{guide["StaticResources"]}");
            WriteFile($"{Scripts}/{guide["YourProduct.Runtime"]}.asmdef", guide.GetSnippet("{"));
        }

        static void CreateGenerateSettings()
        {
            var guide = new GuideSection("1-2");
            ExecuteMenu(guide["Lighthouse > Settings > GenerateSettings"]);
            var settings = Load<GenerateSettings>(guide[$"{Settings}/GenerateSettings.asset"]);
            Set(settings, guide["Product Name Space"], "YourProduct");
            Set(settings, guide["Generated File Directory Asset"], CoreCheck.LoadFolder(Generated));
            Set(settings, guide["Main Scene Id Prefix"], "YourProduct");
            Set(settings, guide["Module Scene Id Prefix"], "YourProduct");
            Set(settings, guide["Scene Script Output Directory Asset"], CoreCheck.LoadFolder($"{Scripts}/View/Scene"));
        }

        static void CreateCanvasSceneObjects()
        {
            var guide = new GuideSection("1-4");

            var root = new GameObject(guide["CanvasSceneObject"]);
            var cameraObject = AddChild(root, "SceneCamera", typeof(Camera), typeof(AudioListener), typeof(SceneCamera), typeof(UICameraFallback));
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.cullingMask = LayerMask.GetMask("UI");
            Set(cameraObject.GetComponent<SceneCamera>(), guide["Scene Camera Type"], guide["CameraUI"]);
            Set(cameraObject.GetComponent<SceneCamera>(), guide["Bind Camera"], camera);
            Set(cameraObject.GetComponent<UICameraFallback>(), guide["Background Color"], Color.black);

            ExecuteMenu(guide["GameObject > UI (Canvas) > Event System"]);
            var eventSystem = Object.FindFirstObjectByType<EventSystem>();
            CoreCheck.Check(eventSystem.GetComponent<InputSystemUIInputModule>() != null, $"The EventSystem has no {guide["InputSystemUIInputModule"]}.");
            eventSystem.transform.SetParent(root.transform);

            var canvasSceneObject = root.AddComponent<LHCanvasSceneObject>();
            Set(canvasSceneObject, guide["Ui Camera"], cameraObject.GetComponent<SceneCamera>());
            Set(canvasSceneObject, guide["Ui Event System"], eventSystem);
            var prefab = SavePrefab(root, $"{Resources}/LighthouseImplement/CanvasSceneObject.prefab");

            var editorOnlyRoot = new GameObject(guide["CanvasSceneEditorOnlyObject"]);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, editorOnlyRoot.transform);
            Set(editorOnlyRoot.AddComponent<DefaultCanvasSceneEditorOnlyObject>(), guide["Lh Canvas Scene Object"], instance.GetComponent<LHCanvasSceneObject>());
            var editorOnlyPrefab = SavePrefab(editorOnlyRoot, $"{Resources}/LighthouseImplement/CanvasSceneEditorOnlyObject.prefab");

            Set(Load<ScriptableObject>($"{Settings}/SceneEditSettings.asset"), guide["Canvas Scene Editor Only Object"], editorOnlyPrefab);
        }

        static void CreateScreenStackGenerateSettings()
        {
            var guide = new GuideSection("2");
            ExecuteMenu(guide["Lighthouse > Settings > ScreenStackGenerateSettings"]);
            var settings = Load<ScriptableObject>(guide[$"{Settings}/ScreenStackGenerateSettings.asset"]);
            Set(settings, guide["Screen Stack Entity Factory Directory Asset"], CoreCheck.LoadFolder(Generated));
            Set(settings, guide["Screen Stack Entity Factory Namespace"], guide["YourProduct.LighthouseGenerated"]);
            Set(settings, guide["Screen Stack Dialog Script Output Directory Asset"], CoreCheck.LoadFolder($"{Scripts}/View/Dialog"));
            Set(settings, guide["Screen Stack Dialog Script Namespace"], guide["YourProduct.View.Dialog"]);
        }

        static void CreateTextTableEditorSettings()
        {
            var guide = new GuideSection("3-1");
            ExecuteMenu(guide["Lighthouse > TextTable > Open Editor"]);
            var settings = Load<ScriptableObject>(guide[$"{Settings}/TextTableEditorSettings.asset"]);
            var folder = Get(settings, guide["Text Table Folder Path"]);
            CoreCheck.Check(folder == guide["Assets/StreamingAssets/TextTables"], $"The default folder is {folder}.");
        }

        static void CreateInputActions()
        {
            var guide = new GuideSection("4-2");
            CheckMenu(guide["Assets > Create > Input Actions"]);

            var folder = guide["StaticResources/InputActions"];
            CoreCheck.CreateFolder($"{Runtime}/{folder}");
            var path = $"{Runtime}/{folder}/InputActions.inputactions";
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.AddActionMap(guide["Scene"]).AddAction(guide["Back"], InputActionType.Button, "<Keyboard>/escape");
            File.WriteAllText(path, asset.ToJson());
            AssetDatabase.ImportAsset(path);

            var importer = AssetImporter.GetAtPath(path);
            var serializedObject = new SerializedObject(importer);
            serializedObject.FindProperty("m_GenerateWrapperCode").boolValue = guide["Generate C# Class"] != null;
            serializedObject.FindProperty("m_WrapperCodePath").stringValue = guide[$"{Scripts}/Input/InputActions.cs"];
            serializedObject.FindProperty("m_WrapperClassName").stringValue = guide["InputActions"];
            serializedObject.FindProperty("m_WrapperCodeNamespace").stringValue = guide["YourProduct.Input"];
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
            CoreCheck.Check(File.Exists($"{Scripts}/Input/InputActions.cs"), "The C# class was not generated.");
        }

        static void CreateInputBlocker()
        {
            var guide = new GuideSection("4-4");
            var root = new GameObject(guide["InputBlocker"]);
            var canvasObject = AddCanvas(root, "Canvas", 0);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            var blocker = AddChild(canvasObject, guide["Blocker"], typeof(LHRaycastTargetObject));
            Stretch(blocker);
            blocker.SetActive(false);

            var inputBlocker = root.AddComponent<LHInputBlocker>();
            Set(inputBlocker, guide["Blocker Canvas"], canvas);
            Set(inputBlocker, guide["System Block Sorting Order"], int.Parse(guide["10000"]));
            Set(inputBlocker, guide["Block Sorting Order"], int.Parse(guide["1000"]));
            Set(inputBlocker, guide["Blocker Object"], blocker);
            SavePrefab(root, $"{Resources}/LighthouseImplement/InputBlocker.prefab");
        }

        static void CreateLifetimeScopeAssets()
        {
            var guide = new GuideSection("4-5");
            const string folder = Resources + "/LifetimeScope";
            const string implementFolder = Resources + "/LighthouseImplement";

            var productRoot = new GameObject("ProductLifetimeScope");
            var productScope = AddComponent(productRoot, "ProductLifetimeScope");
            Set(productScope, "Product Lifetime Scope Settings",
                CreateAsset(guide["Assets > Create > YourProduct > ProductLifetimeScopeSettings"], $"{folder}/{guide["ProductLifetimeScopeSettings.asset"]}"));
            Set(productScope, "Canvas Scene Object Prefab", Load<GameObject>($"{implementFolder}/{guide["CanvasSceneObject.prefab"]}").GetComponent<LHCanvasSceneObject>());
            Set(productScope, "Input Blocker Prefab", Load<GameObject>($"{implementFolder}/{guide["InputBlocker.prefab"]}").GetComponent<LHInputBlocker>());

            if (GuideSection.IsInstalled("Language"))
            {
                var languages = CreateAsset(guide["Assets > Create > Lighthouse > Language > Supported Language Settings"], $"{folder}/{guide["SupportedLanguageSettings.asset"]}");
                Set(languages, guide["Supported Languages"], new[] { "en", "ja" });
                Set(languages, guide["Default Language"], "en");
                Set(productScope, "Supported Language Settings", languages);
            }

            if (GuideSection.IsInstalled("Font"))
            {
                CheckMenu(guide["Window > TextMeshPro > Import TMP Essential Resources"]);
                CheckMenu(guide["Assets > Create > TextMeshPro > Font Asset > SDF"]);
                Set(productScope, "Language Font Settings",
                    CreateAsset(guide["Assets > Create > Lighthouse > Font > Language Font Settings"], $"{folder}/{guide["LanguageFontSettings.asset"]}"));
            }

            var productPrefab = SavePrefab(productRoot, $"{folder}/{guide["ProductLifetimeScope.prefab"]}");

            var rootSettings = CreateAsset(guide["Assets > Create > YourProduct > RootLifetimeScopeSettings"], $"{folder}/{guide["RootLifetimeScopeData.asset"]}");
            Set(rootSettings, guide["Product Lifetime Scope Prefab"], productPrefab.GetComponent<LifetimeScope>());

            var rootObject = new GameObject("RootLifetimeScope");
            Set(AddComponent(rootObject, "RootLifetimeScope"), guide["Root Lifetime Scope Settings"], rootSettings);
            var rootPrefab = SavePrefab(rootObject, $"{folder}/{guide["RootLifetimeScope.prefab"]}");

            // This menu asks for a file name, so the check does the same without it.
            CheckMenu(guide["Assets > Create > VContainer > VContainer Settings"]);
            var settings = ScriptableObject.CreateInstance<VContainerSettings>();
            AssetDatabase.CreateAsset(settings, $"{folder}/{guide["VContainerSettings.asset"]}");
            PlayerSettings.SetPreloadedAssets(PlayerSettings.GetPreloadedAssets().Append(settings).ToArray());
            Set(settings, guide["Root Lifetime Scope"], rootPrefab.GetComponent<LifetimeScope>());
        }

        static void CreateSceneFiles()
        {
            var guide = new GuideSection("6-1");
            var paths = new[]
            {
                $"{Scenes}/Launcher.unity",
                $"{Scenes}/MainScene/{guide["Title/Title.unity"]}",
                $"{Scenes}/MainScene/{guide["Home/Home.unity"]}",
                $"{Scenes}/ModuleScene/{guide["Background/Background.unity"]}"
            };
            foreach (var path in paths.Skip(1))
            {
                CreateEmptyScene(path);
            }

            EditorBuildSettings.scenes = paths.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
        }

        static void CheckSceneIds()
        {
            var files = Directory.GetFiles(Generated, "*.cs").Select(Path.GetFileName).ToArray();
            CoreCheck.Check(files.Length == 2, $"The scene ids are in {string.Join(", ", files)}.");
        }

        static void GenerateSceneScripts()
        {
            var guide = new GuideSection("7-1");
            CheckMenu(guide["Lighthouse > Generate > Open Scene scripts generator"]);
            GenerateSceneScript(SceneType.MainScene, guide["CanvasMainSceneBase"], guide["Title"]);
            GenerateSceneScript(SceneType.MainScene, guide["CanvasMainSceneBase"], guide["Home"]);
            GenerateSceneScript(SceneType.ModuleScene, guide["CanvasModuleSceneBase"], guide["Background"]);
        }

        static void GenerateSceneScript(SceneType sceneType, string baseClassName, string sceneName)
        {
            var settings = Load<GenerateSettings>($"{Settings}/GenerateSettings.asset");
            var template = settings.SceneScriptTemplates.Single(x => x.TemplateName == $"Default{sceneType}Template");
            var baseClass = SceneScriptGenerator.CollectBaseClasses(sceneType).Single(x => x.TypeName == baseClassName);
            SceneScriptGenerator.GenerateFiles(sceneName, sceneType, baseClass, settings, template);
        }

        static void BuildSceneObjects()
        {
            var guide = new GuideSection("8-1");
            BuildSceneObject(guide, $"{Scenes}/MainScene/Title/Title.unity", "Title", "TitleScene", 0);
            BuildSceneObject(guide, $"{Scenes}/MainScene/Home/Home.unity", "Home", "HomeScene", 0);
            BuildSceneObject(guide, $"{Scenes}/ModuleScene/Background/Background.unity", "Background", "BackgroundModuleScene", int.Parse(guide["-100"]));
            EditScene($"{Scenes}/ModuleScene/Background/Background.unity", () =>
            {
                var image = AddChild(GameObject.Find("Canvas"), "Image", typeof(Image));
                image.GetComponent<Image>().color = new Color(0.2f, 0.3f, 0.5f);
                Stretch(image);
            });
        }

        static void BuildSceneObject(GuideSection guide, string path, string sceneName, string className, int sortingOrder)
        {
            EditScene(path, () =>
            {
                var root = new GameObject(className);
                var scene = AddComponent(root, className);
                var scope = AddComponent(root, $"{sceneName}LifetimeScope");
                var canvas = AddCanvas(root, "Canvas", sortingOrder);
                var view = AddComponent(canvas, $"{sceneName}View");

                Set(scene, guide["Canvas Group"], root.GetComponent<CanvasGroup>());
                Set(scene, guide["Canvas Initializer"], root.GetComponent<SceneCanvasInitializer>());
                Set(root.GetComponent<SceneCanvasInitializer>(), guide["Scene Canvas List"], new[] { canvas.GetComponent<Canvas>() });
                Set(scope, ObjectNames.NicifyVariableName(className), scene);
                Set(scope, $"{sceneName} View", view);
            });
        }

        static void ImportTextMeshPro()
        {
            new GuideSection("8-2")["TMP Essential Resources"].ToString();
            AssetDatabase.ImportPackage("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage", false);
        }

        static void AddButton(string section, string sceneName, string buttonName, string label, string textKey)
        {
            var guide = new GuideSection(section);
            EditScene($"{Scenes}/MainScene/{sceneName}/{sceneName}.unity", () =>
            {
                var canvas = GameObject.Find("Canvas");
                var button = CreateButton(canvas, guide[buttonName], guide[textKey]);
                Set(canvas.GetComponent($"{sceneName}View"), guide[label], button);
            });
        }

        static LHButton CreateButton(GameObject parent, string name, string textKey)
        {
            var gameObject = AddChild(parent, name, typeof(Image));
            gameObject.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 80);
            var button = gameObject.AddComponent<LHButton>();

            var label = AddChild(gameObject, "Label");
            if (GuideSection.IsInstalled("TextMeshPro"))
            {
                Set(AddComponent(label, "LHTextMeshPro"), "Text Key", textKey);
            }
            else
            {
                label.AddComponent<TextMeshProUGUI>().text = textKey;
            }

            Stretch(label);
            var text = label.GetComponent<TMP_Text>();
            text.color = Color.black;
            text.alignment = TextAlignmentOptions.Center;
            return button;
        }

        static void AddLaunchProcess()
        {
            var guide = new GuideSection("8-4");
            WriteFiles(guide);

            var path = $"{Scripts}/Core/{guide["ProductLifetimeScope"]}.cs";
            foreach (var line in guide.GetSnippet("builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();").Trim().Split('\n'))
            {
                ReplaceInFile(path, "// " + line, line);
            }
        }

        static void OpenLauncher()
        {
            EditorSceneManager.playModeStartScene = null;
            EditorSceneManager.OpenScene($"{Scenes}/Launcher.unity");
        }

        static void OpenTitle()
        {
            // PlayModeStartSceneSettings does this, but not in batch mode.
            EditorSceneManager.playModeStartScene = Load<SceneAsset>($"{Scenes}/Launcher.unity");
            EditorSceneManager.OpenScene($"{Scenes}/MainScene/Title/Title.unity");
            CheckEditorOnlyObject();
        }

        // What section 1-4 says about CanvasSceneEditorOnlyObject.prefab. GuidePlay checks that the object is gone in Play Mode.
        static void CheckEditorOnlyObject()
        {
            var objects = UnityEngine.Resources.FindObjectsOfTypeAll<DefaultCanvasSceneEditorOnlyObject>().Where(x => !EditorUtility.IsPersistent(x)).ToArray();
            CoreCheck.Check(objects.Length == 1, $"The open scene has {objects.Length} objects for the editor.");

            var camera = GameObject.Find("Canvas").GetComponent<Canvas>().worldCamera;
            CoreCheck.Check(camera != null && camera.transform.IsChildOf(objects[0].transform), "The Canvas is not shown through the UI camera.");
        }

        static void SetPlayModeStartScene()
        {
            var guide = new GuideSection("8-5");
            ExecuteMenu(guide["Lighthouse > Settings > PlayModeStartSceneSettings"]);
            var settings = Load<ScriptableObject>($"{Settings}/PlayModeStartSceneSettings.asset");
            Set(settings, guide["Enable Play Mode Start Scene"], true);
            Set(settings, guide["Start Scene"], Load<SceneAsset>($"{Scenes}/{guide["Launcher.unity"]}"));
        }

        static void ChangeBaseClass()
        {
            var guide = new GuideSection("8-7");
            foreach (var sceneName in new[] { "Title", "Home" })
            {
                var path = $"{Scripts}/View/Scene/MainScene/{sceneName}/{sceneName}Scene.cs";
                ReplaceInFile(path, guide["CanvasMainSceneBase<"], guide["YourProductCanvasMainSceneBase<"]);
                ReplaceInFile(path, guide["using Lighthouse.Scene.SceneBase;"], guide["using YourProduct.View.Base;"]);
            }
        }

        static void AssignAnimatorManagers()
        {
            var guide = new GuideSection("8-7");
            foreach (var sceneName in new[] { "Title", "Home" })
            {
                EditScene($"{Scenes}/MainScene/{sceneName}/{sceneName}.unity", () =>
                {
                    var root = GameObject.Find($"{sceneName}Scene");
                    var animatorManager = GetComponent(root, guide["LHSceneTransitionAnimatorManager"]);
                    Set(root.GetComponent($"{sceneName}Scene"), guide["Scene Transition Animator Manager"], animatorManager);
                });
            }
        }

        static void AddTransitionAnimator()
        {
            var guide = new GuideSection("8-7");
            var inClip = CreateClip(guide, "LogoIn", 0, GuidePlay.AnimatedLogoHeight);
            var outClip = CreateClip(guide, "LogoOut", GuidePlay.AnimatedLogoHeight, 0);
            EditScene($"{Scenes}/MainScene/Title/Title.unity", () =>
            {
                var logo = AddChild(GameObject.Find("Canvas"), "Logo", typeof(Image), typeof(Animator));
                var transitionAnimator = AddComponent(logo, guide["LHSceneTransitionAnimator"]);
                Set(transitionAnimator, guide["In Animation Clips"], new[] { inClip });
                Set(transitionAnimator, guide["Out Animation Clips"], new[] { outClip });
            });

            OpenLauncher();
        }

        static AnimationClip CreateClip(GuideSection guide, string name, float from, float to)
        {
            // In batch mode, Unity does not ask for the name.
            ExecuteMenu(guide["Assets > Create > Animation > Animation Clip"]);
            var path = $"{Resources}/{name}.anim";
            var error = AssetDatabase.MoveAsset("Assets/New Animation.anim", path);
            CoreCheck.Check(error == "", $"The clip was not created: {error}");

            var clip = Load<AnimationClip>(path);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(RectTransform), "m_AnchoredPosition.y"), AnimationCurve.Linear(0, from, 0.3f, to));
            return clip;
        }

        // The check builds no player, and Unity ignores a wrong name. So at least the names must be right.
        static void CreateLinkFile()
        {
            var guide = new GuideSection("8-9");
            var content = guide.GetSnippet("<linker>");
            WriteFile(guide["Assets/link.xml"], content);

            var assemblies = CompilationPipeline.GetAssemblies().Select(x => x.name).ToArray();
            var names = XDocument.Parse(content).Descendants("assembly").Select(x => x.Attribute("fullname").Value).ToArray();
            CoreCheck.Check(names.Length > 0 && names.All(assemblies.Contains), $"There are not all of these assemblies: {string.Join(", ", names)}.");
        }

        static void CreateScreenStackSceneFile()
        {
            var path = new GuideSection("9-1")[$"{Scenes}/ModuleScene/ScreenStack/ScreenStack.unity"];
            CreateEmptyScene(path);
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(path, true)).ToArray();
        }

        static void GenerateDialog()
        {
            var guide = new GuideSection("9-2");
            CheckMenu(guide["Lighthouse > Generate > Open ScreenStack scripts generator"]);
#if WITH_SCREENSTACK
            var settings = Load<LighthouseExtends.ScreenStack.Editor.ScriptableObject.ScreenStackGenerateSettings>($"{Settings}/ScreenStackGenerateSettings.asset");
            var baseClass = LighthouseExtends.ScreenStack.Editor.ScriptGenerator.ScreenStackDialogScriptGenerator.CollectBaseClasses().Single();
            LighthouseExtends.ScreenStack.Editor.ScriptGenerator.ScreenStackDialogScriptGenerator.GenerateFiles(
                guide["Message"], baseClass, settings, settings.ScreenStackScriptTemplates.Single());
#endif
        }

        static void BuildScreenStackScene()
        {
            var guide = new GuideSection("9-4");

            var blocker = new GameObject(guide["ScreenStackBackgroundInputBlocker"], typeof(RectTransform), typeof(LHRaycastTargetObject));
            Set(AddComponent(blocker, "ScreenStackBackgroundInputBlocker"), guide["Raycast Target Object"], blocker.GetComponent<LHRaycastTargetObject>());
            var blockerPrefab = SavePrefab(blocker, $"{Resources}/LighthouseImplement/{guide["ScreenStackBackgroundInputBlocker.prefab"]}");

            EditScene($"{Scenes}/ModuleScene/ScreenStack/{guide["ScreenStack.unity"]}", () =>
            {
                var root = new GameObject(guide["ScreenStackModuleScene"]);
                var scene = AddComponent(root, "ScreenStackModuleScene");
                var scope = AddComponent(root, guide["ScreenStackLifetimeScope"]);
                var canvasController = AddComponent(root, guide["ScreenStackCanvasController"]);
                var canvas = AddCanvas(root, "Canvas", int.Parse(guide["600"])).GetComponent<Canvas>();
                var systemCanvas = AddCanvas(root, guide["SystemCanvas"], int.Parse(guide["1100"])).GetComponent<Canvas>();

                Set(scene, guide["Canvas Group"], root.GetComponent<CanvasGroup>());
                Set(scene, guide["Canvas Initializer"], root.GetComponent<SceneCanvasInitializer>());
                Set(scope, guide["Screen Stack Module Scene Base"], scene);
                Set(scope, guide["Screen Stack Canvas Controller"], canvasController);
                Set(scope, guide["Background Input Blocker Prefab"], blockerPrefab.GetComponent("ScreenStackBackgroundInputBlocker"));
                Set(canvasController, guide["Default Layer Canvas"], canvas);
                Set(canvasController, guide["System Layer Canvas"], systemCanvas);
                Set(root.GetComponent<SceneCanvasInitializer>(), guide["Scene Canvas List"], new[] { canvas, systemCanvas });
            });

            const string firstLine = "static readonly ModuleSceneId[] RequireModuleSceneIds =";
            CoreCheck.Check(guide.GetSnippet(firstLine).Contains("YourProductModuleSceneId.ScreenStack,"), "The guide does not add the module scene.");
            ReplaceInFile($"{Scripts}/Core/{guide["SceneGroupProvider"]}.cs",
                firstLine + "\n        {\n        };",
                firstLine + "\n        {\n            YourProductModuleSceneId.ScreenStack,\n        };");
        }

        static void CreateDialogPrefab()
        {
            var guide = new GuideSection("9-5");
            var root = new GameObject("MessageDialog", typeof(RectTransform), typeof(Image)) { layer = LayerMask.NameToLayer("UI") };
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(600, 400);
            root.GetComponent<Image>().color = new Color(0.8f, 0.8f, 0.8f);
            var dialog = AddComponent(root, guide["MessageDialog"]);
            var view = AddComponent(root, guide["MessageView"]);
            Set(dialog, guide["Message View"], view);
            Set(view, guide["Close Button"], CreateButton(root, guide["CloseButton"], guide["DialogClose"]));

            var folder = HasAddressable ? guide[$"{Runtime}/AddressableAssets"] : guide[$"{Runtime}/Resources"];
            var path = $"{folder}/{guide["MessageDialog.prefab"]}";
            SavePrefab(root, path);
            if (!HasAddressable)
            {
                return;
            }

            CheckMenu(guide["Window > Asset Management > Addressables > Groups"]);
#if WITH_ADDRESSABLES
            var settings = UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject.GetSettings(true);
            settings.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(path), settings.DefaultGroup).address = "MessageDialog";
#endif
        }

        // The examples of the guide that are only parts of files.
        static void WriteExamples()
        {
            var retry = new GuideSection("5-3").GetSnippet("async UniTask LaunchWithRetry(CancellationToken cancellation)");
            var reboot = new GuideSection("5-4").GetSnippet("try");
            var automatic = new GuideSection("8-6").GetSnippet("async UniTaskVoid GoToTitle(CancellationToken cancellationToken)");
            var save = new GuideSection("8-8").GetSnippet("public override async UniTask SaveSceneState(CancellationToken cancelToken)");
            var redirect = new GuideSection("8-8").GetSnippet("// Example: detect expiry inside TransitionData and redirect to a different screen");
            WriteFile($"{Scripts}/Examples.cs", $@"
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using UnityEngine;
using YourProduct.View.Scene.MainScene.Home;
using YourProduct.View.Scene.MainScene.Title;

namespace YourProduct.Examples
{{
    interface ILaunchErrorView {{ UniTask WaitForRetryClick(CancellationToken cancellation); }}
    class RetryExample {{ IApplicationLauncher applicationLauncher = null; ILaunchErrorView launchErrorView = null; {retry} }}
    class RebootExample {{ IApplicationLauncher applicationLauncher = null; ISceneManager sceneManager = null; async UniTask Run() {{ {reboot} }} }}
    class AutomaticExample {{ ISceneManager sceneManager = null; {automatic} }}
    abstract class SaveExample : HomeScene {{ protected abstract UniTask SaveProgress(CancellationToken cancelToken); {save} }}
    abstract class RedirectExample : TransitionDataBase {{ protected abstract UniTask<bool> CheckEventExpired(CancellationToken ct); {redirect} }}
}}
");
        }
    }
}
