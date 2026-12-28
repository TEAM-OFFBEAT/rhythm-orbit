using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 목표 탭 수에 따라 유령 수를 정하고 공격 중에 나눠 변환한다.
/// LAN에서는 공격자가 변환 대상을 확정해 방어자에게 전달한다.
/// </summary>
public class Def01SurpriseEventHandler : MonoBehaviour, ISurpriseEventHandler, ISurpriseEventPreludeHandler
{
    internal const double FirstConversionProgress = 0.50;
    internal const float DefaultGhostNoteAlpha = 0.7f;
    internal const int DefaultGhostHitPenalty = 5;
    private const double SecondConversionProgress = 0.75;

    [SerializeField] private DefenseTurn defenseTurn;
    [SerializeField] private SanitySystem sanitySystem;
    [SerializeField] private ScoreSystem scoreSystem;
    [SerializeField, Range(0f, 1f)] private float ghostNoteAlpha = DefaultGhostNoteAlpha;
    [SerializeField, Min(0)] private int ghostHitPenalty = DefaultGhostHitPenalty;

    private SurpriseEventContext activeContext;
    private AttackTurn attackTurn;
    private AttackTurnRenderer attackTurnRenderer;
    private NetworkManager network;
    private SurpriseEventManager eventManager;
    private int finalNoteCount = -1;
    private bool phaseBegun;
    private bool activated;
    private int plannedGhostCount;
    private int notesSeenAtFirstConversion;
    private double? firstConversionDspTime;
    private double? secondNetworkConversionDspTime;
    private readonly List<int> selectedGhostNoteIds = new();
    private bool IsRemoteAttack => network != null && network.LocalPlayerId == activeContext.targetPlayerId;

    public SurpriseEventId EventId => SurpriseEventId.EVT_DEF_01_GhostSignal;

    private void Awake()
    {
        if (defenseTurn == null) defenseTurn = FindAnyObjectByType<DefenseTurn>();
        if (sanitySystem == null) sanitySystem = FindAnyObjectByType<SanitySystem>();
        if (scoreSystem == null) scoreSystem = FindAnyObjectByType<ScoreSystem>();
        attackTurn = FindAnyObjectByType<AttackTurn>();
        attackTurnRenderer = FindAnyObjectByType<AttackTurnRenderer>();
        eventManager = GetComponentInParent<SurpriseEventManager>();
    }

    public void BeginPrelude(SurpriseEventContext context)
    {
        StartTrackingAttack(context);
    }

    public void EndPrelude(SurpriseEventContext context)
    {
        if (activeContext == context) Cleanup();
    }

    public void EnterEvent(SurpriseEventContext context)
    {
        if (activeContext != context) StartTrackingAttack(context);
        if (defenseTurn != null) defenseTurn.OnDefenseBegan += TryActivate;
        if (finalNoteCount >= 0 && selectedGhostNoteIds.Count > 0)
            eventManager?.PlayGhostEntrySfx(context);
    }

    private void StartTrackingAttack(SurpriseEventContext context)
    {
        activeContext = context;
        network = NetworkManager.Instance;
        if (IsRemoteAttack)
        {
            network.OnGhostNoteSelected += HandleRemoteGhostNoteSelected;
            network.OnAttackCompleted += HandleRemoteAttackCompleted;
            return;
        }
        if (attackTurn != null) attackTurn.OnAttackEnded += HandleAttackEnded;

        int target = context.attackTargetNoteCount.GetValueOrDefault();
        plannedGhostCount = target switch
        {
            < 3 => 0,
            3 => 1,
            _ => Random.Range(1, 3)
        };
    }

    private void HandleAttackEnded(AttackResult result)
    {
        if (activeContext == null || IsRemoteAttack) return;
        int count = result.Notes?.Count ?? 0;
        double defenseStart = attackTurn.AttackStartDspTime + attackTurn.AttackDuration;
        if (System.Math.Abs(defenseStart - activeContext.phaseStartDspTime) > 0.01) return;
        int alreadySelected = selectedGhostNoteIds.Count;
        SelectRemainingGhostNotes(result.Notes);
        if (network != null && result.Notes != null && alreadySelected < selectedGhostNoteIds.Count)
        {
            double now = AudioSettings.dspTime;
            for (int i = alreadySelected; i < selectedGhostNoteIds.Count; i++)
            {
                int noteId = selectedGhostNoteIds[i];
                foreach (NoteData note in result.Notes)
                {
                    if (note.noteId != noteId) continue;
                    double conversionTime = System.Math.Max(now, defenseStart);
                    if (i == 0) firstConversionDspTime = conversionTime;
                    else conversionTime = System.Math.Max(conversionTime, firstConversionDspTime.Value + attackTurn.NoteDuration);
                    PublishNetworkSelection(note, conversionTime, i == 0);
                    break;
                }
            }
        }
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
        if (!IsCurrentRemoteAttack(remoteDefenseStart)) return;
        ConfirmFinalCount(count);
    }

