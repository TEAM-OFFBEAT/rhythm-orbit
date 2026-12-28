using System.Collections;
using UnityEngine;

public partial class TutorialManager
{
    private static readonly NoteType[] AudioReceptionPattern = { NoteType.LOW, NoteType.HIGH };
    private static readonly int[] AudioReceptionGridSteps = { 1, 5 };

    [SerializeField] private Def02SurpriseEventHandler audioReceptionHandler;

    private Coroutine audioReceptionKeyExample;
    private SurpriseEventContext audioReceptionContext;
    private bool audioReceptionHadInput;
    private DefenseTurn.TapOutcome? firstAudioReceptionFailure;

    private IEnumerator RunAudioReceptionPractice()
    {
        if (audioReceptionHandler == null)
        {
            Debug.LogError("TutorialManager: 음향 수신 블랙아웃 핸들러가 연결되지 않았습니다.", this);
            yield break;
        }

        practiceSanity.ResetSanity();
        SetSanityVisible(true);
        UpdatePracticeSanityHud();
        hud?.ClearAttackProgress();

        var keyExample = new TutorialGuideLineData { text = "F는 <b>높은 소리</b>, J는 <b>낮은 소리</b>라모!" };
        yield return PlaySurpriseGuide(
            new[]
            {
                new TutorialGuideLineData { text = "마지막 <b>'음향 수신'</b>은 노트가 안 보인다모!" },
                new TutorialGuideLineData { text = "화면이 어두워지면, F/J 소리를 들으라모!" },
                keyExample,
                new TutorialGuideLineData { text = "자, 귀를 기울이고 받아쳐 보라모!" }
            },
            (_, line) =>
            {
                if (line != keyExample)
                    return;
                dialoguePlayer.BeginExternalManualAdvanceLock();
                audioReceptionKeyExample = StartCoroutine(PlayAudioReceptionKeyExample());
            });

        yield return RunSurprisePractice(
            RunAudioReceptionTurn,
            GetAudioReceptionFailureFeedback,
            new TutorialGuideLineData { text = "대단하모! 소리만 듣고도 해냈구나모!" });

        yield return PlaySurpriseGuide(new[]
        {
            new TutorialGuideLineData { text = "이걸로 기습 이벤트 연습도 끝이라모!" }
        });
    }

    private IEnumerator PlayAudioReceptionKeyExample()
    {
        double beat = GetTutorialBeatSeconds();
        double firstBeatOffset = 0.5 * beat;
        double firstCueTime = GetCurrentOrNextGuideBoundaryDspTime(
            AudioSettings.dspTime - firstBeatOffset, allowRecentBoundary: false) + firstBeatOffset;
        double secondCueTime = firstCueTime + 2 * beat;

        yield return WaitUntilDspTime(firstCueTime);
        dialoguePlayer.SetKeyHighlights(high: true, low: false);
        PlayTutorialHitSfx(NoteType.HIGH);

        yield return WaitUntilDspTime(secondCueTime);
        dialoguePlayer.SetKeyHighlights(high: false, low: true);
        PlayTutorialHitSfx(NoteType.LOW);

        yield return WaitUntilDspTime(secondCueTime + beat);
        dialoguePlayer.SetKeyHighlights(high: false, low: false);
        dialoguePlayer.EndExternalManualAdvanceLock();
        audioReceptionKeyExample = null;
    }

