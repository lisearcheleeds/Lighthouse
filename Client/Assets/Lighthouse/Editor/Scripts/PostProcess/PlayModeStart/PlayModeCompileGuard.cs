using Lighthouse.Editor.Menu;
using Lighthouse.Editor.ScriptableObject;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace Lighthouse.Editor.PostProcess.PlayModeStart
{
    /// <summary>
    /// Cancels entering Play Mode while scripts are compiling, because the reload that follows would run the first scene
    /// before its injection. Off by default, see PlayModeStartSceneSettings.
    /// Acts only when domain reload is disabled. With domain reload, a compile during the entry is the normal path of Unity.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayModeCompileGuard
    {
        // Clear on Recompile can clear the error, so the next domain logs it again.
        const string PendingErrorKey = "Lighthouse.PlayModeCompileGuard.PendingError";

        // The compile and reload events also come outside of the entry.
        static bool isEnteringPlayMode;

        static PlayModeCompileGuard()
        {
            if (Application.isBatchMode || BuildPipeline.isBuildingPlayer)
            {
                return;
            }

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            CompilationPipeline.compilationStarted -= OnCompilationStarted;
            CompilationPipeline.compilationStarted += OnCompilationStarted;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;

            var pendingError = SessionState.GetString(PendingErrorKey, string.Empty);
            if (0 < pendingError.Length)
            {
                SessionState.EraseString(PendingErrorKey);
                LHLogger.LogError(pendingError);
            }
        }

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            switch (change)
            {
                case PlayModeStateChange.ExitingEditMode:
                    isEnteringPlayMode = IsDomainReloadDisabled() && IsEnabled();
                    if (isEnteringPlayMode && EditorApplication.isCompiling)
                    {
                        Cancel("scripts are compiling");
                    }

                    break;
                case PlayModeStateChange.EnteredPlayMode:
                    // Unity refreshes the assets after ExitingEditMode, and that can start a compile.
                    if (IsEntryActive() && EditorApplication.isCompiling)
                    {
                        Cancel("scripts started compiling while entering Play Mode");
                        break;
                    }

                    isEnteringPlayMode = false;
                    break;
                case PlayModeStateChange.EnteredEditMode:
                    isEnteringPlayMode = false;
                    break;
            }
        }

        static void OnCompilationStarted(object context)
        {
            if (IsEntryActive())
            {
                Cancel("a script compilation started while entering Play Mode");
            }
        }

        // A reload can also be forced without a compile.
        static void OnBeforeAssemblyReload()
        {
            if (IsEntryActive())
            {
                Cancel("an assembly reload started while entering Play Mode");
            }
        }

        // When something else cancels the entry, EnteredEditMode does not come and only isPlayingOrWillChangePlaymode tells it.
        static bool IsEntryActive()
        {
            return isEnteringPlayMode && EditorApplication.isPlayingOrWillChangePlaymode && IsDomainReloadDisabled();
        }

        static bool IsEnabled()
        {
            var settings = LighthouseEditor.GetOrCreateSettings<PlayModeStartSceneSettings>();
            return settings != null && settings.EnablePlayModeCompileGuard;
        }

        static bool IsDomainReloadDisabled()
        {
            return EditorSettings.enterPlayModeOptionsEnabled
                && (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) != 0;
        }

        // The flag is cleared first, because several of the events can come for one entry.
        static void Cancel(string reason)
        {
            isEnteringPlayMode = false;
            EditorApplication.isPlaying = false;
            var error = $"[PlayModeCompileGuard] Entering Play Mode was cancelled because {reason}. Wait for the compilation to finish, then enter Play Mode again.";
            SessionState.SetString(PendingErrorKey, error);
            LHLogger.LogError(error);
        }
    }
}
