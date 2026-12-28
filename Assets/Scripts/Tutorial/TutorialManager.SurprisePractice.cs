using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class TutorialManager
{
#if UNITY_EDITOR
    public const string PulsePracticePreviewKey = "RhythmOrbit.Tutorial.PreviewPulsePractice";
    public const string SurprisePracticeEndPreviewKey = "RhythmOrbit.Tutorial.PreviewSurpriseEnd";
#endif

    private const int PulseTargetNoteCount = 3;
    private const int IncompleteTransmissionTargetNoteCount = 2;
    private const string SurprisePracticeEndText = "이걸로 기습 이벤트 연습도 끝이라모!";

    [Header("Surprise Event Practice")]
    [SerializeField] private GameObject pulseInterferenceOverlay;
    [SerializeField] private SanitySystem practiceSanity;

    private AttackResult latestAttackResult;
    private bool practiceAttackHadInput;
    private bool pulseAttackActive;
    private bool incompleteTransmissionActive;
    private Coroutine incompleteTransmissionDemo;
    private NoteType? firstIncompletePracticeNote;

    private IEnumerator RunSurpriseEventPractice()
    {
        yield return RunPulseInterferencePractice();
        yield return RunIncompleteTransmissionPractice();
        yield return RunGhostSignalPractice();
        yield return RunAudioReceptionPractice();
    }

    private IEnumerator ShowSurprisePracticeExit()
    {
        // Remove this temporary exit when the long-note section is connected.
        currentStep = TutorialStep.SurprisePracticeEnd;
        StopGuideMetronome();
        yield return OpenTutorialExitAfterDelay(hideDialogue: true);
    }

    private IEnumerator RunPulseInterferencePractice()
    {
        practiceSanity.ResetSanity();
        SetSanityVisible(true);
        UpdatePracticeSanityHud();
        gameCamera?.SetAttackView(playerSide);
        hud?.SetTurnOwner(GetPlayerId(playerSide));
        hud?.ClearAttackProgress();

        yield return PlaySurpriseGuide(new[]
        {
            new TutorialGuideLineData { text = "교신 중엔 <b>기습 이벤트</b>가 생기기도 한다모." },
            new TutorialGuideLineData { text = "첫 번째 이벤트는 <b>'펄스 간섭'</b>이라모." },
            new TutorialGuideLineData { text = "레인 위로 펄스 파동이 지나가기도 한다모." },
            new TutorialGuideLineData { text = "파동은 <b>무시</b>하고 박자만 느끼라모!" },
            new TutorialGuideLineData
            {
                text = "자, 별 세 개를 채워보라모!",
                highlightStars = true,
                highlightedStarCount = PulseTargetNoteCount
            }
        });

        yield return RunSurprisePractice(
            RunPulseAttack,
            GetPulseFailureFeedback,
            new TutorialGuideLineData { text = "잘했다모. 펄스 파동도 끄떡없다모!" });

        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        HidePanelMessages();
    }

    private IEnumerator RunIncompleteTransmissionPractice()
    {
        practiceSanity.ResetSanity();
        SetSanityVisible(true);
        UpdatePracticeSanityHud();
        gameCamera?.SetAttackView(playerSide);
        hud?.SetTurnOwner(GetPlayerId(playerSide));
        hud?.ClearAttackProgress();

        var halfNoteLine = new TutorialGuideLineData { text = "한 번만 누르면 비트가 만들어지지 않는다모." };
        var demoLine = new TutorialGuideLineData
        {
            text = "내가 먼저 보여주겠다모!",
            highlightHighBit = true,
            highlightLowBit = true
        };

        yield return PlaySurpriseGuide(
            new[]
            {
                new TutorialGuideLineData { text = "다음은 <b>'불완전 송신'</b>이라모!" },
                new TutorialGuideLineData { text = "같은 키를 <b>빠르게 두 번</b> 누르면 된다모!" },
                halfNoteLine,
                demoLine,
                new TutorialGuideLineData
                {
                    text = "이번엔 네가 별 두 개를 채워보라모!",
                    highlightStars = true
                }
            },
            (_, line) =>
            {
                if (line == halfNoteLine)
                    ShowIncompleteTransmissionExample();
                else if (line == demoLine)
                {
                    attackTurnRenderer.ClearHalfNote();
                    dialoguePlayer.BeginExternalManualAdvanceLock();
                    incompleteTransmissionDemo = StartCoroutine(PlayIncompleteTransmissionDemo());
                }
            });

        yield return RunSurprisePractice(
            RunIncompleteTransmissionAttack,
            GetIncompleteTransmissionFailureFeedback,
            new TutorialGuideLineData { text = "좋아! 비트가 온전히 도착했다모!" });

        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        HidePanelMessages();
    }

    private void ShowIncompleteTransmissionExample()
    {
        Vector3? position = attackTurnRenderer.SpawnHalfAttackNote(playerSide, NoteType.HIGH, 0.5, 1.0);
        if (position.HasValue)
            HitEffectSpawner.Instance?.PlayHalfNote(NoteType.HIGH, position.Value, flipX: playerSide == AttackSide.P2);
    }

    private IEnumerator PlayIncompleteTransmissionDemo()
    {
        double startDspTime = GetCurrentOrNextGuideBoundaryDspTime(
            AudioSettings.dspTime, allowRecentBoundary: false);
        yield return WaitUntilDspTime(startDspTime);

        PrepareAttackWaitState();
        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        showCurrentDefenseKeyHints = false;
        incompleteTransmissionActive = true;
        attackTurn.ActivateDoubleTapMode(IncompleteTransmissionTargetNoteCount);
        attackTurn.StartTutorialAttackDemo(
            playerSide, null, new[] { NoteType.HIGH, NoteType.LOW }, new[] { 1, 5 },
            startDspTime);
        yield return WaitAttackEnd();

        EndIncompleteTransmission(cancelAttack: !attackEnded);
        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        dialoguePlayer.EndExternalManualAdvanceLock();
        incompleteTransmissionDemo = null;
    }

    private IEnumerator PlaySurpriseGuide(
        TutorialGuideLineData[] lines,
        Action<int, TutorialGuideLineData> onLineStarted = null,
        bool keepLastLineVisible = false)
    {
        currentStep = TutorialStep.SurpriseDialogue;
        SetTutorialFrameVisible(true);
        HidePanelMessages();
        yield return dialoguePlayer.PlayLines(lines, guideBeatsPerLine, onLineStarted: onLineStarted,
            keepLastLineVisible: keepLastLineVisible);
        currentStep = TutorialStep.None;
    }

    private IEnumerator RunSurprisePractice(
        Func<double, IEnumerator> runAttempt,
        Func<TutorialGuideLineData> getFailureFeedback,
        TutorialGuideLineData successLine,
        TutorialGuideLineData endLine = null)
    {
        int failureCount = 0;
        while (true)
        {
            currentStep = TutorialStep.None;
            double attackStart = GetCurrentOrNextGuideBoundaryDspTime(
                AudioSettings.dspTime, allowRecentBoundary: false);
            yield return WaitUntilDspTime(attackStart);
            SetTutorialFrameVisible(false);
            yield return runAttempt(attackStart);

            TutorialGuideLineData failure = getFailureFeedback();
            if (failure == null)
            {
                yield return PlaySurpriseGuide(endLine == null
                    ? new[] { successLine }
                    : new[] { successLine, endLine }, keepLastLineVisible: endLine != null);
                yield break;
            }

            failureCount++;
            bool retry = false;
            yield return WaitForPracticeChoice(failure, failureCount, choice => retry = choice);
            if (!retry)
            {
                if (endLine != null)
                    yield return PlaySurpriseGuide(new[] { endLine }, keepLastLineVisible: true);
                yield break;
            }
        }
    }

    private IEnumerator WaitForPracticeChoice(
        TutorialGuideLineData feedback, int failureCount, Action<bool> onChoice)
    {
        bool? retry = null;
        SetTutorialFrameVisible(true);
        dialoguePlayer.ShowPracticeFeedback(feedback, failureCount >= 2, choice => retry = choice);
        yield return new WaitUntil(() => retry.HasValue);
        onChoice(retry.Value);
    }

    private IEnumerator RunPulseAttack(double startDspTime)
    {
        yield return RunSurpriseAttack(startDspTime, PulseTargetNoteCount,
            () =>
            {
                pulseAttackActive = true;
                pulseInterferenceOverlay.SetActive(true);
            },
            EndPulseAttack);
    }

    private IEnumerator RunIncompleteTransmissionAttack(double startDspTime)
    {
        firstIncompletePracticeNote = null;
        yield return RunSurpriseAttack(startDspTime, IncompleteTransmissionTargetNoteCount,
            () =>
            {
                incompleteTransmissionActive = true;
                attackTurn.OnHalfNoteIncomplete += HandlePracticeIncompleteNote;
                attackTurn.ActivateDoubleTapMode(
                    IncompleteTransmissionTargetNoteCount, countOnlyCompletedExtras: true);
            },
            () => EndIncompleteTransmission(cancelAttack: false));
    }

    private IEnumerator RunSurpriseAttack(double startDspTime, int targetNoteCount, Action begin, Action end)
    {
        practiceAttackHadInput = false;
        latestAttackResult = default;
        attackTurn.OnAttackBadTimingInput += HandlePracticeAttackBadTiming;
        yield return RunPlayerAttackTurn(null, targetNoteCount, TutorialStep.SurpriseAttackPractice, startDspTime, begin);
        attackTurn.OnAttackBadTimingInput -= HandlePracticeAttackBadTiming;

        if (!attackEnded)
            attackTurn.CancelAttack();
        end();
        if (!attackEnded)
        {
            yield break;
        }

        practiceSanity.ApplyAttackResult(GetPlayerId(playerSide), latestAttackResult);
        UpdatePracticeSanityHud();
    }

    private TutorialGuideLineData GetPulseFailureFeedback()
    {
        if (!practiceAttackHadInput)
        {
            return new TutorialGuideLineData
            {
                text = "펄스 파동은 무시하고 <b>F</b>나 <b>J</b>를 눌러보라모!",
                highlightHighBit = true,
                highlightLowBit = true
            };
        }

        if (!attackEnded || latestAttackResult.MissingNoteCount > 0 || latestAttackResult.ExtraNoteCount > 0)
        {
            return new TutorialGuideLineData
            {
                text = "반주에 맞춰 <b>별 세 개</b>를 채워보라모!"
            };
        }

        return null;
    }

    private TutorialGuideLineData GetIncompleteTransmissionFailureFeedback()
    {
        if (!practiceAttackHadInput)
        {
            return new TutorialGuideLineData
            {
                text = "F나 J를 <b>빠르게 두 번</b> 눌러보라모!",
                highlightHighBit = true,
                highlightLowBit = true
            };
        }

        if (attackEnded && latestAttackResult.MissingNoteCount == 0 && latestAttackResult.ExtraNoteCount == 0)
            return null;

        if (firstIncompletePracticeNote is NoteType firstKey)
        {
            return new TutorialGuideLineData
            {
                text = "<b>같은 키</b>를 두 번 빠르게 눌러보라모!",
                highlightHighBit = firstKey == NoteType.HIGH,
                highlightLowBit = firstKey == NoteType.LOW
            };
        }

        return new TutorialGuideLineData
        {
            text = "노트를 <b>두 개</b>만 완성해서 보내라모!",
            highlightStars = true
        };
    }

    private void HandlePracticeAttackBadTiming()
    {
        if (practiceSanity == null)
            return;

        practiceSanity.ApplyDirect(GetPlayerId(playerSide), practiceSanity.BadTimingInputPenalty);
        UpdatePracticeSanityHud();
    }

    private void HandlePracticeIncompleteNote()
    {
        firstIncompletePracticeNote ??= attackTurn.IncompleteHalfNoteType;
        practiceSanity.ApplyDirect(GetPlayerId(playerSide), Atk01SurpriseEventHandler.DefaultIncompletePenalty);
        UpdatePracticeSanityHud();
    }

    private void UpdatePracticeSanityHud()
    {
        hud?.UpdateSanity(practiceSanity.P1Sanity, practiceSanity.P2Sanity, practiceSanity.MaxSanity);
    }

    private void UpdatePracticeChoiceInput()
    {
        if (dialoguePlayer == null)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;
        if (keyboard.leftArrowKey.wasPressedThisFrame)
            dialoguePlayer.SelectPracticeChoice(retry: true);
        else if (keyboard.rightArrowKey.wasPressedThisFrame)
            dialoguePlayer.SelectPracticeChoice(retry: false);
    }

    private void EndPulseAttack()
    {
        if (pulseInterferenceOverlay != null)
            pulseInterferenceOverlay.SetActive(false);
        pulseAttackActive = false;
    }

    private void EndIncompleteTransmission(bool cancelAttack)
    {
        if (!incompleteTransmissionActive || attackTurn == null)
            return;

        incompleteTransmissionActive = false;
        attackTurn.OnHalfNoteIncomplete -= HandlePracticeIncompleteNote;
        if (cancelAttack)
            attackTurn.CancelAttack();
        attackTurn.DeactivateDoubleTapMode();
    }

    private void StopSurprisePractice()
    {
        if (incompleteTransmissionDemo != null)
        {
            StopCoroutine(incompleteTransmissionDemo);
            incompleteTransmissionDemo = null;
            dialoguePlayer?.EndExternalManualAdvanceLock();
        }
        if (attackTurn != null)
        {
            attackTurn.OnAttackBadTimingInput -= HandlePracticeAttackBadTiming;
            if (pulseAttackActive)
                attackTurn.CancelAttack();
        }
        EndPulseAttack();
        EndIncompleteTransmission(cancelAttack: true);
        StopGhostSignalPractice();
        StopAudioReceptionPractice();
        if (attackTurnRenderer != null)
            attackTurnRenderer.ClearHalfNote();
        if (dialoguePlayer != null)
            dialoguePlayer.ClosePracticeChoices();
    }
}
