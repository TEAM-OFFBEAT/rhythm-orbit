using TMPro;
using UnityEngine;

/// <summary>
/// 결과 패널의 공동 콤보 영역. 공동 최대 콤보와 공동 누적 콤보를 표시한다.
/// 싱글 플레이에서는 오브젝트 자체를 비활성화한다.
/// </summary>
public class ResultSharedComboView : MonoBehaviour
{
    [SerializeField] private TMP_Text maxComboLabel;
    [SerializeField] private TMP_Text totalComboLabel;

    /// <summary>
    /// 공동 콤보 수치를 화면에 반영한다.
    /// </summary>
    public void SetSharedCombo(int maxCombo, int totalCombo)
    {
        if (maxComboLabel != null)   maxComboLabel.text   = maxCombo.ToString();
        if (totalComboLabel != null) totalComboLabel.text = totalCombo.ToString();
    }
}
