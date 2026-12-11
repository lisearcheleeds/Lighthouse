using System;
using UnityEditor;
using UnityEditor.SceneManagement;
#if LIGHTHOUSE_TEST_FRAMEWORK
using UnityEditor.TestTools.TestRunner.Api;
#endif

namespace Lighthouse.Editor.PostProcess.PlayModeStart
{
    /// <summary>
    /// The only owner of the "a test run is active" flag.
    /// Kept apart from PlayModeStartSceneProcessor so that the Test Framework types and the
    /// LIGHTHOUSE_TEST_FRAMEWORK define (versionDefines, optional reference) stay in this file only.
    /// Never writes EditorSceneManager.playModeStartScene; it only notifies through Changed.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayModeTestRunGuard
    {
        // The Test Framework creates this temporary scene for PlayMode tests. Depends on its naming; recheck when the Test Framework is updated.
        const string TestRunnerScenePathPrefix = "Assets/InitTestScene";

        // Not stored in SessionState. With domain reload enabled the flag returns to false on reload.
        // With domain reload disabled the flag survives, so it is cleared on RunFinished (only when not playing)
        // or on EnteredEditMode.
        // Written only by SetTestRunActive so that every change raises Changed.
        static bool isTestRunActive;

        internal static bool IsTestRunActive => isTestRunActive;

        // Raised once each time IsTestRunActive changes. Carries no value; read IsTestRunActive.
        internal static event Action Changed;

#if LIGHTHOUSE_TEST_FRAMEWORK
        // RegisterTestCallback keeps the callback instance in the Test Framework's holder.
        static readonly TestRunCallbacks testRunCallbacks = new TestRunCallbacks();
#endif

        static PlayModeTestRunGuard()
        {
#if LIGHTHOUSE_TEST_FRAMEWORK
            TestRunnerApi.RegisterTestCallback(testRunCallbacks);
#endif

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode && IsTestRunnerSceneActive())
            {
                // The PlayMode RunStarted is raised only after entering Play Mode, so the flag is set here first.
                // If entering Play Mode is cancelled the flag stays set; with domain reload enabled the next reload clears it.
                SetTestRunActive(true);
                return;
            }

            if (change == PlayModeStateChange.EnteredEditMode && isTestRunActive)
            {
                // With domain reload disabled the static flag survives RunFinished during Play Mode.
                SetTestRunActive(false);
            }
        }

        static bool IsTestRunnerSceneActive()
        {
            var activeScenePath = EditorSceneManager.GetActiveScene().path;
            return activeScenePath.StartsWith(TestRunnerScenePathPrefix, StringComparison.Ordinal);
        }

        static void SetTestRunActive(bool isActive)
        {
            if (isTestRunActive == isActive)
            {
                return;
            }

            isTestRunActive = isActive;
            Changed?.Invoke();
        }

#if LIGHTHOUSE_TEST_FRAMEWORK
        sealed class TestRunCallbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun)
            {
                // EditMode runs and runs with domain reload disabled do not pass through the ExitingEditMode detection.
                SetTestRunActive(true);
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                // Clears the flag only when not playing. While playing, EnteredEditMode clears it.
                if (!EditorApplication.isPlaying)
                {
                    SetTestRunActive(false);
                }
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }
        }
#endif
    }
}
