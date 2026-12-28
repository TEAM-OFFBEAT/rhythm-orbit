using System.Collections;
using UnityEngine;

public partial class TutorialManager
{
    private enum GhostPracticeFailure
    {
        None,
        HitGhost,
        MissedNormalNote
    }

    private static readonly NoteType[] GhostPracticePattern = { NoteType.HIGH, NoteType.LOW, NoteType.HIGH };
    private static readonly int[] GhostPracticeGridSteps = { 1, 3, 5 };

    private Coroutine ghostPracticeDemo;
    private bool ghostPracticeTurnActive;
    private bool ghostPracticeExampleVisible;
    private int ghostPracticeNoteId = -1;
    private GhostPracticeFailure firstGhostPracticeFailure;

    private IEnumerator RunGhostSignalPractice()
    {
        practiceSanity.ResetSanity();
        SetSanityVisible(true);
        UpdatePracticeSanityHud();
        hud?.ClearAttackProgress();

        var exampleLine = new TutorialGuideLineData { text = "이번엔 <b>'유령 신호'</b>라모. 두 노트를 봐모!" };
        var demoLine = new TutorialGuideLineData { text = "흐린 유령 노트는 <b>받아치면 안 된다</b>모!" };
        yield return PlaySurpriseGuide(
            new[]
            {
                exampleLine,
                demoLine,
                new TutorialGuideLineData { text = "이번엔 네 차례라모. 유령을 조심해모!" }
            },
            (_, line) =>
            {
                if (line == exampleLine)
                    ShowGhostPracticeExample(showNormalNote: true);
                else if (line == demoLine)
                {
                    ClearGhostPracticeExample();
                    dialoguePlayer.BeginExternalManualAdvanceLock();
                    ghostPracticeDemo = StartCoroutine(PlayGhostPracticeDemo());
                }
            });

        yield return RunSurprisePractice(
            startDspTime => RunGhostPracticeTurn(startDspTime, isDemo: false),
            GetGhostPracticeFailureFeedback,
            new TutorialGuideLineData { text = "완벽하모! 유령에게 속지 않았구나모!" });

        ClearGhostPracticeExample();
        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        HidePanelMessages();
    }

    private void ShowGhostPracticeExample(bool showNormalNote)
    {
        ClearGhostPracticeExample();
        AttackSide side = showNormalNote ? playerSide : GetOpponentSide(playerSide);
        double beatSeconds = GetTutorialBeatSeconds();
        double duration = beatSeconds * 4;
        double gridStepSeconds = beatSeconds / 2;
        float startX;
        float endX;
        if (showNormalNote)
        {
            gameCamera?.SetAttackView(side);
            startX = attackTurnRenderer.GetStartX(side);
            endX = attackTurnRenderer.GetEndX(side);
            attackTurnRenderer.SpawnAttackNote(side, new NoteData
            {
                noteId = nextDemoNoteId++,
                noteType = GhostPracticePattern[0],
                noteRelativeTime = GhostPracticeGridSteps[0] * gridStepSeconds
            }, duration);
        }
        else
        {
            startX = attackTurnRenderer.GetJudgeLineX(side);
            endX = startX;
        }

        attackTurnRenderer.SpawnGhostNote(
            new GhostNoteData
            {
                noteId = nextDemoNoteId++,
                noteType = GhostPracticePattern[1],
                noteRelativeTime = GhostPracticeGridSteps[1] * gridStepSeconds
            },
            duration, startX, endX,
            Def01SurpriseEventHandler.DefaultGhostNoteAlpha);
        ghostPracticeExampleVisible = true;
    }

    private void ClearGhostPracticeExample()
    {
        if (!ghostPracticeExampleVisible)
            return;
        ghostPracticeExampleVisible = false;
        attackTurnRenderer?.ClearAll();
    }

    private IEnumerator PlayGhostPracticeDemo()
    {
        double startDspTime = GetCurrentOrNextGuideBoundaryDspTime(
            AudioSettings.dspTime, allowRecentBoundary: false);
        yield return WaitUntilDspTime(startDspTime);
        yield return RunGhostPracticeTurn(startDspTime, isDemo: true);
        dialoguePlayer.EndExternalManualAdvanceLock();
        ghostPracticeDemo = null;
    }

