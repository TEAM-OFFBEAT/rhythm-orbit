using TMPro;
using UnityEngine;

/// <summary>
/// 결과 패널의 플레이어 1명 영역. 점수, P/G/M 횟수, 개인 최대 콤보를 표시한다.
/// </summary>
public class ResultPlayerStatsView : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreLabel;
    [SerializeField] private TMP_Text perfectCountLabel;
    [SerializeField] private TMP_Text goodCountLabel;
    [SerializeField] private TMP_Text missCountLabel;
    [SerializeField] private TMP_Text maxComboLabel;

    /// <summary>
    /// 플레이어 통계를 화면에 반영한다.
    /// </summary>
    public void SetStats(PlayerMatchStats stats)
    {
        if (scoreLabel != null)         scoreLabel.text         = stats.FinalScore.ToString();
        if (perfectCountLabel != null)  perfectCountLabel.text  = stats.PerfectCount.ToString();
        if (goodCountLabel != null)     goodCountLabel.text     = stats.GoodCount.ToString();
        if (missCountLabel != null)     missCountLabel.text     = stats.MissCount.ToString();
        if (maxComboLabel != null)      maxComboLabel.text      = stats.MaxPersonalCombo.ToString();
    }
}
