using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 싱글은 목표 탭 수에 따라 유령 수를 정하고 공격 중에 나눠 변환한다.
/// LAN은 공격 종료로 확정된 실제 전달 수를 사용한다.
/// </summary>
public class Def01SurpriseEventHandler : MonoBehaviour, ISurpriseEventHandler, ISurpriseEventPreludeHandler
{
    private const double FirstConversionProgress = 0.50;
    private const double SecondConversionProgress = 0.75;

    [SerializeField] private DefenseTurn defenseTurn;
    [SerializeField] private SanitySystem sanitySystem;
    [SerializeField] private ScoreSystem scoreSystem;
    [SerializeField, Min(3)] private int minimumDeliveredNotes = 3;
    [SerializeField, Range(0f, 1f)] private float ghostNoteAlpha = 0.7f;
    [SerializeField, Min(0)] private int ghostHitPenalty = 5;
    [SerializeField, Min(0f)] private float conversionStaggerSeconds = 0.12f;

    private SurpriseEventContext activeContext;
    private AttackTurn attackTurn;
    private NetworkManager network;
    private SurpriseEventManager eventManager;
    private int finalNoteCount = -1;
    private bool phaseBegun;
    private bool activated;
    private int plannedGhostCount;
    private int notesSeenAtFirstConversion;
    private double? firstConversionDspTime;
    private readonly List<int> selectedGhostNoteIds = new();

    public SurpriseEventId EventId => SurpriseEventId.EVT_DEF_01_GhostSignal;

    private void Awake()
    {
        if (defenseTurn == null) defenseTurn = FindAnyObjectByType<DefenseTurn>();
        if (sanitySystem == null) sanitySystem = FindAnyObjectByType<SanitySystem>();
        if (scoreSystem == null) scoreSystem = FindAnyObjectByType<ScoreSystem>();
        attackTurn = FindAnyObjectByType<AttackTurn>();
        eventManager = GetComponentInParent<SurpriseEventManager>();
    }

    public void BeginPrelude(SurpriseEventContext context)
    {
        if (!context.singlePlayerAttackTarget.HasValue) return;
        StartTrackingAttack(context);
    }

    public void EndPrelude(SurpriseEventContext context)
    {
        if (activeContext == context) Cleanup();
    }

    public void EnterEvent(SurpriseEventContext context)
    {
        if (activeContext != context) StartTrackingAttack(context);
        if (network != null) network.OnAttackCompleted += HandleRemoteAttackCompleted;
        if (defenseTurn != null) defenseTurn.OnDefenseBegan += TryActivate;
        if (finalNoteCount >= 0) ConfirmEventEligibility();
    }

    private void StartTrackingAttack(SurpriseEventContext context)
    {
        activeContext = context;
        network = NetworkManager.Instance;
        if (attackTurn != null) attackTurn.OnAttackEnded += HandleAttackEnded;

        if (!context.singlePlayerAttackTarget.HasValue) return;
        int target = context.singlePlayerAttackTarget.Value;
        plannedGhostCount = target switch
        {
            < 3 => 0,
            3 => 1,
            _ => Random.Range(1, 3)
        };
    }

    private void HandleAttackEnded(AttackResult result)
    {
        if (activeContext == null) return;
        // 원격 공격 턴의 로컬 AttackTurn 결과는 사용하지 않는다.
        if (network != null && network.LocalPlayerId == activeContext.targetPlayerId) return;
        int count = result.Notes?.Count ?? 0;
        double defenseStart = attackTurn.AttackStartDspTime + attackTurn.AttackDuration;
        if (System.Math.Abs(defenseStart - activeContext.phaseStartDspTime) > 0.01) return;
        if (activeContext.singlePlayerAttackTarget.HasValue)
            SelectRemainingGhostNotes(result.Notes);
        network?.Send(w => PacketSerializer.WriteAttackCompleted(w, defenseStart, count));
        ConfirmFinalCount(count);
    }

    private void SelectRemainingGhostNotes(IReadOnlyList<NoteData> notes)
    {
        if (notes == null) return;

        NoteData firstAtTransition = null;
        while (selectedGhostNoteIds.Count < plannedGhostCount && selectedGhostNoteIds.Count < notes.Count)
        {
            NoteData note = PickSinglePlayerGhostNote(notes);
            if (selectedGhostNoteIds.Count == 0) firstAtTransition = note;
            selectedGhostNoteIds.Add(note.noteId);

            // 둘 다 전환 시점에 골랐다면 판정이 빠른 노트부터 보여 준다.
            if (firstAtTransition != null && note.noteRelativeTime < firstAtTransition.noteRelativeTime)
            {
                selectedGhostNoteIds[0] = note.noteId;
                selectedGhostNoteIds[1] = firstAtTransition.noteId;
            }
        }
    }

    private NoteData PickSinglePlayerGhostNote(IReadOnlyList<NoteData> notes)
    {
        var candidates = new List<NoteData>();
        for (int i = notesSeenAtFirstConversion; i < notes.Count; i++)
            if (!selectedGhostNoteIds.Contains(notes[i].noteId)) candidates.Add(notes[i]);

        // 새 노트가 없으면 아직 변환하지 않은 앞쪽 노트에서 고른다.
        if (candidates.Count == 0)
            for (int i = 0; i < notesSeenAtFirstConversion; i++)
                if (!selectedGhostNoteIds.Contains(notes[i].noteId)) candidates.Add(notes[i]);

        return candidates[Random.Range(0, candidates.Count)];
    }

