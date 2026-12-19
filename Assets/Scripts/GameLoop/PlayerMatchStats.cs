using System;

/// <summary>
/// 플레이어 1명의 경기 통계. ScoreSystem이 보유하며 MatchResult 스냅샷으로 넘긴다.
/// </summary>
[Serializable]
public class PlayerMatchStats
{
    public int BaseScore;
    public int PersonalComboBonus;  // 싱글=즉시 반영, 멀티=Finalize 시 SharedComboBonus/2로 채워짐
    public int PerfectCount;
    public int GoodCount;
    public int MissCount;
    public int PersonalCombo;       // 현재 연속 성공 수 (콤보 계산용)
    public int MaxPersonalCombo;    // 최대 개인 콤보 (결과 패널 표시용)

    /// <summary>
    /// 기본 점수 + 개인/공동 콤보 보너스 합산.
    /// </summary>
    public int FinalScore => BaseScore + PersonalComboBonus;

    /// <summary>
    /// 모든 통계를 초기화한다.
    /// </summary>
    public void Reset()
    {
        BaseScore = 0;
        PersonalComboBonus = 0;
        PerfectCount = 0;
        GoodCount = 0;
        MissCount = 0;
        PersonalCombo = 0;
        MaxPersonalCombo = 0;
    }

    /// <summary>
    /// 현재 상태의 복사본을 반환한다. MatchResult 스냅샷 용도.
    /// </summary>
    public PlayerMatchStats Copy() => new()
    {
        BaseScore = BaseScore,
        PersonalComboBonus = PersonalComboBonus,
        PerfectCount = PerfectCount,
        GoodCount = GoodCount,
        MissCount = MissCount,
        PersonalCombo = PersonalCombo,
        MaxPersonalCombo = MaxPersonalCombo,
    };
}