    private IEnumerator RunGhostPracticeTurn(double attackStartDspTime, bool isDemo)
    {
        ClearGhostPracticeExample();
        ghostPracticeTurnActive = true;
        ghostPracticeNoteId = -1;
        firstGhostPracticeFailure = GhostPracticeFailure.None;
        latestDefenseResultAvailable = false;
        defenseEnded = false;
        PrepareAttackWaitState();

        AttackSide attackerSide = isDemo ? playerSide : GetOpponentSide(playerSide);
        currentHudAttackerSide = attackerSide;
        showCurrentDefenseKeyHints = false;
        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        gameCamera?.SetAttackView(attackerSide);
        hud?.SetTurnOwner(GetPlayerId(attackerSide));
        attackTurn.StartTutorialAttackDemo(
            attackerSide, null, GhostPracticePattern, GhostPracticeGridSteps, attackStartDspTime);

        double defenseStartDspTime = attackStartDspTime + attackTurn.AttackDuration;
        yield return WaitUntilDspTime(
            attackStartDspTime + attackTurn.AttackDuration * Def01SurpriseEventHandler.FirstConversionProgress);

        var notes = attackTurn.CurrentCreatedNotes;
        if (notes.Count > 1)
            ShowGhostPracticeConversion(notes[1], defenseStartDspTime);

        yield return WaitAttackEnd();
        if (attackEnded && lastAttackNotes.Count == GhostPracticePattern.Length)
        {
            if (ghostPracticeNoteId < 0)
                ShowGhostPracticeConversion(lastAttackNotes[1], defenseStartDspTime);

            defenseTurn.OnDefenseBegan += ActivateGhostPracticeNote;
            if (!isDemo)
            {
                defenseTurn.OnGhostNoteHit += HandlePracticeGhostHit;
                defenseTurn.OnJudgment += HandlePracticeGhostNormalJudgment;
            }

            yield return RunDefenseTurnForExistingNotes(
                attackerSide,
                isAiDefense: isDemo,
                inputStep: isDemo ? TutorialStep.None : TutorialStep.SurpriseDefensePractice,
                useViewTransitionDelay: false,
                forcedDefenseStartDspTime: defenseStartDspTime);
        }

        EndGhostPracticeTurn();
    }

    private void ShowGhostPracticeConversion(NoteData note, double defenseStartDspTime)
    {
        ghostPracticeNoteId = note.noteId;
        NoteRenderer.Instance?.ConvertNoteToGhost(
            note.noteId, Def01SurpriseEventHandler.DefaultGhostNoteAlpha,
            defenseStartDspTime + note.noteRelativeTime);
    }

    private void ActivateGhostPracticeNote()
    {
        defenseTurn.ConvertSelectedNotesToGhosts(
            new[] { ghostPracticeNoteId }, Def01SurpriseEventHandler.DefaultGhostNoteAlpha, 0.0, null);
    }

    private void HandlePracticeGhostHit(GhostNoteData note)
    {
        if (firstGhostPracticeFailure == GhostPracticeFailure.None)
            firstGhostPracticeFailure = GhostPracticeFailure.HitGhost;

        hud?.ShowJudgment(Judgment.MISS, currentDefenseAttackerSide);
        GetDefenseLabel(currentDefenseAttackerSide)?.ShowJudgment(Judgment.MISS);
        practiceSanity.ApplyDirect(GetPlayerId(playerSide), Def01SurpriseEventHandler.DefaultGhostHitPenalty);
        UpdatePracticeSanityHud();
    }

    private void HandlePracticeGhostNormalJudgment(Judgment judgment)
    {
        if (judgment != Judgment.MISS)
            return;

        if (firstGhostPracticeFailure == GhostPracticeFailure.None)
            firstGhostPracticeFailure = GhostPracticeFailure.MissedNormalNote;
        practiceSanity.ApplyDefenseMiss(GetPlayerId(playerSide));
        UpdatePracticeSanityHud();
    }

    private TutorialGuideLineData GetGhostPracticeFailureFeedback()
    {
        if (firstGhostPracticeFailure == GhostPracticeFailure.None &&
            latestDefenseResultAvailable && latestDefenseMissCount == 0 &&
            latestDefenseTotalCount == GhostPracticePattern.Length)
            return null;

        if (firstGhostPracticeFailure == GhostPracticeFailure.HitGhost)
        {
            ShowGhostPracticeExample(showNormalNote: false);
            return new TutorialGuideLineData { text = "유령 노트는 그냥 <b>흘려보내라모!</b>" };
        }

        return new TutorialGuideLineData
        {
            text = "첫 박과 셋째 박에 <b>F</b>를 눌러라모!",
            highlightHighBit = true
        };
    }

    private void EndGhostPracticeTurn()
    {
        if (!ghostPracticeTurnActive)
            return;

        ghostPracticeTurnActive = false;
        if (defenseTurn != null)
        {
            defenseTurn.OnDefenseBegan -= ActivateGhostPracticeNote;
            defenseTurn.OnGhostNoteHit -= HandlePracticeGhostHit;
            defenseTurn.OnJudgment -= HandlePracticeGhostNormalJudgment;
            if (defenseTurn.IsRunning)
                defenseTurn.CancelDefense();
            else
                defenseTurn.DeactivateGhostSignal();
        }

        if (!attackEnded && attackTurn != null)
            attackTurn.CancelAttack();
        attackTurnRenderer?.ClearAll();
        hud?.ClearAttackProgress();
    }

    private void StopGhostSignalPractice()
    {
        if (ghostPracticeDemo != null)
        {
            StopCoroutine(ghostPracticeDemo);
            ghostPracticeDemo = null;
            dialoguePlayer?.EndExternalManualAdvanceLock();
        }
        EndGhostPracticeTurn();
        ClearGhostPracticeExample();
    }
}
