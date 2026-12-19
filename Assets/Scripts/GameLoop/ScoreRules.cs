using System;
using UnityEngine;

/// <summary>
/// 점수 계산 규칙 데이터. GameManager와 ScoreSystem이 참조한다.
/// </summary>
[CreateAssetMenu(fileName = "ScoreRules", menuName = "RhythmOrbit/ScoreRules")]
public class ScoreRules : ScriptableObject
{
    [Header("방어 판정 기본 점수")]
    [SerializeField] private int defensePerfectScore = 100;
    [SerializeField] private int defenseGoodScore = 70;

    [Header("공격 성공 기본 점수")]
    [SerializeField] private int attackSuccessScore = 80;

    [Header("콤보 보너스 구간 (오름차순. 최소 콤보 → 보너스)")]
    [SerializeField] private ComboThreshold[] comboBonusTable =
    {
        new(1, 0),
        new(5, 5),
        new(10, 10),
        new(15, 15),
        new(20, 20),
    };

    [Header("멀티 공동 보너스 분배 제수")]
    [SerializeField, Min(1)] private int sharedBonusDivisor = 2;

    [Serializable]
    public struct ComboThreshold
    {
        public int minCombo;
        public int bonus;

        public ComboThreshold(int min, int b) { minCombo = min; bonus = b; }
    }

    /// <summary>
    /// 방어 판정에 대한 기본 점수를 반환한다. MISS/SKIPPED는 0.
    /// </summary>
    public int GetBaseScore(Judgment judgment) => judgment switch
    {
        Judgment.PERFECT => defensePerfectScore,
        Judgment.GOOD => defenseGoodScore,
        _ => 0
    };

    /// <summary>
    /// 공격 성공 1회의 기본 점수를 반환한다.
    /// </summary>
    public int GetAttackScore() => attackSuccessScore;

    /// <summary>
    /// 판정 직후 콤보 수를 받아 해당 구간의 콤보 보너스를 반환한다.
    /// </summary>
    public int GetComboBonus(int comboAfterJudgment)
    {
        int bonus = 0;
        foreach (var t in comboBonusTable)
        {
            if (comboAfterJudgment >= t.minCombo)
                bonus = t.bonus;
        }
        return bonus;
    }

    /// <summary>멀티 공동 보너스 분배 제수.</summary>
    public int SharedBonusDivisor => sharedBonusDivisor;
}
