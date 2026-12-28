using UnityEngine;

/// <summary>
/// EVT_ATK_01 불완전 송신 이벤트 핸들러.
/// AttackTurn의 더블탭 모드를 활성화/비활성화하고,
/// 반쪽 노트 파괴 시 대상 플레이어에게 정신력 -incompletePenalty를 적용한다.
/// </summary>
public class Atk01SurpriseEventHandler : MonoBehaviour, ISurpriseEventHandler
{
    internal const int DefaultIncompletePenalty = 2;

    [Tooltip("반쪽 노트 파괴 1회당 정신력 감소량.")]
    [SerializeField] private int incompletePenalty = DefaultIncompletePenalty;

    [Tooltip("4/4박자에서 허용되는 최대 입력 노트 수.")]
    [SerializeField] private int maxNoteCount44 = 5;

    [Tooltip("3/4박자에서 허용되는 최대 입력 노트 수.")]
    [SerializeField] private int maxNoteCount34 = 3;

    private AttackTurn attackTurn;
    private SanitySystem sanitySystem;
    private GameManager gameManager;

    private SurpriseEventContext activeContext;

    private void Awake()
    {
        attackTurn = FindAnyObjectByType<AttackTurn>();
        sanitySystem = FindAnyObjectByType<SanitySystem>();
        gameManager = FindAnyObjectByType<GameManager>();
    }

    public int GetMaximumNoteCount(TimeSignatureMode mode)
    {
        return Mathf.Max(1, mode == TimeSignatureMode.ThreeFour ? maxNoteCount34 : maxNoteCount44);
    }

    public SurpriseEventId EventId => SurpriseEventId.EVT_ATK_01_IncompleteTransmission;

    /// <summary>
    /// 이벤트 진입 시 호출. 토스트·효과음은 SurpriseEventManager가 처리한다.
    /// </summary>
    public void EnterEvent(SurpriseEventContext context) { }

    /// <summary>
    /// 공격 4박 페이즈가 시작될 때 호출. AttackTurn을 더블탭 모드로 전환한다.
    /// </summary>
    public void BeginEventPhase(SurpriseEventContext context)
    {
        activeContext = context;
        if (!ShouldApplyToThisScreen(context)) return;
        attackTurn.OnHalfNoteIncomplete += ApplyIncompletePenalty;
        TimeSignatureMode mode = gameManager != null
            ? gameManager.CurrentTimeSignatureMode : TimeSignatureMode.FourFour;
        attackTurn.ActivateDoubleTapMode(GetMaximumNoteCount(mode));
    }

    /// <summary>
    /// 공격 4박 페이즈가 끝날 때 호출. AttackTurn을 정상 모드로 복귀시킨다.
    /// </summary>
    public void EndEvent(SurpriseEventContext context)
    {
        if (ShouldApplyToThisScreen(context))
        {
            attackTurn.DeactivateDoubleTapMode();
            attackTurn.OnHalfNoteIncomplete -= ApplyIncompletePenalty;
        }
        activeContext = null;
    }

    private void ApplyIncompletePenalty()
    {
        if (activeContext == null || sanitySystem == null)
        {
            return;
        }

        // 피해 적용 중 종료 이벤트가 발생해도 전송 대상을 유지한다.
        int targetPlayerId = activeContext.targetPlayerId;
        int penalty = incompletePenalty;

        sanitySystem.ApplyDirect(targetPlayerId, penalty);

        NetworkManager.Instance?.Send(w =>
            PacketSerializer.WriteSanityChange(
                w,
                (byte)targetPlayerId,
                penalty));
    }

    private bool ShouldApplyToThisScreen(SurpriseEventContext context)
    {
        NetworkManager nm = NetworkManager.Instance;
        if (nm == null) return true;
        return nm.LocalPlayerId == context.targetPlayerId;
    }
}