    private IEnumerator RunAudioReceptionTurn(double attackStartDspTime)
    {
        audioReceptionHadInput = false;
        firstAudioReceptionFailure = null;
        latestDefenseResultAvailable = false;
        defenseEnded = false;
        PrepareAttackWaitState();

        AttackSide attackerSide = GetOpponentSide(playerSide);
        currentHudAttackerSide = attackerSide;
        showCurrentDefenseKeyHints = false;
        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        gameCamera?.SetAttackView(attackerSide);
        hud?.SetTurnOwner(GetPlayerId(attackerSide));
        attackTurn.StartTutorialAttackDemo(
            attackerSide, null, AudioReceptionPattern, AudioReceptionGridSteps, attackStartDspTime);

        double defenseStartDspTime = attackStartDspTime + attackTurn.AttackDuration;
        audioReceptionContext = new SurpriseEventContext
        {
            eventId = SurpriseEventId.EVT_DEF_02_AudioReception,
            phase = SurpriseEventPhase.Defense,
            targetPlayerId = GetPlayerId(playerSide),
            phaseStartDspTime = defenseStartDspTime,
            attackTargetNoteCount = AudioReceptionPattern.Length
        };
        audioReceptionHandler.BeginPrelude(audioReceptionContext);
        yield return WaitAttackEnd();

        if (attackEnded && lastAttackNotes.Count == AudioReceptionPattern.Length)
        {
            defenseTurn.OnDefenseTapJudged += HandleAudioReceptionTap;
            defenseTurn.OnJudgment += HandleAudioReceptionJudgment;
            audioReceptionHandler.BeginEventPhase(audioReceptionContext);
            yield return RunDefenseTurnForExistingNotes(
                attackerSide,
                isAiDefense: false,
                inputStep: TutorialStep.SurpriseDefensePractice,
                useViewTransitionDelay: false,
                forcedDefenseStartDspTime: defenseStartDspTime);
        }

        EndAudioReceptionTurn(immediate: !defenseEnded);
    }

    private void HandleAudioReceptionTap(DefenseTurn.TapOutcome outcome)
    {
        audioReceptionHadInput = true;
        if (outcome != DefenseTurn.TapOutcome.Hit)
            firstAudioReceptionFailure ??= outcome;
    }

    private void HandleAudioReceptionJudgment(Judgment judgment)
    {
        if (judgment != Judgment.MISS)
            return;

        firstAudioReceptionFailure ??= DefenseTurn.TapOutcome.OffBeat;
        practiceSanity.ApplyDefenseMiss(GetPlayerId(playerSide));
        UpdatePracticeSanityHud();
    }

    private TutorialGuideLineData GetAudioReceptionFailureFeedback()
    {
        if (latestDefenseResultAvailable && latestDefenseTotalCount == AudioReceptionPattern.Length &&
            latestDefenseMissCount == 0)
            return null;

        if (!audioReceptionHadInput)
            return new TutorialGuideLineData { text = "방금 들은 소리를 <b>그대로 따라 해보라</b>모." };

        if (firstAudioReceptionFailure == DefenseTurn.TapOutcome.WrongKey)
        {
            return new TutorialGuideLineData
            {
                text = "<b>높은 음</b>은 F, <b>낮은 음</b>은 J라모!",
                highlightHighBit = true,
                highlightLowBit = true
            };
        }

        return new TutorialGuideLineData { text = "첫 음을 치고 <b>한 박 쉬어야</b> 한다모!" };
    }

    private void EndAudioReceptionTurn(bool immediate)
    {
        if (audioReceptionContext == null)
            return;

        if (defenseTurn != null)
        {
            defenseTurn.OnDefenseTapJudged -= HandleAudioReceptionTap;
            defenseTurn.OnJudgment -= HandleAudioReceptionJudgment;
            if (defenseTurn.IsRunning)
                defenseTurn.CancelDefense();
        }

        if (!attackEnded && attackTurn != null)
            attackTurn.CancelAttack();

        if (audioReceptionHandler != null)
        {
            if (immediate)
                audioReceptionHandler.CancelEventImmediately();
            else
                audioReceptionHandler.EndEvent(audioReceptionContext);
        }

        audioReceptionContext = null;
        attackTurnRenderer?.ClearAll();
        hud?.ClearAttackProgress();
        HidePanelMessages();
    }

    private void StopAudioReceptionPractice()
    {
        if (audioReceptionKeyExample != null)
        {
            StopCoroutine(audioReceptionKeyExample);
            audioReceptionKeyExample = null;
            if (dialoguePlayer != null)
            {
                dialoguePlayer.SetKeyHighlights(high: false, low: false);
                dialoguePlayer.EndExternalManualAdvanceLock();
            }
        }
        EndAudioReceptionTurn(immediate: true);
    }
}
