/// <summary>
/// 경기 종료 시 ResultPanelUI에 전달하는 확정 데이터.
/// ScoreSystem.Finalize() 반환값.
/// </summary>
public struct MatchResult
{
    public GameResultType ResultType;
    public bool IsSinglePlayer;
    public PlayerMatchStats P1Stats;
    public PlayerMatchStats P2Stats;
    public int SharedCombo;
    public int SharedMaxCombo;
    public int SharedComboBonusTotal;
}
