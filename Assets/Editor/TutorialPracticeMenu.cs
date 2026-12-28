using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

internal static class TutorialPracticeMenu
{
    private const string MenuPath = "Tools/튜토리얼 테스트/기습 이벤트부터 시작";
    private const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";

    [InitializeOnLoadMethod]
    private static void RegisterPreviewCleanup()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                SessionState.EraseBool(TutorialManager.PulsePracticePreviewKey);
        };
    }

    [MenuItem(MenuPath)]
    private static void StartSurprisePractice()
    {
        if (EditorApplication.isPlaying)
        {
            SessionState.SetBool(TutorialManager.PulsePracticePreviewKey, true);
            EditorSceneManager.LoadSceneAsyncInPlayMode(
                TutorialScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            EditorApplication.isPaused = false;
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);
        SessionState.SetBool(TutorialManager.PulsePracticePreviewKey, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem(MenuPath, true)]
    private static bool CanStartSurprisePractice()
    {
        return !EditorApplication.isCompiling &&
            (EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode);
    }
}
