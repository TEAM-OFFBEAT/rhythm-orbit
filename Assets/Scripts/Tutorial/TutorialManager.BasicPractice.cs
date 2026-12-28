using System;
using System.Collections;
using UnityEngine;

public partial class TutorialManager
{
    private bool basicRallyActive;
    private bool basicRallyFailed;
    private bool basicAttackHadInput;
    private int basicDefenseTapCount;
    private bool basicDefenseWrongKey;

    private bool BasicRallyPlayerDefeated =>
        basicRallyActive && practiceSanity.IsPlayerDefeated(GetPlayerId(playerSide));

    private IEnumerator RunAttackPractice()
    {
        ShowPanelMessagesForPractice();

        TutorialPatternData firstPractice = patternProvider.GetAttackPracticePattern();
        bool completed = false;
        yield return RunBasicPracticeStage(
            2,
            (practice, start) => RunBasicAttackAttempt(practice == 0 ? firstPractice.message : null, practice + 2, start),
            GetBasicAttackFailure,
            practice =>
            {
                if (practice == 0)
                    dialoguePlayer?.ShowReactionForBeats("좋아! 바로 그거라모!", guideBeatsPerLine, hideWhenFinished: false);
                else
                    completed = true;
            },
            consecutivePracticeInterval: GetGuideMetronomeIntervalSeconds() * 2,
            getPreparationLine: practice => new TutorialGuideLineData
            {
                text = practice == 0
                    ? "네 차례라모! 별 두 개만큼 보내보라모!"
                    : "이번엔 별 세 개! 리듬을 만들어 보라모!",
                highlightStars = true,
                highlightedStarCount = practice + 2
            },
            showFrameBetweenPractices: false,
            openingPreparationDialogueStep: TutorialStep.AttackDialogue);

        if (completed)
        {
            currentStep = TutorialStep.AttackDialogue;
            yield return PlayDialogue(new[]
            {
                new TutorialGuideLineData { text = "잘 받았다모! 이번엔 내가 보내볼까모!" }
            }, keepLastLineVisible: true, blinkBeforeNextSequence: true);
        }
    }

    private IEnumerator RunBasicAttackAttempt(string message, int targetCount, double startDspTime)
    {
        basicAttackHadInput = false;
        attackTurn.OnAttackBadTimingInput += HandlePracticeAttackBadTiming;
        yield return RunPlayerAttackTurn(message, targetCount, TutorialStep.AttackPractice, startDspTime);
        attackTurn.OnAttackBadTimingInput -= HandlePracticeAttackBadTiming;
        ApplyBasicAttackResult();
    }

    private TutorialGuideLineData GetBasicAttackFailure(int _)
    {
        if (attackEnded && latestAttackResult.MissingNoteCount == 0 && latestAttackResult.ExtraNoteCount == 0)
            return null;

        if (!basicAttackHadInput)
        {
            return new TutorialGuideLineData
            {
                text = "어라? <b>F</b>나 <b>J</b>를 눌러보라모!",
                highlightHighBit = true,
                highlightLowBit = true
            };
        }

        return new TutorialGuideLineData
        {
            text = attackEnded && latestAttackResult.ExtraNoteCount > 0
                ? "비트가 너무 많다모! <b>별 개수</b>를 확인하라모!"
                : "<b>빈 별</b>이 남았다모. 비트를 더 보내보라모!"
        };
    }

    private IEnumerator RunDefensePractice()
    {
        ShowPanelMessagesForPractice();
        bool completed = false;
        yield return RunBasicPracticeStage(3, RunBasicDefenseAttempt, GetBasicDefenseFailure,
            practice =>
            {
                if (practice < 2)
                {
                    string reaction = practice == 0 ? "오! 제법인데모?" : "좋아! 이제 감이 좀 오나모?";
                    dialoguePlayer?.ShowReactionForBeats(reaction, defenseReactionBeats, hideWhenFinished: false);
                }
                else
                {
                    completed = true;
                }
            },
            // A defense exercise spans Rimo's attack and the player's defense.
            consecutivePracticeInterval: GetGuideMetronomeIntervalSeconds() * 2,
            getPreparationLine: practice => practice == 0
                ? new TutorialGuideLineData { text = "먼저 F부터 받아쳐 보라모!", highlightHighBit = true }
                : null,
            openingPreparationDialogueStep: TutorialStep.DefenseDialogue);

        if (completed)
        {
            currentStep = TutorialStep.DefenseDialogue;
            yield return PlayDialogue(new[]
            {
                new TutorialGuideLineData { text = "완벽하모! 방어도 문제 없겠다모!" },
                new TutorialGuideLineData { text = "그럼 이제 서로 비트를 주고받아 볼까모?" }
            }, keepLastLineVisible: true, blinkBeforeNextSequence: true);
        }
    }

