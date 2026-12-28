using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class TutorialManager
{
#if UNITY_EDITOR
    public const string PulsePracticePreviewKey = "RhythmOrbit.Tutorial.PreviewPulsePractice";
#endif

    private const int PulseTargetNoteCount = 3;

    [Header("Surprise Event Practice")]
    [SerializeField] private GameObject pulseInterferenceOverlay;
    [SerializeField] private SanitySystem practiceSanity;

    private AttackResult latestAttackResult;
    private bool practiceAttackHadInput;
    private bool pulseAttackActive;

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

    private IEnumerator PlaySurpriseGuide(TutorialGuideLineData[] lines)
    {
        currentStep = TutorialStep.SurpriseDialogue;
        SetTutorialFrameVisible(true);
        HidePanelMessages();
        yield return dialoguePlayer.PlayLines(lines, guideBeatsPerLine);
        currentStep = TutorialStep.None;
    }

    private IEnumerator RunSurprisePractice(
        Func<double, IEnumerator> runAttempt,
        Func<TutorialGuideLineData> getFailureFeedback,
        TutorialGuideLineData successLine)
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
                yield return PlaySurpriseGuide(new[] { successLine });
                yield break;
            }

            failureCount++;
            bool? retry = null;
            SetTutorialFrameVisible(true);
            dialoguePlayer.ShowPracticeFeedback(failure, failureCount >= 2, choice => retry = choice);
            yield return new WaitUntil(() => retry.HasValue);
            if (retry == false)
                yield break;
        }
    }

    private IEnumerator RunPulseAttack(double startDspTime)
    {
        practiceAttackHadInput = false;
        latestAttackResult = default;
        attackTurn.OnAttackBadTimingInput += HandlePracticeAttackBadTiming;
        yield return RunPlayerAttackTurn(
            null, PulseTargetNoteCount, TutorialStep.SurpriseAttackPractice, startDspTime,
            () =>
            {
                pulseAttackActive = true;
                pulseInterferenceOverlay.SetActive(true);
            });
        EndPulseAttack();

        if (!attackEnded)
        {
            attackTurn.CancelAttack();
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

    private void HandlePracticeAttackBadTiming()
    {
        practiceSanity.ApplyDirect(GetPlayerId(playerSide), practiceSanity.BadTimingInputPenalty);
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
        if (attackTurn != null)
            attackTurn.OnAttackBadTimingInput -= HandlePracticeAttackBadTiming;
        if (pulseInterferenceOverlay != null)
            pulseInterferenceOverlay.SetActive(false);
        pulseAttackActive = false;
    }

    private void StopSurprisePractice()
    {
        if (pulseAttackActive && attackTurn != null)
            attackTurn.CancelAttack();
        EndPulseAttack();
        if (dialoguePlayer != null)
            dialoguePlayer.ClosePracticeChoices();
    }
}
