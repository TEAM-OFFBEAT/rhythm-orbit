using System;
using UnityEngine;

/// <summary>
/// 경기 중 점수·판정 횟수·콤보를 집계하는 단일 지점.
/// GameManager가 판정 확정 시 이 클래스의 메서드를 호출한다.
/// </summary>
public class ScoreSystem : MonoBehaviour
{
    [SerializeField] private ScoreRules rules;

    /// <summary>P1 경기 통계.</summary>
    public PlayerMatchStats P1Stats { get; private set; } = new();

    /// <summary>P2 경기 통계.</summary>
    public PlayerMatchStats P2Stats { get; private set; } = new();

    /// <summary>멀티 공동 누적 콤보 (현재 값).</summary>
    public int SharedCombo { get; private set; }

    /// <summary>멀티 경기 중 달성한 최대 공동 콤보.</summary>
    public int SharedMaxCombo { get; private set; }

    /// <summary>멀티 공동 콤보 보너스 누적 합계. Finalize 시 양쪽에 균등 분배.</summary>
    public int SharedComboBonusTotal { get; private set; }

    /// <summary>Finalize 호출 여부. true면 이후 Record 호출이 무시된다.</summary>
    public bool IsFinalized { get; private set; }

    private bool isSinglePlayer;

    /// <summary>
    /// HUD ComboUI 갱신용. 멀티=공동 누적 콤보, 싱글=P1 개인 누적 콤보.
    /// </summary>
    public event Action<int> OnComboChanged;

    /// <summary>
    /// HUD 점수 표시 갱신용. 싱글=FinalScore, 멀티=BaseScore(보너스 미포함).
    /// </summary>
    public event Action<int, int> OnScoreChanged;

    /// <summary>
    /// P1·P2 개인 콤보 갱신용. HUDPlayerSlotUI 콤보 레이블에 표시한다.
    /// </summary>
    public event Action<int, int> OnPersonalComboChanged;

    /// <summary>
    /// Finalize 완료 시 발행. ResultPanelUI가 수신한다. 첫 번째 호출에서만 발행된다.
    /// </summary>
    public event Action<MatchResult> OnFinalized;

    /// <summary>
    /// 새 경기 시작 전 모든 통계를 초기화한다.
    /// </summary>
    public void ResetForNewMatch(bool isSinglePlayer)
    {
        this.isSinglePlayer = isSinglePlayer;
        IsFinalized = false;
        P1Stats = new PlayerMatchStats();
        P2Stats = new PlayerMatchStats();
        SharedCombo = 0;
        SharedMaxCombo = 0;
        SharedComboBonusTotal = 0;
    }

    /// <summary>
    /// 공격 입력 1회 판정을 기록한다.
    /// timingSuccess=false(박자 이탈/구간 밖)면 0점·콤보 리셋.
    /// withinTarget=false(목표 초과)면 0점·콤보 변화 없음.
    /// </summary>
    public void RecordAttackInput(int attackerId, bool timingSuccess, bool withinTarget)
    {
        if (IsFinalized || !CheckRules()) return;
        var stats = GetStats(attackerId);

        if (!timingSuccess)
        {
            ResetCombos(stats);
        }
        else if (withinTarget)
        {
            stats.BaseScore += rules.GetAttackScore();
            IncrementCombos(stats);
        }
        // withinTarget=false (목표 초과): 0점, 콤보 변화 없음

        FireScoreChanged();
    }

    /// <summary>
    /// 턴 종료 시 목표 노트 수 불일치로 콤보를 리셋한다.
    /// </summary>
    public void RecordAttackTurnMismatch(int attackerId)
    {
        if (IsFinalized || !CheckRules()) return;
        ResetCombos(GetStats(attackerId));
        FireScoreChanged();
    }

