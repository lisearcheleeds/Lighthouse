using System;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace InstallCheck
{
    /// <summary>
    /// Follows Docs/en/setup in a new project and plays the result.
    /// Runs in one Unity process without -quit. Every stage starts when the scripts of the stage before it are compiled,
    /// and compiling and playing reload the scripts, so the progress is kept in SessionState.
    /// </summary>
    public static class GuideCheck
    {
        const string StageKey = "InstallCheck.Guide.Stage";
        const string IsStartedKey = "InstallCheck.Guide.IsStarted";
        const string StartTimeKey = "InstallCheck.Guide.StartTime";
        const string IsPlayedKey = "InstallCheck.Guide.IsPlayed";

        // The template has materials of an older URP. Unity upgrades them once and shows a dialog, which is an error in batch mode.
        const string TemplateUpgradeDialog = "DisplayDialog: URP Material upgrade";

        const float StageTimeLimitSeconds = 300;
        const int IdleUpdates = 10;

        static int idleUpdates;
        static bool isPlayRunning;
        static bool isEditorPrepared;

        public static void Run()
        {
            SessionState.SetInt(StageKey, 0);
            Resume();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (SessionState.GetInt(StageKey, -1) < 0)
            {
                return;
            }

            // Also from other threads: the generated input class asserts in its finalizer.
            Application.logMessageReceivedThreaded += OnLog;
            EditorApplication.update += Update;
        }

        static void Update()
        {
            var index = SessionState.GetInt(StageKey, 0);
            var stage = GuideStages.All[index];
            try
            {
                if (!isEditorPrepared)
                {
                    isEditorPrepared = true;
                    GuideEditor.EnableSceneEditProcessor();
                }

                if (SessionState.GetBool(IsStartedKey, false))
                {
                    var seconds = EditorApplication.timeSinceStartup - SessionState.GetFloat(StartTimeKey, 0);
                    CoreCheck.Check(seconds < StageTimeLimitSeconds, "Took too long.");
                }

                if (EditorApplication.isPlaying)
                {
                    if (!isPlayRunning && !SessionState.GetBool(IsPlayedKey, false))
                    {
                        isPlayRunning = true;
                        Play(stage).Forget();
                    }

                    return;
                }

                if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    idleUpdates = 0;
                    return;
                }

                CoreCheck.Check(!EditorUtility.scriptCompilationFailed, "The project does not compile.");
                if (idleUpdates++ < IdleUpdates)
                {
                    return;
                }

                idleUpdates = 0;
                if (!SessionState.GetBool(IsStartedKey, false))
                {
                    Debug.Log($"[InstallCheck] Guide {stage.Name}");
                    SessionState.SetBool(IsStartedKey, true);
                    SessionState.SetBool(IsPlayedKey, false);
                    SessionState.SetFloat(StartTimeKey, (float)EditorApplication.timeSinceStartup);
                    stage.Run?.Invoke();
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh();
                    if (stage.Play != null)
                    {
                        EditorApplication.EnterPlaymode();
                    }

                    return;
                }

                CoreCheck.Check(stage.Play == null || SessionState.GetBool(IsPlayedKey, false), "Play Mode did not start.");
                stage.Verify?.Invoke();
                SessionState.SetBool(IsStartedKey, false);
                SessionState.SetInt(StageKey, index + 1);
                if (index + 1 == GuideStages.All.Length)
                {
                    Exit(0);
                }
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static async UniTaskVoid Play(GuideStage stage)
        {
            try
            {
                await stage.Play();
                SessionState.SetBool(IsPlayedKey, true);
                EditorApplication.ExitPlaymode();
            }
            catch (Exception e)
            {
                Fail(e.ToString());
            }
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Log && type != LogType.Warning && !condition.StartsWith(TemplateUpgradeDialog))
            {
                // Not from here: this can be another thread, and logging inside of a log callback does nothing.
                EditorApplication.delayCall += () => Fail($"An error was logged: {condition}\n{stackTrace}");
            }
        }

        static void Fail(string message)
        {
            var index = SessionState.GetInt(StageKey, -1);
            if (index < 0)
            {
                return;
            }

            Application.logMessageReceivedThreaded -= OnLog;
            Debug.LogError($"[InstallCheck] Guide {GuideStages.All[index].Name}: {message}");
            Exit(1);
        }

        static void Exit(int code)
        {
            SessionState.SetInt(StageKey, -1);
            EditorApplication.update -= Update;
            EditorApplication.Exit(code);
        }
    }

    /// <summary>
    /// Run does what the guide says. Then the check waits for the compiler, plays when there is something to play, and calls Verify.
    /// </summary>
    public sealed class GuideStage
    {
        public string Name { get; }
        public Action Run { get; }
        public Func<UniTask> Play { get; }
        public Action Verify { get; }

        public GuideStage(string name, Action run = null, Func<UniTask> play = null, Action verify = null)
        {
            Name = name;
            Run = run;
            Play = play;
            Verify = verify;
        }
    }
}
