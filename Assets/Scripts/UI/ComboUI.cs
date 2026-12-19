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

    /// <summary>
    /// 콤보를 지정한 값으로 설정한다. 0 이하면 모든 자릿수를 비활성화한다.
    /// </summary>
    public void SetCombo(int count)
    {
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