    /// <summary>
    /// 방어 판정 1회를 기록한다. SKIPPED는 무시한다.
    /// </summary>
    public void RecordDefenseJudgment(int defenderId, Judgment j)
    {
        if (IsFinalized || !CheckRules()) return;
        if (j == Judgment.SKIPPED) return;

        var stats = GetStats(defenderId);

        switch (j)
        {
            case Judgment.PERFECT:
                stats.PerfectCount++;
                stats.BaseScore += rules.GetBaseScore(j);
                IncrementCombos(stats);
                break;
            case Judgment.GOOD:
                stats.GoodCount++;
                stats.BaseScore += rules.GetBaseScore(j);
                IncrementCombos(stats);
                break;
            case Judgment.MISS:
                stats.MissCount++;
                ResetCombos(stats);
                break;
        }

        FireScoreChanged();
    }

    /// <summary>
    /// 점수 없이 콤보만 끊는다. 기습 이벤트(불완전 송신 등) 처리용.
    /// </summary>
    public void RecordComboBreak(int playerId)
    {
        if (IsFinalized || !CheckRules()) return;
        ResetCombos(GetStats(playerId));
        FireScoreChanged();
    }

    /// <summary>
    /// 경기를 확정한다. 멀티에서는 공동 콤보 보너스를 양쪽에 균등 분배한다.
    /// 이후 Record 호출은 무시된다. OnFinalized는 첫 번째 호출에서만 발행된다.
    /// </summary>
    public MatchResult Finalize(GameResultType resultType)
    {
        bool firstCall = !IsFinalized;
        if (firstCall)
        {
            IsFinalized = true;
            if (!isSinglePlayer && rules != null)
            {
                int sharedBonus = SharedComboBonusTotal / rules.SharedBonusDivisor;
                P1Stats.PersonalComboBonus += sharedBonus;
                P2Stats.PersonalComboBonus += sharedBonus;
            }
        }

        var result = new MatchResult
        {
            ResultType = resultType,
            IsSinglePlayer = isSinglePlayer,
            P1Stats = P1Stats.Copy(),
            P2Stats = P2Stats.Copy(),
            SharedCombo = SharedCombo,
            SharedMaxCombo = SharedMaxCombo,
            SharedComboBonusTotal = SharedComboBonusTotal,
        };

        if (firstCall)
            OnFinalized?.Invoke(result);

        return result;
    }

    private bool CheckRules()
    {
        if (rules != null) return true;
        Debug.LogError("[ScoreSystem] ScoreRules가 연결되지 않았습니다. 인스펙터에서 rules를 설정하세요.");
        return false;
    }

    private PlayerMatchStats GetStats(int playerId) => playerId == 1 ? P1Stats : P2Stats;

    private void IncrementCombos(PlayerMatchStats stats)
    {
        stats.PersonalCombo++;
        if (stats.PersonalCombo > stats.MaxPersonalCombo)
            stats.MaxPersonalCombo = stats.PersonalCombo;

        if (isSinglePlayer)
        {
            stats.PersonalComboBonus += rules.GetComboBonus(stats.PersonalCombo);
        }
        else
        {
            SharedCombo++;
            if (SharedCombo > SharedMaxCombo)
                SharedMaxCombo = SharedCombo;
            SharedComboBonusTotal += rules.GetComboBonus(SharedCombo);
        }

        FireComboChanged();
    }

    private void ResetCombos(PlayerMatchStats stats)
    {
        stats.PersonalCombo = 0;
        if (!isSinglePlayer)
            SharedCombo = 0;
        FireComboChanged();
    }

    private void FireComboChanged()
    {
        int hudCombo = isSinglePlayer ? P1Stats.PersonalCombo : SharedCombo;
        OnComboChanged?.Invoke(hudCombo);
        OnPersonalComboChanged?.Invoke(P1Stats.PersonalCombo, P2Stats.PersonalCombo);
    }

    private void FireScoreChanged()
    {
        int p1 = isSinglePlayer ? P1Stats.FinalScore : P1Stats.BaseScore;
        int p2 = isSinglePlayer ? P2Stats.FinalScore : P2Stats.BaseScore;
        OnScoreChanged?.Invoke(p1, p2);
    }

}
