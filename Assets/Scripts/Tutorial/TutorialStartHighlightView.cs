using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 튜토리얼 별 강조 UI를 담당한다.
/// 별 이미지는 고정하고, 테두리 하이라이트 이미지만 밝기 변화 효과를 준다.
/// </summary>
public class TutorialStarHighlightView : MonoBehaviour
{
    [Header("Root")]
    [SerializeField] private GameObject root;

    [Header("Images")]
    [SerializeField] private Image starImage;
    [SerializeField] private Image outlineHighlightImage;
    [SerializeField] private Sprite singleStarSprite;
    [SerializeField] private Sprite tiledHighlightSprite;

    [Header("Highlight Pulse")]
    [SerializeField] private bool pulseHighlight = true;
    [SerializeField] private Color highlightColor = Color.white;
    [SerializeField, Range(0f, 1f)] private float minHighlightAlpha = 0.25f;
    [SerializeField, Range(0f, 1f)] private float maxHighlightAlpha = 0.85f;
    [SerializeField, Min(0.01f)] private float pulseSpeed = 2.5f;

    private bool isVisible;
    private float pulseTime;
    private Color originalOutlineColor;
    private readonly List<Image> countedStars = new();
    private Image countedHighlight;
    private int visibleStarCount;

    private void Awake()
    {
        if (root == null)
        {
            root = gameObject;
        }

        if (outlineHighlightImage != null)
        {
            originalOutlineColor = outlineHighlightImage.color;
        }

        SetRaycastTargetOff();
    }

    private void Update()
    {
        if (!isVisible)
        {
            return;
        }

        if (!pulseHighlight)
        {
            return;
        }

        pulseTime += Time.unscaledDeltaTime;

        float t = (Mathf.Sin(pulseTime * pulseSpeed) + 1f) * 0.5f;
        float alpha = Mathf.Lerp(minHighlightAlpha, maxHighlightAlpha, t);

        SetOutlineAlpha(alpha, originalOutlineColor);
    }

    /// <summary>
    /// 별 강조 UI를 켜거나 끈다.
    /// </summary>
    public void SetVisible(bool visible, int starCount = 0)
    {
        isVisible = visible;
        visibleStarCount = visible && singleStarSprite != null && tiledHighlightSprite != null &&
            starImage != null && outlineHighlightImage != null
            ? Mathf.Max(0, starCount)
            : 0;

        if (root != null)
        {
            root.SetActive(visible);
        }

        bool showFixedImage = visible && visibleStarCount == 0;
        if (starImage != null)
        {
            starImage.gameObject.SetActive(showFixedImage);
        }

        if (outlineHighlightImage != null)
        {
            outlineHighlightImage.gameObject.SetActive(showFixedImage);
        }

        UpdateCountedStars();

        if (visible)
        {
            pulseTime = 0f;
            SetOutlineAlpha(maxHighlightAlpha, highlightColor);
        }
        else
        {
            SetOutlineAlpha(0f, highlightColor);
        }
    }

    private void UpdateCountedStars()
    {
        if (visibleStarCount > 0)
        {
            RectTransform template = starImage.rectTransform;
            RectTransform glowTemplate = outlineHighlightImage.rectTransform;
            float glowWidth = glowTemplate.sizeDelta.x;
            float pixelsPerUiUnit = tiledHighlightSprite.rect.width / glowWidth;
            Vector4 border = tiledHighlightSprite.border;
            float pitch = (tiledHighlightSprite.rect.width - border.x - border.z) / pixelsPerUiUnit;
            float width = template.sizeDelta.x / 2f;
            float rightStar = template.anchoredPosition.x + width / 2f;
            while (countedStars.Count < visibleStarCount)
            {
                int index = countedStars.Count;
                Image star = Instantiate(starImage, template.parent, false);
                star.sprite = singleStarSprite;
                star.rectTransform.sizeDelta = new Vector2(width, template.sizeDelta.y);
                star.rectTransform.anchoredPosition =
                    new Vector2(rightStar - pitch * index, template.anchoredPosition.y);
                countedStars.Add(star);
            }

            if (countedHighlight == null)
            {
                countedHighlight = Instantiate(outlineHighlightImage, glowTemplate.parent, false);
                countedHighlight.sprite = tiledHighlightSprite;
                countedHighlight.type = Image.Type.Tiled;
            }

            float addedWidth = (visibleStarCount - 2) * pitch;
            countedHighlight.rectTransform.sizeDelta = new Vector2(glowWidth + addedWidth, glowTemplate.sizeDelta.y);
            countedHighlight.rectTransform.anchoredPosition =
                glowTemplate.anchoredPosition - new Vector2(addedWidth / 2f, 0f);
            countedHighlight.rectTransform.SetAsLastSibling();
            countedHighlight.gameObject.SetActive(true);
            countedHighlight.pixelsPerUnitMultiplier = pixelsPerUiUnit / countedHighlight.pixelsPerUnit;
        }
        else if (countedHighlight != null)
        {
            countedHighlight.gameObject.SetActive(false);
        }

        for (int i = 0; i < countedStars.Count; i++)
            countedStars[i].gameObject.SetActive(i < visibleStarCount);
    }

    private void SetOutlineAlpha(float alpha, Color color)
    {
        color.a = Mathf.Clamp01(alpha);
        if (outlineHighlightImage != null)
            outlineHighlightImage.color = color;
        if (countedHighlight != null)
            countedHighlight.color = color;
    }

    private void SetRaycastTargetOff()
    {
        if (starImage != null)
        {
            starImage.raycastTarget = false;
        }

        if (outlineHighlightImage != null)
        {
            outlineHighlightImage.raycastTarget = false;
        }
    }
}
