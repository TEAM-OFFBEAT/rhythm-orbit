using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class TutorialGalmuriPreview
{
    private const string GalmuriMenu = "Tools/Rhythm Orbit/Preview Galmuri11 in Tutorial";
    private const string AnisMenu = "Tools/Rhythm Orbit/Preview ANIS 12px in Tutorial";
    private const string MonaBoldMenu = "Tools/Rhythm Orbit/Preview Mona10 Bold in Tutorial";
    private const string FontDirectory = "Assets/TextMesh Pro/Fonts/";

    private static string activeMenu;
    private static TMP_Text previewText;
    private static TMP_FontAsset originalFont;
    private static Material originalMaterial;
    private static TMP_FontAsset regularPreview;
    private static TMP_FontAsset boldPreview;
    private static bool regularPreviewUsesOriginalAtlas;

    static TutorialGalmuriPreview()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem(GalmuriMenu)]
    private static void ToggleGalmuri() => TogglePreview(GalmuriMenu, "Galmuri11/Galmuri11");

    [MenuItem(AnisMenu)]
    private static void ToggleAnis() => TogglePreview(AnisMenu, "ANIS12/ANISFontPack12");

    [MenuItem(MonaBoldMenu)]
    private static void ToggleMonaBold() => TogglePreview(MonaBoldMenu, "Mona10Bold/Mona10", keepOriginalRegular: true);

    private static void TogglePreview(string menu, string fontPath, bool keepOriginalRegular = false)
    {
        if (previewText != null && activeMenu == menu)
        {
            Restore();
            return;
        }

        TMP_Text guideText = FindTutorialGuideText();
        if (guideText == null)
        {
            Debug.LogWarning("Open the tutorial in Play Mode before previewing a dialogue font.");
            return;
        }

        Font regular = keepOriginalRegular ? null : AssetDatabase.LoadAssetAtPath<Font>(FontDirectory + fontPath + ".ttf");
        Font bold = AssetDatabase.LoadAssetAtPath<Font>(FontDirectory + fontPath + "-Bold.ttf");
        if (bold == null || (keepOriginalRegular ? guideText.font == null : regular == null))
        {
            Debug.LogWarning($"The tutorial preview font files could not be loaded: {fontPath}.");
            return;
        }

        Restore();
        originalFont = guideText.font;
        originalMaterial = guideText.fontSharedMaterial;
        regularPreviewUsesOriginalAtlas = keepOriginalRegular;
        regularPreview = keepOriginalRegular ? Object.Instantiate(originalFont) : CreatePreviewFont(regular);
        boldPreview = CreatePreviewFont(bold);
        if (regularPreview == null || boldPreview == null)
        {
            Restore();
            Debug.LogWarning($"TextMesh Pro could not create the preview fonts: {fontPath}.");
            return;
        }

        regularPreview.hideFlags = HideFlags.HideAndDontSave;
        previewText = guideText;
        activeMenu = menu;
        regularPreview.fontWeightTable[(int)FontWeight.Bold / 100].regularTypeface = boldPreview;
        if (originalFont != null)
        {
            if (!keepOriginalRegular)
                regularPreview.fallbackFontAssetTable = new List<TMP_FontAsset> { originalFont };
            boldPreview.fallbackFontAssetTable = new List<TMP_FontAsset> { originalFont };
        }

        guideText.font = regularPreview;
        guideText.fontSharedMaterial = keepOriginalRegular ? originalMaterial : regularPreview.material;
    }

    private static TMP_Text FindTutorialGuideText()
    {
        Scene tutorial = SceneManager.GetSceneByName("Tutorial");
        if (!tutorial.IsValid() || !tutorial.isLoaded) return null;

        foreach (GameObject root in tutorial.GetRootGameObjects())
        {
            foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null || component.GetType().Name != "TutorialDialoguePlayer") continue;

                var dialogueObject = new SerializedObject(component);
                return dialogueObject.FindProperty("guideText")?.objectReferenceValue as TMP_Text;
            }
        }

        return null;
    }

    [MenuItem(GalmuriMenu, true)]
    private static bool ValidateGalmuri() => ValidatePreview(GalmuriMenu);

    [MenuItem(AnisMenu, true)]
    private static bool ValidateAnis() => ValidatePreview(AnisMenu);

    [MenuItem(MonaBoldMenu, true)]
    private static bool ValidateMonaBold() => ValidatePreview(MonaBoldMenu);

    private static bool ValidatePreview(string menu)
    {
        Menu.SetChecked(menu, previewText != null && activeMenu == menu);
        return EditorApplication.isPlaying;
    }

    private static TMP_FontAsset CreatePreviewFont(Font source)
    {
        TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source);
        if (font != null) font.hideFlags = HideFlags.HideAndDontSave;
        return font;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) Restore();
    }

    private static void Restore()
    {
        if (previewText != null)
        {
            previewText.font = originalFont;
            previewText.fontSharedMaterial = originalMaterial;
        }

        previewText = null;
        activeMenu = null;
        originalFont = null;
        originalMaterial = null;
        DestroyPreviewFont(regularPreview, destroyResources: !regularPreviewUsesOriginalAtlas);
        DestroyPreviewFont(boldPreview);
        regularPreview = null;
        boldPreview = null;
        regularPreviewUsesOriginalAtlas = false;
    }

    private static void DestroyPreviewFont(TMP_FontAsset font, bool destroyResources = true)
    {
        if (font == null) return;
        if (destroyResources)
        {
            foreach (Texture2D atlas in font.atlasTextures)
                Object.DestroyImmediate(atlas);
            Object.DestroyImmediate(font.material);
        }
        Object.DestroyImmediate(font);
    }
}