    private IEnumerator RunBasicDefenseAttempt(int practice, double startDspTime)
    {
        basicDefenseTapCount = 0;
        basicDefenseWrongKey = false;
        latestDefenseResultAvailable = false;
        defenseTurn.OnDefenseTapJudged += HandleBasicDefenseTap;
        defenseTurn.OnJudgment += HandleBasicDefenseJudgment;
        yield return RunOpponentDemoAttackThenDefense(
            GetDefensePracticePattern(practice), TutorialStep.DefensePractice,
            forcedAttackStartDspTime: startDspTime, useDefenseViewDelay: false,
            onDefenseStarted: practice == 0 ? null : () => dialoguePlayer?.ShowPracticeLine(
                practice == 1
                    ? new TutorialGuideLineData { text = "이번엔 J를 보내보겠다모!", highlightLowBit = true }
                    : new TutorialGuideLineData { text = "이번엔 여러 비트를 보내겠다모!" }, guideBeatsPerLine));
        defenseTurn.OnDefenseTapJudged -= HandleBasicDefenseTap;
        defenseTurn.OnJudgment -= HandleBasicDefenseJudgment;
    }

    private void HandleBasicDefenseTap(DefenseTurn.TapOutcome outcome)
    {
        basicDefenseTapCount++;
        basicDefenseWrongKey |= outcome == DefenseTurn.TapOutcome.WrongKey;
    }

    private TutorialGuideLineData GetBasicDefenseFailure(int practice)
    {
        int targetCount = practice < 2 ? 1 : 3;
        if (basicDefenseTapCount != targetCount)
        {
            return new TutorialGuideLineData
            {
                text = "<b>별의 개수</b>를 확인하고 받아쳐라모!",
                highlightStars = true,
                highlightedStarCount = targetCount
            };
        }

        if (latestDefenseResultAvailable && latestDefenseTotalCount == targetCount && latestDefenseMissCount == 0)
            return null;

        if (basicDefenseWrongKey)
        {
            return new TutorialGuideLineData
            {
                text = "<b>F</b>와 <b>J</b>를 헷갈린 것 같다모!",
                highlightHighBit = true,
                highlightLowBit = true
            };
        }

        return new TutorialGuideLineData
        {
            text = "노트가 판정선에 닿을 때 키를 눌러라모!",
            highlightDefenseJudgeLine = true
        };
    }

    private IEnumerator RunRallyPractice()
    {
        if (practiceSanity == null)
        {
            Debug.LogError("TutorialManager: 랠리 연습에 필요한 SanitySystem이 연결되지 않았습니다.", this);
            yield break;
        }

        ShowPanelMessagesForPractice();
        bool completed = false;
        yield return RunBasicPracticeStage(1, (_, start) => RunBasicRallyAttempt(start),
            _ => basicRallyFailed
                ? new TutorialGuideLineData { text = "아쉽게도 정신력을 다 썼다모..." }
                : null,
            _ => completed = true,
            getPreparationLine: _ => new TutorialGuideLineData
            {
                text = "그럼 네가 먼저 비트를 보내보라모!",
                highlightStars = true,
                highlightedStarCount = patternProvider.GetRallyPlayerPattern(0).NoteCount
            },
            openingPreparationDialogueStep: TutorialStep.RallyDialogue);

        if (completed)
        {
            currentStep = TutorialStep.RallyDialogue;
            yield return PlayDialogue(new[]
            {
                new TutorialGuideLineData { text = "해냈다모! 교신 성공이다모!" },
                new TutorialGuideLineData { text = "이걸로 기본 연습은 끝이라모!" }
            });
        }
    }

    private IEnumerator RunBasicRallyAttempt(double nextTurnStartDspTime)
    {
        ResetTutorialSanity();
        basicRallyActive = true;
        basicRallyFailed = false;
        attackTurn.OnAttackBadTimingInput += HandlePracticeAttackBadTiming;
        defenseTurn.OnJudgment += HandleBasicDefenseJudgment;

        for (int turn = 0; turn < rallyTurnCount; turn++)
        {
            if (turn % 2 == 0)
            {
                TutorialPatternData pattern = patternProvider.GetRallyPlayerPattern(turn);
                yield return RunPlayerAttackTurn(
                    pattern.message, pattern.NoteCount, TutorialStep.RallyAttack, nextTurnStartDspTime);

                if (!BasicRallyPlayerDefeated)
                    ApplyBasicAttackResult();

                if (!BasicRallyPlayerDefeated)
                {
                    yield return RunDefenseTurnForExistingNotes(
                        playerSide, isAiDefense: true, TutorialStep.None, useViewTransitionDelay: false);
                }
            }
            else
            {
                yield return RunOpponentDemoAttackThenDefense(
                    patternProvider.GetRallyOpponentPattern(turn), TutorialStep.RallyDefense,
                    forcedAttackStartDspTime: nextTurnStartDspTime, useDefenseViewDelay: false);
            }

            if (BasicRallyPlayerDefeated)
            {
                basicRallyFailed = true;
                attackTurn.CancelAttack();
                if (defenseTurn.IsRunning)
                    defenseTurn.CancelDefense();
            }

            attackTurnRenderer.ClearAll();
            hud?.ClearAttackProgress();
            hud?.ClearJudgments();
            if (basicRallyFailed || turn + 1 == rallyTurnCount)
                break;

            double turnDuration = GetGuideMetronomeIntervalSeconds() * 2;
            do
            {
                nextTurnStartDspTime += turnDuration;
            } while (nextTurnStartDspTime < AudioSettings.dspTime - guideBoundaryLateGraceSeconds);
            yield return WaitUntilDspTime(nextTurnStartDspTime);
        }

        StopBasicRallyPractice();
    }