    private void HandleRemoteAttackCompleted(double remoteDefenseStart, int count)
    {
        double localStart = network.TimeSync?.CorrectTime(remoteDefenseStart) ?? remoteDefenseStart;
        if (activeContext == null ||
            System.Math.Abs(localStart - activeContext.phaseStartDspTime) > 0.1) return;
        ConfirmFinalCount(count);
    }

    private void ConfirmFinalCount(int count)
    {
        if (finalNoteCount >= 0) return;
        finalNoteCount = count;
        ConfirmEventEligibility();
        TryActivate();
    }

    private bool IsEligible => activeContext.singlePlayerAttackTarget.HasValue
        ? selectedGhostNoteIds.Count > 0
        : finalNoteCount >= Mathf.Max(3, minimumDeliveredNotes);

    private void ConfirmEventEligibility()
    {
        if (eventManager?.ActiveEvent == activeContext)
            eventManager.ConfirmGhostEvent(IsEligible);
    }

    public void BeginEventPhase(SurpriseEventContext context)
    {
        phaseBegun = true;
        TryActivate();
    }

    private void Update()
    {
        TryConvertSinglePlayerGhostBeforeDefense();
        // 방어 시작과 수신 순서가 달라도 공격 종료로 확정된 노트 수를 기다린다.
        if (phaseBegun && !activated && finalNoteCount >= 0) TryActivate();
    }

    private void TryConvertSinglePlayerGhostBeforeDefense()
    {
        if (finalNoteCount >= 0 || selectedGhostNoteIds.Count >= plannedGhostCount ||
            attackTurn == null) return;

        bool isFirstConversion = selectedGhostNoteIds.Count == 0;
        double progress = isFirstConversion ? FirstConversionProgress : SecondConversionProgress;

        double defenseStart = activeContext.phaseStartDspTime;
        double now = AudioSettings.dspTime;
        double conversionTime = defenseStart - attackTurn.AttackDuration * (1.0 - progress);
        if (firstConversionDspTime.HasValue)
            conversionTime = System.Math.Max(conversionTime, firstConversionDspTime.Value + attackTurn.NoteDuration);
        if (now < conversionTime || now >= defenseStart) return;

        IReadOnlyList<NoteData> notes = attackTurn.CurrentCreatedNotes;
        if (notes.Count <= selectedGhostNoteIds.Count) return;

        NoteData note = PickSinglePlayerGhostNote(notes);
        if (isFirstConversion)
        {
            notesSeenAtFirstConversion = notes.Count;
            firstConversionDspTime = now;
        }
        selectedGhostNoteIds.Add(note.noteId);
        // 선행 연출에서는 외형만 바꾸고 실제 방어 판정 목록은 방어 페이즈에서 바꾼다.
        NoteRenderer.Instance?.ConvertNoteToGhost(note.noteId, ghostNoteAlpha, defenseStart + note.noteRelativeTime);
    }

    private void TryActivate()
    {
        if (activated || !phaseBegun || finalNoteCount < 0 || defenseTurn == null) return;
        if (network != null && network.LocalPlayerId != activeContext.targetPlayerId) return;
        if (!IsEligible)
        {
            activated = true;
            return;
        }
        if (!defenseTurn.IsRunning || defenseTurn.PendingAttackNotes.Count < finalNoteCount) return;
        activated = true;
        defenseTurn.OnGhostNoteHit += HandleExtraInput;
        if (activeContext.singlePlayerAttackTarget.HasValue)
        {
            double firstVisualStart = firstConversionDspTime ?? AudioSettings.dspTime;
            defenseTurn.ConvertSelectedNotesToGhosts(
                selectedGhostNoteIds, ghostNoteAlpha, firstVisualStart + attackTurn.NoteDuration);
        }
        else
            defenseTurn.ConvertDeliveredNotesToGhosts(
                minimumDeliveredNotes, ghostNoteAlpha, conversionStaggerSeconds);
    }

    private void HandleExtraInput(GhostNoteData note)
    {
        if (activeContext == null) return;
        int target = activeContext.targetPlayerId;
        // 정신력 0으로 경기가 즉시 확정되므로, 이 MISS가 집계되도록 점수 기록을 먼저 한다.
        scoreSystem?.RecordDefenseJudgment(target, Judgment.MISS);
        // noteId -1: 공격자 화면에서 시각 처리 없이 점수만 기록하도록 SANITY_CHANGE보다 먼저 전송.
        network?.Send(w => PacketSerializer.WriteJudgment(w, -1, Judgment.MISS, true));
        sanitySystem?.ApplyDirect(target, ghostHitPenalty);
        network?.Send(w => PacketSerializer.WriteSanityChange(w, (byte)target, ghostHitPenalty));
    }

    public void EndEvent(SurpriseEventContext context) => Cleanup();
    private void OnDisable() => Cleanup();

    private void Cleanup()
    {
        if (attackTurn != null) attackTurn.OnAttackEnded -= HandleAttackEnded;
        if (network != null) network.OnAttackCompleted -= HandleRemoteAttackCompleted;
        if (defenseTurn != null)
        {
            defenseTurn.OnDefenseBegan -= TryActivate;
            defenseTurn.OnGhostNoteHit -= HandleExtraInput;
            defenseTurn.DeactivateGhostSignal();
        }
        activeContext = null;
        finalNoteCount = -1;
        phaseBegun = false;
        activated = false;
        network = null;
        plannedGhostCount = 0;
        notesSeenAtFirstConversion = 0;
        firstConversionDspTime = null;
        selectedGhostNoteIds.Clear();
    }
}
