using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using Lighthouse.Input;
using Lighthouse.Scene;
using LighthouseExtends.UIComponent.EditorTool;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace InstallCheck
{
    /// <summary>
    /// Plays the result of the guide with real raycasts, so a covered button or a wrong Canvas is an error.
    /// </summary>
    static class GuidePlay
    {
        public const float AnimatedLogoHeight = 150;

        const double TimeLimitSeconds = 30;

        public static async UniTask TitleAndHome()
        {
            // Checked before anything else: an object that got into Play Mode can disappear again later.
            CoreCheck.Check(Resources.FindObjectsOfTypeAll<DefaultCanvasSceneEditorOnlyObject>().All(EditorUtility.IsPersistent),
                "The object for the editor got into Play Mode.");

            await WaitForScene("Title");
            CoreCheck.Check(!IsLoaded("Launcher"), "The Launcher scene is still loaded.");
            CheckSingle<Camera>();
            CheckSingle<AudioListener>();
            CheckSingle<EventSystem>();
            CheckText("StartButton", "TitleStart");
            SaveScreenshot("title");

            Click("StartButton");
            await WaitForScene("Home");
            CoreCheck.Check(IsLoaded("Background"), "The module scene of the home scene is not loaded.");
            CoreCheck.Check(!IsLoaded("Title"), "The title scene is still loaded.");
            SaveScreenshot("home");
        }

        // The logo is at 0 in the scene. Only the clip moves it to the other height.
        public static async UniTask Animation()
        {
            await WaitForScene("Title");
            var height = ((RectTransform)Find("Logo").transform).anchoredPosition.y;
            CoreCheck.Check(Mathf.Approximately(height, AnimatedLogoHeight), $"The in-animation ended at {height}.");

            Click("StartButton");
            await WaitForScene("Home");
        }

        public static async UniTask Dialog()
        {
            await OpenDialog();
            CheckText("CloseButton", "DialogClose");
            SaveScreenshot("dialog");
            Click("CloseButton");
            await WaitFor(() => GameObject.Find("CloseButton") == null, "the dialog to close");

            // Nothing may stay in front of the scene.
            await OpenDialog(false);
        }

        // The Back action closes the dialog first, and leaves the scene only after that. While the input is blocked, it does nothing.
        public static async UniTask Back()
        {
            await OpenDialog();

            // The click has selected the button behind the dialog. Enter must not open a second dialog with it.
            CoreCheck.Check(EventSystem.current.currentSelectedGameObject == Find("OpenDialogButton"), "The button behind the dialog is not selected.");
            await Press(Key.Enter);
            await Press(Key.Escape);
            await WaitFor(() => GameObject.Find("CloseButton") == null, "the dialog to close");
            CoreCheck.Check(IsLoaded("Home"), "The Back action also left the scene behind the dialog.");

            // Like during the animations of a transition.
            using (Resolve<IInputBlocker>().Block<object>())
            {
                await Press(Key.Escape);
            }

            CoreCheck.Check(IsLoaded("Home") && !Resolve<ISceneManager>().IsTransition, "The Back action works while the input is blocked.");

            await Press(Key.Escape);
            CoreCheck.Check(Resolve<ISceneManager>().IsTransition, "The transition has not started or ended too early.");
            await Press(Key.Escape);
            await WaitForScene("Title");
        }

        // Starts again from the home scene, and plays once more. Dialogs that are open must not stay.
        public static async UniTask Reboot()
        {
            await OpenHomeAndDialog();
            await Resolve<IApplicationLauncher>().Reboot();

            await WaitForScene("Title");
            CoreCheck.Check(!IsLoaded("Launcher"), "The Launcher scene is still loaded.");
            CoreCheck.Check(!IsLoaded("Home"), "The home scene is still loaded.");
            CoreCheck.Check(GameObject.Find("CloseButton") == null, "The dialog is still open.");
            CheckSingle<Camera>();
            CheckSingle<AudioListener>();
            CheckSingle<EventSystem>();
            await OpenHomeAndDialog();
        }

        static async UniTask OpenHomeAndDialog()
        {
            await OpenHome();
            if (GuideSection.IsInstalled("ScreenStack"))
            {
                await OpenDialog(false);
            }
        }

        static async UniTask OpenHome()
        {
            await WaitForScene("Title");
            Click("StartButton");
            await WaitForScene("Home");
        }

        static async UniTask OpenDialog(bool isFirst = true)
        {
            if (isFirst)
            {
                await OpenHome();
                CheckText("OpenDialogButton", "HomeOpenDialog");
            }

            var openButton = Find("OpenDialogButton");
            Click("OpenDialogButton");
            await WaitFor(() => GameObject.Find("CloseButton") != null, "the dialog to open");
            await WaitFor(() => Raycast(openButton) != openButton, "the button behind the dialog to be blocked");
            await WaitFor(() => Raycast(Find("CloseButton")) == Find("CloseButton"), "the button of the dialog");
        }

        static async UniTask Press(Key key)
        {
            // Without this, a game view without focus gets no input.
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;

            var keyboard = InputSystem.GetDevice<Keyboard>() ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled)
            {
                // The game view lost the focus before the settings above, and the keyboard is still there from an earlier section.
                InputSystem.EnableDevice(keyboard);
            }

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            await UniTask.DelayFrame(2);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            await UniTask.DelayFrame(2);
        }

        static async UniTask WaitForScene(string name)
        {
            await WaitFor(() => IsLoaded(name) && !Resolve<ISceneManager>().IsTransition, $"the scene {name}");
        }

        static async UniTask WaitFor(Func<bool> condition, string description)
        {
            var end = Time.realtimeSinceStartupAsDouble + TimeLimitSeconds;
            while (!condition())
            {
                CoreCheck.Check(Time.realtimeSinceStartupAsDouble < end, $"Waited too long for {description}.");
                await UniTask.Yield();
            }

            // uGUI knows the new graphics after they were drawn.
            await UniTask.DelayFrame(2);
        }

        static bool IsLoaded(string sceneName)
        {
            return UnityEngine.SceneManagement.SceneManager.GetSceneByName(sceneName).isLoaded;
        }

        static T Resolve<T>()
        {
            var scope = Object.FindObjectsByType<LifetimeScope>(FindObjectsSortMode.None).Single(x => x.GetType().Name == "ProductLifetimeScope");
            return scope.Container.Resolve<T>();
        }

        static void Click(string buttonName)
        {
            var button = Find(buttonName);
            var hit = Raycast(button);
            CoreCheck.Check(hit == button, $"A click on {buttonName} hits {(hit == null ? "nothing" : hit.name)}.");

            var eventData = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(button, eventData, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button, eventData, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button, eventData, ExecuteEvents.pointerClickHandler);
        }

        // What a click in the middle of the object reaches: the button there, or whatever is in front of it.
        static GameObject Raycast(GameObject target)
        {
            var rectTransform = (RectTransform)target.transform;
            var camera = target.GetComponentInParent<Canvas>().rootCanvas.worldCamera;
            var eventData = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(camera, rectTransform.TransformPoint(rectTransform.rect.center))
            };

            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);
            var hit = results.Select(result => result.gameObject).FirstOrDefault();
            return hit == null ? null : ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit) ?? hit;
        }

        static GameObject Find(string name)
        {
            var gameObject = GameObject.Find(name);
            CoreCheck.Check(gameObject != null, $"There is no active {name}.");
            return gameObject;
        }

        // Also finds what a search in the scenes does not, for example an object that the editor left behind.
        static void CheckSingle<T>() where T : Component
        {
            var objects = Resources.FindObjectsOfTypeAll<T>()
                .Where(x => !EditorUtility.IsPersistent(x) && !x.gameObject.hideFlags.HasFlag(HideFlags.HideInHierarchy))
                .Select(x => x.transform.root.name)
                .ToArray();
            CoreCheck.Check(objects.Length == 1, $"There are {objects.Length} components of the type {typeof(T).Name}: {string.Join(", ", objects)}.");
        }

        static void CheckText(string buttonName, string textKey)
        {
            var expected = textKey;
            if (GuideSection.IsInstalled("TextTable"))
            {
                var language = Application.systemLanguage == SystemLanguage.Japanese ? "ja" : "en";
                var line = File.ReadLines($"Assets/StreamingAssets/TextTables/Global.{language}.tsv").Single(x => x.StartsWith(textKey + "\t"));
                expected = line.Substring(textKey.Length + 1);
            }

            var text = Find(buttonName).GetComponentInChildren<TMP_Text>().text;
            CoreCheck.Check(text == expected, $"{buttonName} shows '{text}' and not '{expected}'.");
        }

        // For people: the check itself does not look at the pictures.
        static void SaveScreenshot(string name)
        {
            var camera = Object.FindFirstObjectByType<Camera>();
            var renderTexture = new RenderTexture(960, 540, 24);
            var texture = new Texture2D(renderTexture.width, renderTexture.height, TextureFormat.RGB24, false);
            camera.targetTexture = renderTexture;
            camera.Render();
            camera.targetTexture = null;

            RenderTexture.active = renderTexture;
            texture.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes($"Guide/{name}.png", texture.EncodeToPNG());
            Object.Destroy(texture);
            Object.Destroy(renderTexture);
        }
    }
}