    private bool IsCurrentRemoteAttack(double remoteDefenseStart)
    {
        if (activeContext == null || !IsRemoteAttack) return false;
        double localStart = network.TimeSync?.CorrectTime(remoteDefenseStart) ?? remoteDefenseStart;
        return System.Math.Abs(localStart - activeContext.phaseStartDspTime) <= 0.1;
    }

    private void PublishNetworkSelection(NoteData note, double conversionDspTime, bool isFirstConversion)
    {
        double defenseStart = activeContext.phaseStartDspTime;
        double judgeTime = defenseStart + note.noteRelativeTime;
        attackTurnRenderer?.SetNoteJudgeTime(note.noteId, judgeTime);
        attackTurnRenderer?.ConvertNoteToGhost(new GhostNoteData { noteId = note.noteId }, ghostNoteAlpha,
            earliestConversionDspTime: conversionDspTime,
            onConversionStarted: isFirstConversion ? CreateFirstConversionCallback() : null);
        network.Send(w => PacketSerializer.WriteGhostNoteSelected(w, defenseStart, note.noteId, conversionDspTime - defenseStart));
    }

    private void HandleRemoteGhostNoteSelected(double remoteDefenseStart, int noteId, double conversionOffset)
    {
        if (!IsCurrentRemoteAttack(remoteDefenseStart) || finalNoteCount >= 0 ||
            selectedGhostNoteIds.Count >= 2 || noteId < 0 || selectedGhostNoteIds.Contains(noteId) ||
            double.IsNaN(conversionOffset) || double.IsInfinity(conversionOffset)) return;

        double defenseStart = activeContext.phaseStartDspTime;
        double conversionTime = System.Math.Max(AudioSettings.dspTime, defenseStart + conversionOffset);
        bool isFirstConversion = selectedGhostNoteIds.Count == 0;
        if (firstConversionDspTime.HasValue)
        {
            conversionTime = System.Math.Max(conversionTime, firstConversionDspTime.Value + attackTurn.NoteDuration);
            secondNetworkConversionDspTime = conversionTime;
        }
        else firstConversionDspTime = conversionTime;
        selectedGhostNoteIds.Add(noteId);

        // TCP 순서상 NOTE_CREATED가 먼저 수신된다. 방어 진입 후에는 판정 목록에서 바로 변환한다.
        if (defenseTurn != null && !phaseBegun)
        {
            foreach (NoteData note in defenseTurn.ReceivedAttackNotes)
            {
                if (note.noteId != noteId) continue;
                NoteRenderer.Instance?.ConvertNoteToGhost(noteId, ghostNoteAlpha, note.judgeTime,
                    earliestConversionDspTime: conversionTime,
                    onConversionStarted: isFirstConversion ? CreateFirstConversionCallback() : null);
                break;
            }
        }
        TryActivate();
    }

    private void ConfirmFinalCount(int count)
    {
        if (finalNoteCount >= 0) return;
        finalNoteCount = count;
        if (selectedGhostNoteIds.Count > 0) eventManager?.PlayGhostEntrySfx(activeContext);
        TryActivate();
        if (activeContext != null && IsRemoteAttack && phaseBegun)
            defenseTurn?.FinishGhostSelection();
    }

    private System.Action CreateFirstConversionCallback()
    {
        SurpriseEventContext context = activeContext;
        return () => eventManager?.NotifyGhostConversionStarted(context);
    }

    public void BeginEventPhase(SurpriseEventContext context)
    {
        phaseBegun = true;
        if (IsRemoteAttack && finalNoteCount < 0 && context.attackTargetNoteCount.GetValueOrDefault() >= 3)
            defenseTurn?.WaitForGhostSelection();
        TryActivate();
    }

    private void Update()
    {
        TryConvertGhostBeforeDefense();
    }

    private void TryConvertGhostBeforeDefense()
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
        if (network != null) PublishNetworkSelection(note, now, isFirstConversion);
        else NoteRenderer.Instance?.ConvertNoteToGhost(note.noteId, ghostNoteAlpha, defenseStart + note.noteRelativeTime,
            onConversionStarted: isFirstConversion ? CreateFirstConversionCallback() : null);
    }

    private void TryActivate()
    {
        if (!phaseBegun || defenseTurn == null || !defenseTurn.IsRunning || selectedGhostNoteIds.Count == 0) return;
        if (network != null && !IsRemoteAttack) return;
        if (network == null && (finalNoteCount < 0 || activated)) return;
        if (!activated)
        {
            activated = true;
            defenseTurn.OnGhostNoteHit += HandleExtraInput;
        }
        double firstVisualStart = firstConversionDspTime ?? AudioSettings.dspTime;
        defenseTurn.ConvertSelectedNotesToGhosts(selectedGhostNoteIds, ghostNoteAlpha,
            secondNetworkConversionDspTime ?? firstVisualStart + attackTurn.NoteDuration,
            CreateFirstConversionCallback());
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
        if (network != null)
        {
            network.OnAttackCompleted -= HandleRemoteAttackCompleted;
            network.OnGhostNoteSelected -= HandleRemoteGhostNoteSelected;
        }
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
        secondNetworkConversionDspTime = null;
        selectedGhostNoteIds.Clear();
    }
}