    private void ApplyBasicAttackResult()
    {
        if (!attackEnded || practiceSanity == null)
            return;

        practiceSanity.ApplyAttackResult(GetPlayerId(playerSide), latestAttackResult);
        UpdatePracticeSanityHud();
    }

    private void HandleBasicDefenseJudgment(Judgment judgment)
    {
        if (currentDefenseIsAiDefense || judgment != Judgment.MISS || practiceSanity == null)
            return;

        practiceSanity.ApplyDefenseMiss(GetPlayerId(playerSide));
        UpdatePracticeSanityHud();
    }

    private void StopBasicRallyPractice()
    {
        if (!basicRallyActive)
            return;
        basicRallyActive = false;
        if (attackTurn != null)
            attackTurn.OnAttackBadTimingInput -= HandlePracticeAttackBadTiming;
        if (defenseTurn != null)
            defenseTurn.OnJudgment -= HandleBasicDefenseJudgment;
    }

    private IEnumerator RunBasicPracticeStage(
        int practiceCount,
        Func<int, double, IEnumerator> runAttempt,
        Func<int, TutorialGuideLineData> getFailure,
        Action<int> onSuccess = null,
        double? consecutivePracticeInterval = null,
        Func<int, TutorialGuideLineData> getPreparationLine = null,
        bool showFrameBetweenPractices = true,
        TutorialStep? openingPreparationDialogueStep = null)
    {
        int failureCount = 0;
        int practice = 0;
        double? consecutiveStartDspTime = null;
        bool isRetry = false;
        while (practice < practiceCount)
        {
            currentStep = TutorialStep.None;
            double now = AudioSettings.dspTime;
            double startDspTime = consecutiveStartDspTime
                ?? GetCurrentOrNextGuideBoundaryDspTime(now, allowRecentBoundary: !isRetry);
            if (startDspTime < now - guideBoundaryLateGraceSeconds)
                startDspTime = now;

            TutorialGuideLineData preparation = isRetry ? null : getPreparationLine?.Invoke(practice);
            bool waitForAdvance = practice == 0 && openingPreparationDialogueStep.HasValue &&
                preparation != null && dialoguePlayer != null;
            if (waitForAdvance)
            {
                currentStep = openingPreparationDialogueStep.Value;
                SetTutorialFrameVisible(true);
                HidePanelMessages();
                if (preparation.highlightStars)
                    hud?.ClearAttackProgress();

                yield return dialoguePlayer.PlayLines(new[] { preparation }, guideBeatsPerLine);
                currentStep = TutorialStep.None;
                startDspTime = GetCurrentOrNextGuideBoundaryDspTime(AudioSettings.dspTime, allowRecentBoundary: false);
            }
            else if (preparation != null && dialoguePlayer != null)
            {
                yield return WaitUntilDspTime(startDspTime);

                if (practice == 0 || showFrameBetweenPractices)
                {
                    SetTutorialFrameVisible(true);
                    HidePanelMessages();
                }

                if (preparation.highlightStars)
                    hud?.ClearAttackProgress();

                yield return dialoguePlayer.PlayLines(new[] { preparation }, guideMetronomeIntervalBeats,
                    forcedStartDspTime: startDspTime, autoAdvance: true);
                startDspTime += GetGuideMetronomeIntervalSeconds();
            }

            yield return WaitUntilDspTime(startDspTime);
            SetTutorialFrameVisible(false);
            yield return runAttempt(practice, startDspTime);
            currentStep = TutorialStep.None;

            TutorialGuideLineData failure = getFailure(practice);
            if (failure == null)
            {
                onSuccess?.Invoke(practice);
                practice++;
                isRetry = false;
                consecutiveStartDspTime = startDspTime + consecutivePracticeInterval;
                continue;
            }

            consecutiveStartDspTime = null;
            bool retry = false;
            yield return WaitForPracticeChoice(failure, ++failureCount, choice => retry = choice);
            if (!retry)
                yield break;
            isRetry = true;
        }
    }
}
