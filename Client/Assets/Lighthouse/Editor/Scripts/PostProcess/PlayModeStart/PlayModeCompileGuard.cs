using UnityEditor;
using UnityEditor.Compilation;

namespace Lighthouse.Editor.PostProcess.PlayModeStart
{
    /// <summary>
    /// Cancels entering Play Mode while scripts need compiling or are compiling.
    /// With domain reload on entering Play Mode disabled, a compile and domain reload that cut into the entry
    /// run the first scene before its injection and fail. The guard stops the entry loudly instead of waiting for the compile.
    /// Never calls AssetDatabase.Refresh: a refresh here could itself start the compile and reload, and would discard
    /// edits applied with Auto Refresh held off (hot reload, test runs that skip compiling).
    /// Does not read PlayModeStartSceneProcessor or PlayModeTestRunGuard; test runs get the same check.
    /// Acts only when Enter Play Mode Options are enabled with DisableDomainReload (read each time). With domain reload
    /// on, a compile and reload during the entry are Unity's normal path and must not be cancelled.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayModeCompileGuard
    {
        // The compile that follows a cancel clears the Console when Clear on Recompile is on, so the error is kept
        // here across the reload and logged again once by the next domain.
        const string PendingErrorKey = "Lighthouse.PlayModeCompileGuard.PendingError";

        // True only between ExitingEditMode and the end of that entry (EnteredPlayMode, EnteredEditMode or a cancel).
        // The compile and reload notices also come for ordinary edit-mode compiles and during Play, so this tells
        // the entry apart, and clearing it on cancel keeps one error per cancelled entry.
        // Not stored in SessionState: every notice that can cancel comes before the reload, so the value is not needed after it.
        static bool isEnteringPlayMode;

        static PlayModeCompileGuard()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            CompilationPipeline.compilationStarted -= OnCompilationStarted;
            CompilationPipeline.compilationStarted += OnCompilationStarted;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;

            var pendingError = SessionState.GetString(PendingErrorKey, string.Empty);
            if (pendingError.Length > 0)
            {
                SessionState.EraseString(PendingErrorKey);
                LHLogger.LogError(pendingError);
            }
        }

        // ExitingEditMode: cancels when a compile is already running before the entry starts.
        // EnteredPlayMode: cancels when the refresh during the entry started a compile.
        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            switch (change)
            {
                case PlayModeStateChange.ExitingEditMode:
                    isEnteringPlayMode = IsDomainReloadDisabled();
                    if (isEnteringPlayMode && EditorApplication.isCompiling)
                    {
                        Cancel("scripts are compiling");
                    }

                    break;
                case PlayModeStateChange.EnteredPlayMode:
                    // Unity's own refresh at the entry runs after ExitingEditMode, so the compile it requests is
                    // first visible here, before the compile finishes and reloads the domain under the first scene.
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

        // The refresh that Unity runs while entering Play Mode finds the script changes and starts the compile
        // after ExitingEditMode, so the compile start during the entry is the earliest point to cancel.
        static void OnCompilationStarted(object context)
        {
            if (IsEntryActive())
            {
                Cancel("a script compilation started while entering Play Mode");
            }
        }

        // A reload during the entry is what breaks the first scene, so a reload during the entry is also
        // cancelled here when the compile start was not seen (forced domain reload).
        static void OnBeforeAssemblyReload()
        {
            if (IsEntryActive())
            {
                Cancel("an assembly reload started while entering Play Mode");
            }
        }

        // isPlayingOrWillChangePlaymode drops to false when another handler cancels the entry without EnteredEditMode,
        // so a flag left set cannot cancel a later edit-mode compile.
        static bool IsEntryActive()
        {
            return isEnteringPlayMode && EditorApplication.isPlayingOrWillChangePlaymode && IsDomainReloadDisabled();
        }

        static bool IsDomainReloadDisabled()
        {
            return EditorSettings.enterPlayModeOptionsEnabled
                && (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) != 0;
        }

        // Clearing the flag before the error keeps one error per cancelled entry when both notices come.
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
