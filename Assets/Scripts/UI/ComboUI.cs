using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 누적 콤보를 자릿수별 숫자 스프라이트로 표시한다.
/// 0 이하면 모든 자릿수 이미지를 비활성화한다. 999 초과는 999로 클램프한다.
/// </summary>
public class ComboUI : MonoBehaviour
{
    [Header("Digit Images")]
    [SerializeField] private Image onesDigitImage;
    [SerializeField] private Image tensDigitImage;
    [SerializeField] private Image hundredsDigitImage;

    [Header("Digit Sprites (index 0–9)")]
    [SerializeField] private Sprite[] digitSprites;

    [Header("Combo Pop")]
    [Tooltip("콤보 증가 후 시간(초)에 따른 숫자 크기 배율. 마지막 키의 시간이 연출 길이다.")]
    [SerializeField] private AnimationCurve popCurve = new AnimationCurve(
        new Keyframe(0f, 0.75f), new Keyframe(0.05f, 1.45f), new Keyframe(0.17f, 1f));

    private int currentCombo;
    private bool isPopping;
    private float popElapsed;
    private Image[] digitImages;
    private Vector2[] basePositions;

    private void Awake()
    {
        digitImages = new[] { onesDigitImage, tensDigitImage, hundredsDigitImage };
        basePositions = new Vector2[digitImages.Length];
        for (int i = 0; i < digitImages.Length; i++)
            if (digitImages[i] != null)
                basePositions[i] = digitImages[i].rectTransform.anchoredPosition;
    }

    private void LateUpdate()
    {
        if (!isPopping) return;

        if (popCurve.length == 0 || popElapsed >= popCurve[popCurve.length - 1].time)
        {
            isPopping = false;
            ApplyDigitScale(1f);
            return;
        }

        ApplyDigitScale(popCurve.Evaluate(popElapsed));
        popElapsed += Time.deltaTime;
    }

    /// <summary>
    /// 콤보를 지정한 값으로 설정한다. 0 이하면 모든 자릿수를 비활성화한다.
    /// 이전 값보다 커졌을 때만 튀어나오는 연출을 재생한다.
    /// </summary>
    public void SetCombo(int count)
    {
        if (count > currentCombo)
        {
            popElapsed = 0f;
            isPopping = true;
        }
        currentCombo = count;

        int v = Mathf.Clamp(count, 0, 999);

        if (v <= 0)
        {
            SetDigit(onesDigitImage, -1);
            SetDigit(tensDigitImage, -1);
            SetDigit(hundredsDigitImage, -1);
            return;
        }

        SetDigit(hundredsDigitImage, v >= 100 ? v / 100 : -1);
        SetDigit(tensDigitImage,     v >= 10  ? (v % 100) / 10 : -1);
        SetDigit(onesDigitImage,     v % 10);
    }

    /// <summary>콤보를 초기화한다. 모든 자릿수 이미지를 비활성화한다.</summary>
    public void Reset() => SetCombo(0);

    // 자릿수마다 따로 커지면 서로 겹치므로, 보이는 숫자 전체의 중심을 기준으로 함께 키운다.
    private void ApplyDigitScale(float scale)
    {
        int last = currentCombo >= 100 ? 2 : currentCombo >= 10 ? 1 : 0;
        Vector2 center = (basePositions[0] + basePositions[last]) * 0.5f;

        for (int i = 0; i < digitImages.Length; i++)
        {
            if (digitImages[i] == null) continue;
            var rect = digitImages[i].rectTransform;
            rect.localScale = new Vector3(scale, scale, 1f);
            rect.anchoredPosition = center + (basePositions[i] - center) * scale;
        }
    }

    private void SetDigit(Image img, int digit)
    {
        if (img == null) return;
        if (digit < 0)
        {
            img.enabled = false;
            img.sprite = null;
            return;
        }
        img.enabled = true;
        if (digitSprites != null && digitSprites.Length > digit)
            img.sprite = digitSprites[digit];
    }
}
