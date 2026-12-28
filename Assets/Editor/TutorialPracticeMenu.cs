using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

internal static class TutorialPracticeMenu
{
    private const string MenuPath = "Tools/튜토리얼 테스트/기습 이벤트부터 시작";
    private const string EndMenuPath = "Tools/튜토리얼 테스트/기습 이벤트 마지막 대사부터 시작";
    private const string TutorialScenePath = "Assets/Scenes/Tutorial.unity";

    [InitializeOnLoadMethod]
    private static void RegisterPreviewCleanup()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(TutorialManager.PulsePracticePreviewKey);
                SessionState.EraseBool(TutorialManager.SurprisePracticeEndPreviewKey);
            }
        };
    }

    [MenuItem(MenuPath)]
    private static void StartSurprisePractice() => StartPreview(atEnd: false);

    [MenuItem(EndMenuPath)]
    private static void StartSurpriseEnd() => StartPreview(atEnd: true);

    private static void StartPreview(bool atEnd)
    {
        if (EditorApplication.isPlaying)
        {
            SetPreview(atEnd);
            EditorSceneManager.LoadSceneAsyncInPlayMode(
                TutorialScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            EditorApplication.isPaused = false;
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        EditorSceneManager.OpenScene(TutorialScenePath, OpenSceneMode.Single);
        SetPreview(atEnd);
        EditorApplication.isPlaying = true;
    }

    private static void SetPreview(bool atEnd)
    {
        SessionState.SetBool(TutorialManager.PulsePracticePreviewKey, !atEnd);
        SessionState.SetBool(TutorialManager.SurprisePracticeEndPreviewKey, atEnd);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanStartSurprisePractice()
    {
        return !EditorApplication.isCompiling &&
            (EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode);
    }

    [MenuItem(EndMenuPath, true)]
    private static bool CanStartSurpriseEnd() => CanStartSurprisePractice();
}
