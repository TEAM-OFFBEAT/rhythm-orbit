
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using System;

/// <summary>
/// 튜토리얼 전체 진행을 담당한다.
/// 턴 재생은 기존 AttackTurn / DefenseTurn / AttackTurnRenderer / GameCamera / HUD를 그대로 사용한다.
/// </summary>
public partial class TutorialManager : MonoBehaviour
{
    private enum TutorialStep
    {
        None,
        IntroDialogue,
        AttackDialogue,
        AttackPractice,
        DefenseDialogue,
        DefensePractice,
        RallyDialogue,
        RallyAttack,
        RallyDefense,
        Complete,
        SurpriseDialogue,
        SurpriseAttackPractice,
        SurpriseDefensePractice
    }

    [Header("Core Turn Components")]
    [SerializeField] private AttackTurn attackTurn;
    [SerializeField] private DefenseTurn defenseTurn;
    [SerializeField] private AttackTurnRenderer attackTurnRenderer;
    [SerializeField] private GameCamera gameCamera;

    //[SerializeField] private GameObject lobbyButtonRoot;
    [SerializeField] private string lobbySceneName = "Lobby";
    
    [Header("UI")]
    [SerializeField] private HUD hud;
    [SerializeField] private JudgmentLabel p1DefenseJudgmentLabel;
    [SerializeField] private JudgmentLabel p2DefenseJudgmentLabel;
    [SerializeField] private TutorialDialoguePlayer dialoguePlayer;
    [SerializeField] private TutorialExitUI tutorialExitUI;

    [Tooltip("랠리 단계에서 처음 표시할 정신력 UI 루트. 비워두면 활성/비활성은 건드리지 않고 HUD 값만 갱신한다.")]
    [SerializeField] private GameObject mySanityUiRoot;
    [SerializeField] private GameObject opponentSanityUiRoot;
    [SerializeField] private GameObject tutorialFrameImage; 

    [Header("Tutorial Settings")]
    [SerializeField] private float tutorialBpm = 90f;
    [SerializeField] private AttackSide playerSide = AttackSide.P1;
    [SerializeField] private int rallyTurnCount = 8;
    [SerializeField] private int guideBeatsPerLine = 4;

    [SerializeField] private TutorialPatternProvider patternProvider;


    [Header("Timing")]
    [Tooltip("공격 시작 예약 지연. 튜토리얼에서는 즉시 입력이 먹도록 0 권장.")]
    [SerializeField] private float attackStartDelay = 0f;
    [SerializeField] private float viewTransitionDelay = 0.15f;
    //[Tooltip("튜토리얼 완료 후 로비 씬으로 자동 이동하기까지 대기 시간(초).")]
    //[SerializeField] private float lobbyTransitionDelay = 3f;
    [Tooltip("튜토리얼 완료 후 선택 창을 자동으로 표시하기까지 대기 시간(초).")]
    [SerializeField, Min(0f)] private float completionPanelDelay = 5f;
    [Tooltip("4박 경계선을 이 시간만큼 살짝 지난 경우에도 같은 경계선으로 인정한다. 공격 연습 시작 전 긴 공백 방지용.")]
    [SerializeField, Min(0f)] private float guideBoundaryLateGraceSeconds = 0.25f;

    [Header("Tutorial Sanity")]
    [SerializeField] private int tutorialMaxSanity = 100;
    [SerializeField] private int rallySanityLossPerTurn = 1;
    [SerializeField] private int tutorialMinimumSanity = 90;

    [Header("Defense Reaction")]
    [SerializeField] private int defenseReactionBeats = 4;

    [Header("Tutorial Sound")]
    [SerializeField] private bool playTutorialBgmOnStart = false;
    [SerializeField] private AudioClip tutorialBgmClip;
    private AudioSource tutorialBgmSource;
    [SerializeField, Range(0f, 1f)] private float tutorialBgmVolume = 1f;
    [SerializeField] private bool loopTutorialBgm = true;


    [SerializeField] private bool playHitSfx = true;
    [SerializeField] private bool playMissSfx = false;

    [Header("Tutorial Metronome Test")]
    [SerializeField] private bool playGuideMetronome = true;
    [SerializeField] private AudioClip guideMetronomeClip;
    [SerializeField] private AudioSource guideMetronomeLoopSource;

    [SerializeField, Min(1)] private int guideMetronomeIntervalBeats = 4;

    [Tooltip("튜토리얼 시작과 첫 메트로놈을 정확히 맞추기 위한 예약 여유 시간.")]
    [SerializeField, Min(0f)] private float tutorialStartLeadTime = 1f;

    [Header("Tutorial Direct Hit SFX")]
    [SerializeField] private bool useDirectTutorialHitSfx = true;
    [SerializeField] private AudioClip directHitHighClip;
    [SerializeField] private AudioClip directHitLowClip;
    [SerializeField, Range(0f, 1f)] private float directHitVolume = 1f;
    [SerializeField, Min(1)] private int directHitSourceCount = 4;

    private AudioSource[] directHitSources;
    private int nextDirectHitSourceIndex;
    private double tutorialStartDspTime;
    private bool latestDefenseResultAvailable;
    private int latestDefenseTotalCount;
    private int latestDefenseMissCount;
    private AudioClip generatedGuideMetronomeLoopClip;

    [Header("Practice Start Messages")]
    [SerializeField] private string attackPracticeStartMessage = "공격 연습 시작!";
    [SerializeField] private string defensePracticeStartMessage = "방어 연습 시작!";
    [SerializeField] private string rallyPracticeStartMessage = "랠리 연습 시작!";

    [SerializeField, Min(0)] private int practiceStartMessageBeats = 1;

    [Header("Attack Note UI Demo")]
    [SerializeField] private TutorialNoteExampleView highNoteExampleView;
    [SerializeField] private TutorialNoteExampleView lowNoteExampleView;

    [Header("Attack Turn Dialogue Demo")]
    [SerializeField, Min(0f)] private float attackDialogueDemoLeadSeconds = 0.15f;
    [SerializeField] private bool repeatAttackDialogueDemoUntilAdvance = true;

    private Coroutine attackDialogueDemoCoroutine;
    private bool attackDialogueDemoAdvanceRequested;

    [Header("Attack Beat Demo")]
    [SerializeField] private bool playAttackBeatDemo = true;

    [Tooltip("F 비트가 나온 뒤 J 비트가 나오기까지의 간격. 박자 단위.")]
    [SerializeField, Min(0f)] private float beatDemoIntervalBeats = 1f;
    
    [Tooltip("공격 설명 몇 번째 대사 시작 때 F/J 데모 노트를 제거할지 설정한다. 1부터 시작한다.")]
    [SerializeField, Min(1)] private int beatDemoClearLineNumber = 3;
    private Coroutine attackBeatDemoCoroutine;
    private Coroutine defenseDialogueDemoCoroutine;
    
    [Tooltip("고주파 노트가 공격 라인에서 생성될 위치 비율.0.5가 중앙이다.")]
    [SerializeField, Range(0f, 1f)] private float demoHighNotePositionRatio = 0.47f;

    [Tooltip("저주파 노트가 공격 라인에서 생성될 위치 비율. 0.5가 중앙이다.")]
    [SerializeField, Range(0f, 1f)] private float demoLowNotePositionRatio = 0.53f;

    //[SerializeField] private double beatDemoDuration = 2.0;
    [SerializeField] private int demoFirstNoteId = 900000;

    [Header("Tutorial Key Hint Colors")]
    [SerializeField] private Color highKeyHintColor = new Color(1f, 0.35f, 0.75f);
    [SerializeField] private Color lowKeyHintColor = new Color(0.35f, 1f, 0.45f);
    
    [Header("Intro Star Demo")]
    //[SerializeField] private bool showIntroStarDemo = true;

    //[Tooltip("인트로 설명 몇 번째 문장에서 별 UI를 보여줄지 설정한다. 1부터 시작한다.")]
    //[SerializeField, Min(1)] private int introStarDemoLineNumber = 3;

    [Tooltip("인트로에서 예시로 보여줄 목표 별 개수.")]
    [SerializeField, Min(1)] private int introStarDemoCount = 3;

    [Header("Guide Lines")]
    [SerializeField] private TutorialGuideLineData[] introGuideLines;
    [SerializeField] private TutorialGuideLineData[] attackGuideLines;
    [SerializeField] private TutorialGuideLineData[] defenseGuideLines;
    [SerializeField] private TutorialGuideLineData[] rallyGuideLines;

    [Header("Tutorial Pattern")]
    
    [Header("Debug")]
    [SerializeField] private bool logInputRouting = true;
    [SerializeField] private bool logTurnFlow = true;

    private TutorialStep currentStep = TutorialStep.None;
    private AttackSide currentHudAttackerSide = AttackSide.P1;
    private AttackSide currentDefenseAttackerSide = AttackSide.P1;

    private bool attackEnded;
    private bool defenseEnded;
    private string currentAttackMessage = "";
    private bool showDefenseJudgmentUi;
    private bool currentDefenseIsAiDefense;
    private bool showCurrentDefenseKeyHints;

    private int currentDefenseJudgmentIndex;
    

    private int tutorialP1Sanity;
    private int tutorialP2Sanity;

    private double lastAttackStartDspTime;
    private double lastAttackDuration;
    private int nextDemoNoteId;
    public bool IsTutorialCompleted => // 이전 완료 기록이 아니라, 현재 실행 중인 튜토리얼의 완료 여부다.
        currentStep == TutorialStep.Complete; 

    private readonly List<NoteData> lastAttackNotes = new List<NoteData>();

    private const string TutorialCompletedKey = "TutorialCompleted";

    private void OnEnable()
    {
        SubscribeEvents();
    }

    private void OnDisable()
    {
        StopSurprisePractice();
        StopAttackBeatDemoCoroutine();
        StopAttackDialogueDemoCoroutine();
        StopDefenseDialogueDemoCoroutine();
        ClearBeatDemoNotes();

        StopGuideMetronome();
        StopTutorialBgm();
        UnsubscribeEvents();
    }

    private void Start()
    {
        if (!ValidateReferences())
        {
            Debug.LogError("TutorialManager: 필수 참조가 없어 튜토리얼 시작 중단.");
            return;
        }

        StartCoroutine(RunTutorial());
    }

    private void LateUpdate()
    {
        ApplyTutorialSoundVolumes();
        UpdatePracticeChoiceInput();
    }

    private void ApplyTutorialSoundVolumes()
    {
        SoundManager soundManager = SoundManager.Instance;
        if (soundManager == null) return;

        if (tutorialBgmSource != null)
        {
            tutorialBgmSource.volume =
                soundManager.GetScaledBgmVolume(tutorialBgmVolume);
        }

        if (guideMetronomeLoopSource != null)
        {
            guideMetronomeLoopSource.volume =
                soundManager.GetScaledSfxVolume(1f);
        }

        if (directHitSources != null)
        {
            foreach (AudioSource source in directHitSources)
            {
                if (source != null)
                {
                    source.volume =
                        soundManager.GetScaledSfxVolume(1f);
                }
            }
        }
    }

    private void SubscribeEvents()
    {
        if (attackTurn != null)
        {
            attackTurn.OnAttackEnded += HandleAttackEnded;
            attackTurn.OnAttackMessageSelected += HandleAttackMessageSelected;
            attackTurn.OnAttackProgressChanged += HandleAttackProgressChanged;
            attackTurn.OnAttackNoteCreated += HandleTutorialAttackNoteCreated;
        }

        if (defenseTurn != null)
        {
            defenseTurn.OnDefenseEnded += HandleDefenseEnded;
            defenseTurn.OnJudgment += HandleJudgment;
            defenseTurn.OnDefenseInputResolved += HandleDefenseInputResolved;
        }
    }

    private void UnsubscribeEvents()
    {
        if (attackTurn != null)
        {
            attackTurn.OnAttackEnded -= HandleAttackEnded;
            attackTurn.OnAttackMessageSelected -= HandleAttackMessageSelected;
            attackTurn.OnAttackProgressChanged -= HandleAttackProgressChanged;
            attackTurn.OnAttackNoteCreated -= HandleTutorialAttackNoteCreated;
        }

        if (defenseTurn != null)
        {
            defenseTurn.OnDefenseEnded -= HandleDefenseEnded;
            defenseTurn.OnJudgment -= HandleJudgment;
            defenseTurn.OnDefenseInputResolved -= HandleDefenseInputResolved;
        }
    }

    /// <summary>
    /// 인트로 설명 → 공격 설명 → 공격연습 → 방어 설명 → 방어연습
    /// → 랠리 설명 → 랠리연습 순서로 진행한다.
    /// </summary>
    private IEnumerator RunTutorial()
    {
#if UNITY_EDITOR
        bool pulsePreview = UnityEditor.SessionState.GetBool(PulsePracticePreviewKey, false);
        UnityEditor.SessionState.EraseBool(PulsePracticePreviewKey);
#endif
        InitializeTutorial();

        if (playTutorialBgmOnStart && tutorialBgmClip != null &&
            tutorialBgmClip.loadState == AudioDataLoadState.Unloaded)
        {
            tutorialBgmClip.LoadAudioData();
        }

        while (SceneLoadingScreen.IsLoading)
            yield return null;

        if (playTutorialBgmOnStart && tutorialBgmClip != null)
        {
            float audioDeadline = Time.realtimeSinceStartup + 10f;
            while (tutorialBgmClip.loadState == AudioDataLoadState.Loading &&
                   Time.realtimeSinceStartup < audioDeadline)
            {
                yield return null;
            }
        }

        // Use the same scheduled start for the music and gameplay after the scene reveal.
        tutorialStartDspTime = AudioSettings.dspTime + Mathf.Max(0.05f, tutorialStartLeadTime);
        RhythmClock.Instance?.StartClock(tutorialStartDspTime);
        StartTutorialBgm(tutorialStartDspTime);
        StartGuideMetronome(tutorialStartDspTime);

        yield return WaitUntilDspTime(tutorialStartDspTime);

#if UNITY_EDITOR
        if (pulsePreview)
        {
            if (pulseInterferenceOverlay != null && practiceSanity != null)
                yield return RunSurpriseEventPractice();
            else
                Debug.LogError("TutorialManager: 펄스 간섭 테스트에 필요한 씬 참조가 없습니다.", this);
            StopGuideMetronome();
            yield break;
        }
#endif

        currentStep = TutorialStep.IntroDialogue;
        yield return PlayIntroDialogue();
        attackTurnRenderer.ClearAll();

        currentStep = TutorialStep.AttackDialogue;
        yield return PlayAttackDialogue();
        yield return RunAttackPractice();

        currentStep = TutorialStep.DefenseDialogue;
        yield return PlayDefenseDialogueWithAttackTransfer();

        yield return RunDefensePractice();

        currentStep = TutorialStep.RallyDialogue;
        yield return PlayDialogue(rallyGuideLines);

        yield return RunRallyPractice();

        if (pulseInterferenceOverlay != null && practiceSanity != null)
        {
            yield return RunSurpriseEventPractice();
            StopGuideMetronome();
            // The next tutorial stage has not been connected yet.
            yield break;
        }

        currentStep = TutorialStep.Complete;
        CompleteTutorial();

        yield return new WaitForSecondsRealtime(
            Mathf.Max(0f, completionPanelDelay));

        if (tutorialExitUI == null)
        {
            Debug.LogError(
                "TutorialManager: Tutorial Exit UI를 연결해주세요.", this);
            yield break;
        }

        // 이미 ESC로 열려 있어도 닫히지 않도록 Toggle 대신 Open을 호출한다.
        tutorialExitUI.Open();
    }

    private void InitializeTutorial()
    {
        Time.timeScale = 1f;
        currentStep = TutorialStep.None;

         if (hud != null && !hud.gameObject.activeSelf)
        {
            hud.gameObject.SetActive(true);
            Debug.LogWarning("TutorialManager: HUD 루트가 비활성화되어 있어 강제로 활성화함.");
        }
        RhythmClock.Instance?.SetBpm(tutorialBpm);

        SoundManager.Instance?.StopBgm();
        PrepareDirectHitSources();

        dialoguePlayer?.SetBpm(tutorialBpm);
        dialoguePlayer?.Hide();

        /*if (lobbyButtonRoot != null)
        {   
            //튜토리얼을 항상 나갈 수 있게 수정
            //lobbyButtonRoot.SetActive(false);
            lobbyButtonRoot.SetActive(true);
        }*/

        attackTurnRenderer.ClearAll();
        
        ClearBeatDemoNotes();

        nextDemoNoteId = demoFirstNoteId;

        hud?.SetupPlayerPerspective(GetPlayerId(playerSide));
        hud?.UpdateBpm(tutorialBpm);
        hud?.SetP1StatsVisible(false);
        hud?.SetP2StatsVisible(false);
        hud?.SetComboVisible(false);
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        hud?.ClearPanelMessages();
        HidePanelMessages();

        ResetTutorialSanity();
        SetSanityVisible(false);
        UpdateTutorialSanityHud();
        SetTutorialFrameVisible(true);

        gameCamera?.SetAttackView(playerSide);

        if (NetworkManager.Instance != null && NetworkManager.Instance.IsConnected)
        {
            Debug.LogWarning("TutorialManager: TutorialScene에 연결된 NetworkManager.Instance가 있음. 튜토리얼에서는 비활성화 권장.");
        }

        Debug.Log("TutorialManager: Initialized");
    }

    public void OnTapHigh()
    {
        HandleTap(NoteType.HIGH);
    }

    public void OnTapLow()
    {
        HandleTap(NoteType.LOW);
    }

    public void OnTapHigh(InputValue value)
    {
        if (value != null && !value.isPressed) return;
        HandleTap(NoteType.HIGH);
    }

    public void OnTapLow(InputValue value)
    {
        if (value != null && !value.isPressed) return;
        HandleTap(NoteType.LOW);
    }

    /// <summary>
    /// TutorialInputRouter 또는 UI 버튼에서 호출한다.
    /// 대사 단계에서는 F/J를 대사 넘기기로 사용하고,
    /// 연습 단계에서는 기존 공격/방어 입력으로 사용한다.
    /// </summary>
    public void HandleTap(NoteType noteType)
    {
        if (logInputRouting)
        {
            Debug.Log($"TutorialManager HandleTap / step:{currentStep}, note:{noteType}");
        }

        // 대사 단계에서는 F/J를 대사 넘기기로 쓰지 않는다.
        // 대사 넘기기는 Space 입력의 OnAdvanceDialogue()가 담당한다.
        if (IsDialogueStep(currentStep))
        {
            if (logInputRouting)
            {
                Debug.Log("TutorialManager: 대사 단계에서는 F/J 노트 입력을 무시함. 대사는 Space로 넘긴다.");
            }

            return;
        }

        switch (currentStep)
        {
            case TutorialStep.AttackPractice:
            case TutorialStep.RallyAttack:
                attackTurn.OnTap(noteType);
                break;

            case TutorialStep.SurpriseAttackPractice:
                practiceAttackHadInput = true;
                attackTurn.OnTap(noteType);
                break;

            case TutorialStep.DefensePractice:
            case TutorialStep.RallyDefense:
            case TutorialStep.SurpriseDefensePractice:
                defenseTurn.OnTap(noteType);
                break;

            default:
                Debug.Log($"TutorialManager: 현재 단계({currentStep})에서는 입력을 무시함.");
                break;
        }
    }

    /// <summary>
    /// Space 입력으로 튜토리얼 대사를 넘긴다.
    /// TutorialInputRouter에서 호출한다.
    /// </summary>
    public void OnAdvanceDialogue()
    {
        if (dialoguePlayer != null && dialoguePlayer.ConfirmPracticeChoice())
            return;

        RequestDialogueAdvance();
    }

    /// <summary>
    /// 현재 대사 단계에서 수동 넘기기를 요청한다.
    /// 공격 데모 반복 중이면 데모를 즉시 중단하고 다음 대사로 넘어가게 한다.
    /// </summary>
    private void RequestDialogueAdvance()
    {
        if (!IsDialogueStep(currentStep))
        {
            if (logInputRouting)
            {
                Debug.Log($"TutorialManager: 현재 단계({currentStep})에서는 대사 넘기기 입력을 무시함.");
            }

            return;
        }

        bool consumed = dialoguePlayer != null &&
            dialoguePlayer.RequestManualAdvance();

        if (consumed && attackDialogueDemoCoroutine != null)
        {
            attackDialogueDemoAdvanceRequested = true;
            StopAttackDialogueDemoCoroutine();
        }

        if (!consumed && logInputRouting)
        {
            Debug.Log("TutorialManager: 현재 대사는 아직 수동 넘기기 불가 상태.");
        }
    }

    /// <summary>
    /// 현재 단계가 대사 진행 단계인지 확인한다.
    /// 이 단계에서는 F/J 입력을 공격/방어 입력이 아니라 대사 넘기기로 사용한다.
    /// </summary>
    private bool IsDialogueStep(TutorialStep step)
    {
        return step == TutorialStep.IntroDialogue
            || step == TutorialStep.AttackDialogue
            || step == TutorialStep.DefenseDialogue
            || step == TutorialStep.RallyDialogue
            || step == TutorialStep.SurpriseDialogue;
    }

    /// <summary>
    /// 랜덤 메시지 말풍선이 보여야 하는 튜토리얼 연습 단계인지 확인한다.
    /// </summary>
    private bool IsPracticeStep(TutorialStep step)
    {
        return step == TutorialStep.AttackPractice
            || step == TutorialStep.DefensePractice
            || step == TutorialStep.RallyAttack
            || step == TutorialStep.RallyDefense
            || step == TutorialStep.SurpriseAttackPractice
            || step == TutorialStep.SurpriseDefensePractice;
    }

    /// <summary>
    /// 튜토리얼 대사/설명 구간에서는 랜덤 메시지 말풍선을 숨긴다.
    /// </summary>
    private void HidePanelMessages()
    {
        hud?.SetPanelMessagesVisible(false);
    }

    private void SetTutorialFrameVisible(bool visible)
    {
        if (tutorialFrameImage != null)
        {
            tutorialFrameImage.SetActive(visible);
        }
    }

    /// <summary>
    /// 공격/방어/랠리 연습 구간에서는 랜덤 메시지 말풍선을 표시한다.
    /// </summary>
    private void ShowPanelMessagesForPractice()
    {
        hud?.SetPanelMessagesVisible(true);
    }

    /// <summary>
    /// 특정 튜토리얼 단계가 연습 단계일 때만 말풍선을 표시한다.
    /// </summary>
    private void ShowPanelMessagesIfPracticeStep(TutorialStep step)
    {
        if (!IsPracticeStep(step))
        {
            return;
        }

        ShowPanelMessagesForPractice();
    }

    private IEnumerator RunAttackPractice()
    {
        if (logTurnFlow)
        {
            Debug.Log("TutorialManager: AttackPractice 시작");
        }

        SetTutorialFrameVisible(false);
        ShowPanelMessagesForPractice();

        ShowPracticeStartMessage(attackPracticeStartMessage);

        bool success = false;
        bool feedbackVisible = false;

        double intervalSeconds = GetGuideMetronomeIntervalSeconds();
        double nextAttackStartDspTime = GetCurrentOrNextGuideBoundaryDspTime(AudioSettings.dspTime);

        while (!success)
        {
            TutorialPatternData pattern = patternProvider.GetAttackPracticePattern();

            // 예약 시간이 너무 많이 지나갔으면 다음 4박 경계로 보정.
            while (nextAttackStartDspTime < AudioSettings.dspTime - guideBoundaryLateGraceSeconds)
            {
                nextAttackStartDspTime += intervalSeconds;
            }

            // 첫 공격 연습도 4박 경계선 기준으로 시작.
            // 단, 경계선을 아주 살짝 지난 경우는 바로 시작해서 긴 공백을 막는다.
            yield return WaitUntilDspTime(nextAttackStartDspTime);

            yield return RunPlayerAttackTurn(
                pattern.message,
                pattern.NoteCount,
                TutorialStep.AttackPractice,
                nextAttackStartDspTime
            );

            success = lastAttackNotes.Count > 0;

            if (!success)
            {
                if (!feedbackVisible)
                {
                    dialoguePlayer?.Show("<b><color=#FF66BF>F</color></b> / <b><color=#59FF73>J</color></b> 키를 눌러 공격을 보내자모!");
                    feedbackVisible = true;
                }

                // 실패해도 피드백을 숨기지 않고, 다음 4박 경계에서 바로 재시도.
                nextAttackStartDspTime += intervalSeconds;
                continue;
            }
        }

        if (feedbackVisible)
        {
            dialoguePlayer?.Hide();
        }

        // 여기서 바로 방어 설명 단계로 넘어간다.
        // lastAttackNotes는 다음 PlayDefenseDialogueWithAttackTransfer에서 사용해야 하므로 지우지 않는다.
    }

    private IEnumerator RunDefensePractice()
    {
        if (logTurnFlow)
        {
            Debug.Log("TutorialManager: DefensePractice 시작");
        }

        SetTutorialFrameVisible(false);
        ShowPanelMessagesForPractice();

        ShowPracticeStartMessage(defensePracticeStartMessage);

        double fourBeatSeconds = GetGuideMetronomeIntervalSeconds();

        // 방어연습 1회 = 상대 공격 4박 + 내 방어 4박 = 8박
        double practiceSlotSeconds = fourBeatSeconds * 2.0;

        double nextPracticeStartDspTime =
            GetCurrentOrNextGuideBoundaryDspTime(AudioSettings.dspTime);

        for (int i = 0; i < 3; i++)
        {
            while (nextPracticeStartDspTime < AudioSettings.dspTime - guideBoundaryLateGraceSeconds)
            {
                nextPracticeStartDspTime += practiceSlotSeconds;
            }

            yield return WaitUntilDspTime(nextPracticeStartDspTime);

            TutorialDefensePattern pattern = GetDefensePracticePattern(i);

            yield return RunOpponentDemoAttackThenDefense(
                pattern,
                TutorialStep.DefensePractice,
                forcedAttackStartDspTime: nextPracticeStartDspTime,
                useDefenseViewDelay: false
            );

            bool isLastPractice = i == 2;

            if (!isLastPractice)
            {
                // 추가 대기 없이 다음 턴 위에 자연스럽게 겹쳐서 표시
                ShowDefensePracticeReaction(i);
            }

            nextPracticeStartDspTime += practiceSlotSeconds;
        }

        currentStep = TutorialStep.None;
    }

    private IEnumerator RunRallyPractice()
    {
        if (logTurnFlow)
        {
            Debug.Log("TutorialManager: RallyPractice 시작");
        }

        SetTutorialFrameVisible(false);
        ShowPanelMessagesForPractice();

        ShowPracticeStartMessage(rallyPracticeStartMessage);

        ResetTutorialSanity();
        SetSanityVisible(true);
        UpdateTutorialSanityHud();

        double fourBeatSeconds = GetGuideMetronomeIntervalSeconds();
        double nextTurnStartDspTime = GetCurrentOrNextGuideBoundaryDspTime(AudioSettings.dspTime);

        // 랠리 설명이 방금 끝난 직후라면 바로 현재 4박 경계로 붙이고,
        // 너무 늦었으면 다음 4박 경계로 보정.
        while (nextTurnStartDspTime < AudioSettings.dspTime - guideBoundaryLateGraceSeconds)
        {
            nextTurnStartDspTime += fourBeatSeconds;
        }

        yield return WaitUntilDspTime(nextTurnStartDspTime);

        for (int turn = 0; turn < rallyTurnCount; turn++)
        {
            bool isPlayerAttack = turn % 2 == 0;

            if (isPlayerAttack)
            {
                TutorialPatternData pattern = patternProvider.GetRallyPlayerPattern(turn);

                if (pattern == null || pattern.NoteCount <= 0)
                {
                    Debug.LogError($"TutorialManager: RallyPlayerPattern이 비어 있음. turn:{turn}");
                    yield break;
                }

                yield return RunPlayerAttackTurn(
                    pattern.message,
                    pattern.NoteCount,
                    TutorialStep.RallyAttack,
                    nextTurnStartDspTime
                );

                yield return RunDefenseTurnForExistingNotes(
                    attackerSide: playerSide,
                    isAiDefense: true,
                    inputStep: TutorialStep.None,
                    useViewTransitionDelay: false
                );

                //ApplyTutorialRallySanityLoss(GetOpponentSide(playerSide));
            }
            else
            {
                TutorialPatternData pattern = patternProvider.GetRallyOpponentPattern(turn);

                if (pattern == null || pattern.NoteCount <= 0)
                {
                    Debug.LogError($"TutorialManager: RallyOpponentPattern이 비어 있음. turn:{turn}");
                    yield break;
                }

                yield return RunOpponentDemoAttackThenDefense(
                    pattern,
                    TutorialStep.RallyDefense,
                    forcedAttackStartDspTime: nextTurnStartDspTime,
                    useDefenseViewDelay: false
                );

                if (latestDefenseResultAvailable && latestDefenseMissCount > 0)
                {
                    ApplyTutorialRallySanityLoss(playerSide);
                }
            }

            attackTurnRenderer.ClearAll();
            hud?.ClearAttackProgress();
            hud?.ClearJudgments();
            // 패널 메시지는 방어 종료 직후 표시되므로 여기서 지우지 않는다.
            // 각 턴 시작 시 RunPlayerAttackTurn / RunOpponentDemoAttackThenDefense 안에서 ClearPanelMessages()를 호출한다.

            // 랠리 1턴 = 공격 4박 + 방어 4박 = 8박
            nextTurnStartDspTime += fourBeatSeconds * 2.0;

            // 기존 betweenTurnDelay는 쓰지 않음.
            // 다음 턴 시작 시점이 이미 8박 단위로 정해져 있기 때문.
            while (nextTurnStartDspTime < AudioSettings.dspTime - guideBoundaryLateGraceSeconds)
            {
                nextTurnStartDspTime += fourBeatSeconds * 2.0;
            }

            yield return WaitUntilDspTime(nextTurnStartDspTime);
        }
    }

    /// <summary>
    /// 기존 AttackTurn.StartLocalPlayerAttack을 사용해 플레이어 공격 턴을 재생한다.
    /// AttackTurn 내부에서 AttackTurnRenderer.BeginAttackVisual과 SpawnAttackNote가 호출된다.
    /// </summary>
    private IEnumerator RunPlayerAttackTurn(
    string message,
    int targetTapCount,
    TutorialStep inputStep,
    double? forcedStartDspTime = null,
    Action onAttackStarted = null
    )
    {
        currentStep = inputStep;
        currentHudAttackerSide = playerSide;
        PrepareAttackWaitState();
        ShowPanelMessagesIfPracticeStep(inputStep);

        // 공격 설명에서 보여준 F/J 데모 노트를 실제 공격 턴 시작 직전에 같이 제거한다.
        ClearBeatDemoNotes();

        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        gameCamera?.SetAttackView(playerSide);
        hud?.SetTurnOwner(GetPlayerId(playerSide));

        double startDspTime = forcedStartDspTime
        ?? AudioSettings.dspTime + Mathf.Max(0f, attackStartDelay);
        if (logTurnFlow)
        {
            Debug.Log($"TutorialManager: StartLocalPlayerAttack / side:{playerSide}, target:{targetTapCount}, start:{startDspTime:0.000}");
        }

        attackTurn.StartLocalPlayerAttack(playerSide, targetTapCount, message, startDspTime);
        onAttackStarted?.Invoke();

        yield return WaitAttackEnd();

        currentStep = TutorialStep.None;
    }

    /// <summary>
    /// 기존 AttackTurn.StartOpponentAttackDemo를 사용해 상대 데모 공격을 재생하고,
    /// 이어서 방어 턴을 시작한다.
    /// </summary>
    private IEnumerator RunOpponentDemoAttackThenDefense(
        TutorialDefensePattern pattern,
        TutorialStep defenseInputStep,
        double? forcedAttackStartDspTime = null,
        bool useDefenseViewDelay = true
    )
    {
        AttackSide attackerSide = GetOpponentSide(playerSide);

        currentStep = TutorialStep.None;
        currentHudAttackerSide = attackerSide;
        showCurrentDefenseKeyHints = pattern.showKeyHints;
        ShowPanelMessagesIfPracticeStep(defenseInputStep);

        PrepareAttackWaitState();

        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        gameCamera?.SetAttackView(attackerSide);
        hud?.SetTurnOwner(GetPlayerId(attackerSide));

        double attackStartDspTime = forcedAttackStartDspTime
            ?? AudioSettings.dspTime;

        attackTurn.StartOpponentAttackDemo(
            pattern.message,
            pattern.notes,
            pattern.gridSteps,
            attackStartDspTime
        );

        yield return WaitAttackEnd();

        showCurrentDefenseKeyHints = false;

        if (lastAttackNotes.Count == 0)
        {
            Debug.LogWarning("TutorialManager: 상대 데모 공격에서 생성된 노트가 없음.");
            yield break;
        }

        yield return RunDefenseTurnForExistingNotes(
            attackerSide,
            isAiDefense: false,
            inputStep: defenseInputStep,
            useViewTransitionDelay: useDefenseViewDelay
        );
    }

    /// <summary>
    /// 이미 AttackTurn이 생성한 노트를 기존 DefenseTurn.Begin으로 넘겨 방어 턴을 재생한다.
    /// TutorialManager가 직접 노트 이동/스폰을 하지 않는다.
    /// 
    /// inputStep이 None이면 현재 튜토리얼 단계를 바꾸지 않는다.
    /// 예: 방어 설명 대사 중 AI 방어 연출을 동시에 재생할 때,
    /// currentStep이 DefenseDialogue로 유지되어야 F/J 대사 넘기기가 가능하다.
    /// 
    /// forcedDefenseStartDspTime이 있으면 해당 DSP 시각을 방어 시작 시각으로 사용한다.
    /// 방어 설명 데모처럼 "지금 보여주는 연출"은 과거 공격 시작 시간이 아니라
    /// 현재 대사 타이밍 기준으로 방어 시작 시간을 다시 잡아야 한다.
    /// </summary>
    private IEnumerator RunDefenseTurnForExistingNotes(
        AttackSide attackerSide,
        bool isAiDefense,
        TutorialStep inputStep,
        bool useViewTransitionDelay = true,
        double? forcedDefenseStartDspTime = null
    )
    {
        if (lastAttackNotes.Count == 0)
        {
            yield break;
        }

        bool shouldControlInputStep = inputStep != TutorialStep.None;

        if (shouldControlInputStep)
        {
            currentStep = inputStep;
            ShowPanelMessagesIfPracticeStep(inputStep);
        }

        currentDefenseAttackerSide = attackerSide;
        currentDefenseJudgmentIndex = 0;
        showDefenseJudgmentUi = true;
        currentDefenseIsAiDefense = isAiDefense;
        defenseEnded = false;

        if (!isAiDefense)
        {
            latestDefenseResultAvailable = false;
            latestDefenseTotalCount = 0;
            latestDefenseMissCount = 0;
        }

        gameCamera?.SetDefenseView(attackerSide);
        hud?.SetTurnOwner(GetPlayerId(GetOpponentSide(attackerSide)));

        if (useViewTransitionDelay && viewTransitionDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(viewTransitionDelay);
        }

        float judgeLineX = attackTurnRenderer.GetJudgeLineX(attackerSide);
        float attackStartX = attackTurnRenderer.GetStartX(attackerSide);
        float attackEndX = attackTurnRenderer.GetEndX(attackerSide);

        GetDefenseLabel(attackerSide)?.SetWorldX(judgeLineX);

        double remoteAttackStartForDefense =
            forcedDefenseStartDspTime.HasValue
                ? forcedDefenseStartDspTime.Value - lastAttackDuration
                : lastAttackStartDspTime;

        if (logTurnFlow)
        {
            Debug.Log(
                $"TutorialManager: Defense Begin / " +
                $"attacker:{attackerSide}, notes:{lastAttackNotes.Count}, " +
                $"ai:{isAiDefense}, duration:{lastAttackDuration:0.000}, " +
                $"attackStartForDefense:{remoteAttackStartForDefense:0.000}, " +
                $"forcedDefenseStart:{forcedDefenseStartDspTime?.ToString("0.000") ?? "none"}"
            );
        }

        defenseTurn.Begin(
            lastAttackNotes,
            judgeLineX,
            attackStartX,
            attackEndX,
            lastAttackDuration,
            isAiDefense: isAiDefense,
            networkManager: null,
            remoteAttackStartDspTime: remoteAttackStartForDefense
        );

        float timeout = Mathf.Max(2f, (float)lastAttackDuration + 5f);
        float elapsed = 0f;

        while (!defenseEnded && elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!defenseEnded)
        {
            Debug.LogWarning("TutorialManager: DefenseTurn 종료 이벤트를 받지 못해 timeout으로 진행.");
        }

        showDefenseJudgmentUi = false;

        if (shouldControlInputStep)
        {
            currentStep = TutorialStep.None;
        }
    }

    private void PrepareAttackWaitState()
    {
        attackEnded = false;
        lastAttackNotes.Clear();
        lastAttackStartDspTime = 0.0;
        lastAttackDuration = 0.0;
    }

    private IEnumerator WaitAttackEnd()
    {
        float timeout = 10f;
        float elapsed = 0f;

        while (!attackEnded && elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!attackEnded)
        {
            Debug.LogWarning("TutorialManager: AttackTurn 종료 이벤트를 받지 못해 timeout으로 진행.");
        }
    }

    /// <summary>
    /// 공격 데모가 끝나거나, Space로 대사 넘기기 요청이 들어올 때까지 기다린다.
    /// 반복 데모 중 Space를 누르면 즉시 빠져나와 데모를 중단할 수 있게 한다.
    /// /// </summary>
    private IEnumerator WaitAttackDemoEndOrAdvance()
    {
        float timeout = 10f;
        float elapsed = 0f;

        while (!attackEnded && !attackDialogueDemoAdvanceRequested && elapsed < timeout)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!attackEnded && !attackDialogueDemoAdvanceRequested)
        {
            Debug.LogWarning("TutorialManager: 공격 설명 데모 종료 이벤트를 받지 못해 timeout으로 진행.");
        }
    }

    private void HandleAttackEnded(AttackResult result)
    {
        attackEnded = true;
        lastAttackNotes.Clear();

        if (result.Notes != null)
        {
            foreach (NoteData note in result.Notes)
            {
                lastAttackNotes.Add(note);
            }
        }

        lastAttackStartDspTime = attackTurn.AttackStartDspTime;
        lastAttackDuration = attackTurn.AttackDuration;
        latestAttackResult = result;

    }

    private void HandleDefenseEnded(DefenseResult result)
    {
        defenseEnded = true;

        if (!string.IsNullOrEmpty(currentAttackMessage))
        {
            string decoded = BuildDecodedMessage(currentAttackMessage, result.Judgments);
            hud?.ShowInDefenderPanel(decoded, currentDefenseAttackerSide);
        }

        if (!currentDefenseIsAiDefense)
        {
            latestDefenseResultAvailable = true;
            latestDefenseMissCount = result.MissCount;
            latestDefenseTotalCount = result.Judgments == null ? 0 : result.Judgments.Length;

        }

    }

    private void HandleAttackMessageSelected(string message, int targetCount)
    {
        currentAttackMessage = message;
        hud?.UpdateAttackProgress(0, targetCount);
    }

    private void HandleAttackProgressChanged(int currentCount, int targetCount)
    {
        hud?.UpdateAttackProgress(currentCount, targetCount);
    }

    private void HandleJudgment(Judgment judgment)
    {
        if (!showDefenseJudgmentUi || (ghostPracticeTurnActive && judgment == Judgment.SKIPPED))
        {
            return;
        }

        int noteIndex = ghostPracticeTurnActive
            ? defenseTurn.LastJudgedOriginalIndex
            : currentDefenseJudgmentIndex;
        hud?.ShowJudgment(judgment, currentDefenseAttackerSide);
        GetDefenseLabel(currentDefenseAttackerSide)?.ShowJudgment(judgment);

        // AI 방어는 DefenseTurn이 OnDefenseInputResolved를 발행하지 않으므로 SFX를 직접 재생한다.
        if (currentDefenseIsAiDefense)
            PlayAiDefenseSfx(judgment, noteIndex);

        if (judgment != Judgment.MISS)
        {
            hud?.SetStarSuccess(noteIndex);
        }

        currentDefenseJudgmentIndex++;
    }

    private void PlayAiDefenseSfx(Judgment judgment, int noteIndex)
    {
        if (judgment == Judgment.MISS)
        {
            if (playMissSfx && SoundManager.Instance != null)
            {
                SoundManager.Instance.PlaySfx(SfxId.Miss);
            }

            return;
        }

        if (!playHitSfx)
        {
            return;
        }

        NoteType noteType = noteIndex < lastAttackNotes.Count
            ? lastAttackNotes[noteIndex].noteType
            : NoteType.HIGH;

        PlayTutorialHitSfx(noteType);
    }

    private string BuildDecodedMessage(string attackMsg, Judgment[] judgments)
    {
        char[] chars = attackMsg.ToCharArray();
        bool allSuccess = true;
        int limit = Mathf.Min(chars.Length, judgments?.Length ?? 0);
        for (int i = 0; i < limit; i++)
        {
            if (judgments[i] == Judgment.MISS) { chars[i] = RandomMessageProvider.RandomNoteChar(); allSuccess = false; }
        }
        for (int i = limit; i < chars.Length; i++)
            chars[i] = RandomMessageProvider.RandomNoteChar();
        return new string(chars) + (allSuccess ? "!" : "?");
    }

    private JudgmentLabel GetDefenseLabel(AttackSide attackerSide)
        => attackerSide == AttackSide.P1 ? p2DefenseJudgmentLabel : p1DefenseJudgmentLabel;

    private IEnumerator PlayDialogue(TutorialGuideLineData[] lines)
    {
        if (dialoguePlayer == null)
        {
            yield break;
        }
    
        SetTutorialFrameVisible(true);
        HidePanelMessages();

        double startDspTime = GetCurrentOrNextGuideBoundaryDspTime(AudioSettings.dspTime);

        yield return dialoguePlayer.PlayLines(
            lines,
            guideBeatsPerLine,
            hideWhenFinished: true,
            onLineStarted: null,
            forcedStartDspTime: startDspTime
        );
    }

    private IEnumerator PlayDialogue(TutorialGuideLineData[] lines, double forcedStartDspTime)
    {
        if (dialoguePlayer == null)
        {
            yield break;
        }

        SetTutorialFrameVisible(true);
        HidePanelMessages();

        yield return dialoguePlayer.PlayLines(
            lines,
            guideBeatsPerLine,
            hideWhenFinished: true,
            onLineStarted: null,
            forcedStartDspTime: forcedStartDspTime
        );
    }

    /// <summary>
    /// 인트로 설명 대사를 재생한다.
    /// TutorialGuideLineData에 설정된 줄에서 별 UI와 별 글로우를 함께 표시한다.
    /// </summary>
    private IEnumerator PlayIntroDialogue()
    {
        if (dialoguePlayer == null)
        {
            yield break;
        }

        SetTutorialFrameVisible(true);
        HidePanelMessages();

        double startDspTime = GetCurrentOrNextGuideBoundaryDspTime(AudioSettings.dspTime);

        yield return dialoguePlayer.PlayLines(
            introGuideLines,
            guideBeatsPerLine,
            hideWhenFinished: true,
            onLineStarted: HandleIntroGuideLineStarted,
            forcedStartDspTime: startDspTime
        );

        hud?.ClearAttackProgress();
        //dialoguePlayer.ClearLineVisualCues();
    }

    /// <summary>
    /// 공격턴 설명 대사를 재생한다.
    /// 인트로 설명 직후 불필요한 공백을 줄이기 위해
    /// 공격 설명은 4박 경계를 기다리지 않고 즉시 시작한다.
    /// 
    /// 실제 공격 연습 시작은 RunAttackPractice()에서
    /// 별도로 4박 경계에 맞추므로 여기서는 박자 정렬을 하지 않는다.
    /// </summary>
    private IEnumerator PlayAttackDialogue()
    {
        if (dialoguePlayer == null)
        {
            yield break;
        }

        SetTutorialFrameVisible(true);
        HidePanelMessages();

        if (attackBeatDemoCoroutine != null)
        {
            StopCoroutine(attackBeatDemoCoroutine);
            attackBeatDemoCoroutine = null;
        }

        StopAttackDialogueDemoCoroutine();

        ClearBeatDemoNotes();

        double startDspTime = AudioSettings.dspTime;

        yield return dialoguePlayer.PlayLines(
            attackGuideLines,
            guideBeatsPerLine,
            hideWhenFinished: true,
            onLineStarted: HandleAttackGuideLineStarted,
            forcedStartDspTime: startDspTime
        );

        if (attackDialogueDemoCoroutine != null)
        {
            yield return attackDialogueDemoCoroutine;
        }

        if (attackBeatDemoCoroutine != null)
        {
            StopCoroutine(attackBeatDemoCoroutine);
            attackBeatDemoCoroutine = null;
        }
    }


    /// <summary>
    /// 공격 설명용 노트 예시를 월드 노트가 아니라 UI 이미지로 표시한다.
    /// positionRatio는 기존 호출부 호환용으로만 유지한다.
    /// </summary>
    private void SpawnBeatDemoNote(NoteType noteType, float positionRatio)
    {
        if (noteType == NoteType.HIGH)
        {
            if (highNoteExampleView == null)
            {
                Debug.LogWarning("TutorialManager: highNoteExampleView가 연결되지 않음.");
                return;
            }

            highNoteExampleView.ShowNote();
        }
        else
        {
            if (lowNoteExampleView == null)
            {
                Debug.LogWarning("TutorialManager: lowNoteExampleView가 연결되지 않음.");
                return;
            }

            lowNoteExampleView.ShowNote();
        }

    }

    /// <summary>
    /// 공격 설명용 UI 노트 예시를 숨긴다.
    /// </summary>
    private void ClearBeatDemoNotes()
    {
        highNoteExampleView?.Hide();
        lowNoteExampleView?.Hide();
    }

    /// <summary>
    /// 공격 설명용 UI 노트 예시의 Glow를 동시에 켠다.
    /// High/Low가 같은 시간 기준으로 반짝이도록 startTime을 공유한다.
    /// </summary>
    private void ShowBeatDemoGlow(bool high, bool low)
    {
        float startTime = Time.unscaledTime;

        if (high)
        {
            highNoteExampleView?.ShowGlowSynced(startTime);
        }

        if (low)
        {
            lowNoteExampleView?.ShowGlowSynced(startTime);
        }
    }

    /// <summary>
    /// 공격 설명용 F/J 데모 코루틴을 중지한다.
    /// 아직 J가 생성되기 전이라면, 뒤늦게 J가 생성되는 것을 막는다.
    /// </summary>
    private void StopAttackBeatDemoCoroutine()
    {
        if (attackBeatDemoCoroutine == null)
        {
            return;
        }

        StopCoroutine(attackBeatDemoCoroutine);
        attackBeatDemoCoroutine = null;
    }

    /// <summary>
    /// 공격 설명 중 실행되는 실제 공격턴 데모 코루틴을 중지한다.
    /// F/J로 다음 대사로 넘어가거나 씬이 꺼질 때 데모 잔여물을 정리한다.
    /// </summary>
    private void StopAttackDialogueDemoCoroutine()
    {
        if (attackDialogueDemoCoroutine == null)
        {
            return;
        }

        attackDialogueDemoAdvanceRequested = true;

        StopCoroutine(attackDialogueDemoCoroutine);
        attackDialogueDemoCoroutine = null;

        attackTurn?.CancelAttack();
        attackTurnRenderer?.ClearAll();

        hud?.ClearAttackProgress();
        hud?.ClearJudgments();

        dialoguePlayer?.EndExternalManualAdvanceLock();
    }

    /// <summary>
    /// 방어 설명 중 실행되는 AI 방어 데모 코루틴을 중지한다.
    /// 씬 이동/비활성화 시 수동 넘기기 잠금이 남지 않도록 함께 해제한다.
    /// </summary>
    private void StopDefenseDialogueDemoCoroutine()
    {
        if (defenseDialogueDemoCoroutine == null)
        {
            return;
        }

        StopCoroutine(defenseDialogueDemoCoroutine);
        defenseDialogueDemoCoroutine = null;

        dialoguePlayer?.EndExternalManualAdvanceLock();
    }

    /// <summary>
    /// 비트 소개용 노트 위에 F/J 키 힌트를 표시한다.
    /// </summary>
    private void ShowBeatDemoKeyHint(NoteData note)
    {
        if (note == null)
        {
            return;
        }

        if (NoteRenderer.Instance == null)
        {
            return;
        }

        string key = note.noteType == NoteType.HIGH ? "F" : "J";

        Color color = GetTutorialKeyHintColor(note.noteType);
        NoteRenderer.Instance.ShowKeyHint(note.noteId, key, color);
    }

    /// <summary>
    /// 튜토리얼 현재 BPM 기준 1박 길이를 반환한다.
    /// </summary>
    private float GetTutorialBeatSeconds()
    {
        if (RhythmClock.Instance != null)
        {
            return (float)RhythmClock.Instance.GetBeatDuration();
        }

        return 60f / Mathf.Max(1f, tutorialBpm);
    }
    private void ResetTutorialSanity()
    {
        tutorialP1Sanity = tutorialMaxSanity;
        tutorialP2Sanity = tutorialMaxSanity;
    }

    private void SetSanityVisible(bool visible)
    {
        if (mySanityUiRoot != null)
        {
            mySanityUiRoot.SetActive(visible);
        }

        if (opponentSanityUiRoot != null)
        {
            opponentSanityUiRoot.SetActive(visible);
        }
    }

    private void UpdateTutorialSanityHud()
    {
        hud?.UpdateSanity(tutorialP1Sanity, tutorialP2Sanity, tutorialMaxSanity);
    }

    private void ApplyTutorialRallySanityLoss(AttackSide damagedSide)
    {
        if (damagedSide == AttackSide.P1)
        {
            tutorialP1Sanity = Mathf.Max(tutorialMinimumSanity, tutorialP1Sanity - rallySanityLossPerTurn);
        }
        else
        {
            tutorialP2Sanity = Mathf.Max(tutorialMinimumSanity, tutorialP2Sanity - rallySanityLossPerTurn);
        }

        UpdateTutorialSanityHud();
    }

    private int GetPlayerId(AttackSide side)
    {
        return side == AttackSide.P1 ? 1 : 2;
    }

    private AttackSide GetOpponentSide(AttackSide side)
    {
        return side == AttackSide.P1 ? AttackSide.P2 : AttackSide.P1;
    }

    private void CompleteTutorial()
    {
        currentStep = TutorialStep.Complete;

        StopGuideMetronome();

        dialoguePlayer?.Show("튜토리얼 완료다모! 수고했다모!");

        PlayerPrefs.SetInt(TutorialCompletedKey, 1);
        PlayerPrefs.Save();

        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        hud?.ClearPanelMessages();
        HidePanelMessages();

        // 이미 창이 열려 있다면 문구와 동작을 완료 상태에 맞춘다.
        // 이 호출 자체가 창을 열지는 않는다.
        tutorialExitUI?.RefreshButtons();

        Debug.Log("TutorialManager: Complete");
    }

    private bool ValidateReferences()
    {
        bool valid = true;

        if (playerSide != AttackSide.P1)
        {
            Debug.LogWarning("TutorialManager: 현재 AttackTurn.StartOpponentAttackDemo가 P2 기준이라 Player Side는 P1 권장.");
        }

        if (attackTurn == null)
        {
            Debug.LogError("TutorialManager: attackTurn 연결 필요.");
            valid = false;
        }

        if (defenseTurn == null)
        {
            Debug.LogError("TutorialManager: defenseTurn 연결 필요.");
            valid = false;
        }

        if (attackTurnRenderer == null)
        {
            Debug.LogError("TutorialManager: attackTurnRenderer 연결 필요.");
            valid = false;
        }

        if (gameCamera == null)
        {
            Debug.LogError("TutorialManager: gameCamera 연결 필요.");
            valid = false;
        }

        if (hud == null)
        {
            Debug.LogError("TutorialManager: hud 연결 필요.");
            valid = false;
        }

        if (dialoguePlayer == null)
        {
            Debug.LogError("TutorialManager: dialoguePlayer 연결 필요.");
            valid = false;
        }

        if (patternProvider == null)
        {
            Debug.LogError("TutorialManager: patternProvider 연결 필요.");
            valid = false;
        }

        return valid;
    }

    /// <summary>
    /// 방어 연습 결과에 따라 튜토리얼 반응 문장을 표시한다.
    /// 턴 진행을 멈추지 않는다.
    /// </summary>
    private void ShowDefensePracticeReaction(int practiceIndex)
    {
        if (dialoguePlayer == null)
        {
            return;
        }

        string reaction = GetDefensePracticeReaction(practiceIndex);

        dialoguePlayer.ShowReactionForBeats(
            reaction,
            defenseReactionBeats
        );
    }

    /// <summary>
    /// 방어 연습용 패턴을 반환한다.
    /// 방어 연습에서는 노트 위 F/J 키 힌트를 표시하지 않는다.
    /// </summary>
    private TutorialDefensePattern GetDefensePracticePattern(int index)
    {
        switch (index)
        {
            case 0:
                return new TutorialDefensePattern(
                    "응",
                    new[] { NoteType.HIGH },
                    showKeyHints: false,
                    gridSteps: new[] { 4 }
                );

            case 1:
                return new TutorialDefensePattern(
                    "나",
                    new[] { NoteType.LOW },
                    showKeyHints: false,
                    gridSteps: new[] { 4 }
                );

            default:
                return new TutorialDefensePattern(
                    "반가워",
                    new[] { NoteType.LOW, NoteType.LOW, NoteType.HIGH },
                    showKeyHints: false,
                    gridSteps: new[] { 2, 3, 5 }
                );
        }
    }

    /// <summary>
    /// 최근 방어 결과를 기준으로 피드백 문장을 만든다.
    /// </summary>
    private string GetDefensePracticeReaction(int practiceIndex)
    {
        if (!latestDefenseResultAvailable)
        {
            return "결과를 확인하지 못했지만, 다음 연습으로 넘어가보겠다모.";
        }

        if (latestDefenseTotalCount <= 0)
        {
            return "아직 받아칠 비트가 없었다모. 다음 신호를 다시 확인해보자모.";
        }

        if (latestDefenseMissCount == 0)
        {
            switch (practiceIndex)
            {
                case 0:
                    return "첫 신호를 정확히 받아쳤다모!";
                case 1:
                    return "이대로 한 번 더!";
                default:
                    return "아주 좋다모!";
            }
        }

        if (latestDefenseMissCount < latestDefenseTotalCount)
        {
            return "괜찮다모. 다음번엔 완벽히 받아칠 수 있을 거다모.";
        }

        switch (practiceIndex)
        {
            case 0:
                return "괜찮다모. 지금은 타이밍을 익히는 단계다모!";
            case 1:
                return "<b><color=#FF66BF>고주파는</color></b>는 <b><color=#FF66BF>F</color></b>, <b><color=#59FF73>저주파</color></b>는 <b><color=#59FF73>J</color></b>를 기억해모!";
            default:
                return "연습은 실전에서도 이어진다모!";
        }
    }

    private void HandleTutorialAttackNoteCreated(NoteData note)
    {
        PlayTutorialHitSfx(note.noteType);

        if (NoteRenderer.Instance == null)
            return;

        if (!showCurrentDefenseKeyHints)
        {
            NoteRenderer.Instance.HideKeyHint(note.noteId);
            return;
        }

        string key = note.noteType == NoteType.HIGH ? "F" : "J";
        Color color = GetTutorialKeyHintColor(note.noteType);

        NoteRenderer.Instance.ShowKeyHint(note.noteId, key, color);
    }

    private Color GetTutorialKeyHintColor(NoteType noteType)
    {
        return noteType == NoteType.HIGH
            ? highKeyHintColor
            : lowKeyHintColor;
    }
    
    /// <summary>
    /// 일반 튜토리얼 패턴을 상대 데모 공격으로 실행한다.
    /// 랠리 단계에서는 키 힌트를 표시하지 않는다.
    /// </summary>
    private IEnumerator RunOpponentDemoAttackThenDefense(
    TutorialPatternData pattern,
    TutorialStep defenseInputStep,
    double? forcedAttackStartDspTime = null,
    bool useDefenseViewDelay = false
    )
    {
        if (pattern == null || pattern.NoteCount <= 0)
        {
            Debug.LogWarning("TutorialManager: 비어 있는 상대 데모 패턴.");
            yield break;
        }

        TutorialDefensePattern defensePattern = new TutorialDefensePattern(
            pattern.message,
            pattern.notes,
            showKeyHints: false,
            gridSteps: pattern.gridSteps
        );

        yield return RunOpponentDemoAttackThenDefense(
            defensePattern,
            defenseInputStep,
            forcedAttackStartDspTime,
            useDefenseViewDelay
        );
    }

    /// <summary>
    /// 튜토리얼 전용 BGM을 지정한 DSP 시각에 예약 재생한다.
    /// SoundManager를 거치지 않고 TutorialManager의 AudioSource만 사용한다.
    /// </summary>
    private void StartTutorialBgm(double startDspTime)
    {
        StopTutorialBgm();

        if (!playTutorialBgmOnStart)
        {
            return;
        }

        if (tutorialBgmClip == null)
        {
            Debug.LogWarning("TutorialManager: tutorialBgmClip이 없어 튜토리얼 BGM을 재생하지 않음.");
            return;
        }

        if (tutorialBgmClip.loadState != AudioDataLoadState.Loaded)
        {
            Debug.LogWarning($"TutorialManager: BGM audio data unavailable ({tutorialBgmClip.loadState}).");
            return;
        }

        if (tutorialBgmSource == null)
        {
            GameObject sourceObject = new GameObject("TutorialBgmSource");
            sourceObject.transform.SetParent(transform);

            tutorialBgmSource = sourceObject.AddComponent<AudioSource>();
        }

        tutorialBgmSource.playOnAwake = false;
        tutorialBgmSource.loop = loopTutorialBgm;
        tutorialBgmSource.clip = tutorialBgmClip;
        tutorialBgmSource.volume = tutorialBgmVolume;
        tutorialBgmSource.pitch = 1f;
        tutorialBgmSource.panStereo = 0f;
        tutorialBgmSource.spatialBlend = 0f;
        tutorialBgmSource.outputAudioMixerGroup = null;

        ApplyTutorialSoundVolumes();
        tutorialBgmSource.PlayScheduled(startDspTime);

        Debug.Log(
            $"TutorialManager: 튜토리얼 BGM 예약 재생 / " +
            $"clip:{tutorialBgmClip.name}, start:{startDspTime:0.000}, loop:{loopTutorialBgm}"
        );
    }

    private void StopTutorialBgm()
    {
        if (tutorialBgmSource == null)
        {
            return;
        }

        tutorialBgmSource.Stop();
        tutorialBgmSource.clip = null;
    }

    /// <summary>
    /// 방어 입력 결과에 따라 타격음을 재생한다.
    /// AI 자동 방어는 DefenseTurn 쪽에서 이 이벤트를 발행하지 않으므로 중복 재생되지 않는다.
    /// </summary>
    private void HandleDefenseInputResolved(NoteType noteType, bool isSuccess)
    {
        PlayNoteSfx(noteType, isSuccess);
    }

    /// <summary>
    /// 고주파/저주파 성공 타격음과 선택적 MISS 효과음을 재생한다.
    /// </summary>
    private void PlayNoteSfx(NoteType noteType, bool isSuccess)
    {
        if (SoundManager.Instance == null)
        {
            return;
        }

        if (!isSuccess)
        {
            if (playMissSfx)
            {
                SoundManager.Instance.PlaySfx(SfxId.Miss);
            }

            return;
        }

        if (!playHitSfx)
        {
            return;
        }

        SfxId sfxId = noteType == NoteType.HIGH
            ? SfxId.HitHigh
            : SfxId.HitLow;


        PlayDirectTutorialHitSfx(noteType);
    }

    private void PlayNoteHitSfxThroughSoundManager(NoteType noteType)
    {
        if (!playHitSfx)
            return;

        if (SoundManager.Instance == null)
            return;

        SfxId sfxId = noteType == NoteType.HIGH
            ? SfxId.HitHigh
            : SfxId.HitLow;


        SoundManager.Instance.PlaySfx(sfxId);
    }

    /// <summary>
    /// 튜토리얼 완료 후 로비 씬으로 이동한다.
    /// 완료 버튼 OnClick에서 호출한다.
    /// </summary>
    public void GoToLobby()
    {
        if (string.IsNullOrWhiteSpace(lobbySceneName))
        {
            Debug.LogError("TutorialManager: lobbySceneName이 비어 있음.");
            return;
        }

        Time.timeScale = 1f;
        SceneLoadingScreen.Load(lobbySceneName);
    }

    /// <summary>
    /// 현재 튜토리얼 씬을 다시 불러와 처음부터 시작한다.
    /// </summary>
    public void RestartTutorial()
    {
        Time.timeScale = 1f;
        SceneLoadingScreen.Load(gameObject.scene.path);
    }

    /// <summary>
    /// 튜토리얼 검수용 4박 메트로놈 루프를 시작한다.
    /// 원본 메트로놈 클립 뒤에 무음을 붙인 임시 루프 클립을 만들어 재생한다.
    /// </summary>
    private void StartGuideMetronome(double startDspTime)
    {
        StopGuideMetronome();

        if (!playGuideMetronome)
        {
            return;
        }

        if (guideMetronomeClip == null)
        {
            Debug.LogWarning("TutorialManager: guideMetronomeClip이 없어 검수용 메트로놈을 재생하지 않음.");
            return;
        }

        if (guideMetronomeLoopSource == null)
        {
            guideMetronomeLoopSource = gameObject.AddComponent<AudioSource>();
        }

        guideMetronomeLoopSource.playOnAwake = false;
        guideMetronomeLoopSource.loop = true;
        guideMetronomeLoopSource.spatialBlend = 0f;
        guideMetronomeLoopSource.volume = 1f;
        guideMetronomeLoopSource.pitch = 1f;
        guideMetronomeLoopSource.panStereo = 0f;
        guideMetronomeLoopSource.spatialBlend = 0f;
        guideMetronomeLoopSource.outputAudioMixerGroup = null;

        generatedGuideMetronomeLoopClip = CreateGuideMetronomeLoopClip();

        if (generatedGuideMetronomeLoopClip == null)
        {
            StopGuideMetronome();
            return;
        }

        guideMetronomeLoopSource.clip = generatedGuideMetronomeLoopClip;
        ApplyTutorialSoundVolumes();        
        guideMetronomeLoopSource.PlayScheduled(startDspTime);

        Debug.Log(
            $"TutorialManager: 4박 메트로놈 루프 시작 / " +
            $"bpm:{tutorialBpm}, intervalBeats:{guideMetronomeIntervalBeats}, " +
            $"loopLength:{generatedGuideMetronomeLoopClip.length:0.000}"
        );
    }

    /// <summary>
    /// 튜토리얼 검수용 메트로놈 루프를 중지한다.
    /// </summary>
    private void StopGuideMetronome()
    {
        if (guideMetronomeLoopSource != null)
        {
            guideMetronomeLoopSource.Stop();
            guideMetronomeLoopSource.loop = false;
            guideMetronomeLoopSource.clip = null;
        }

        if (generatedGuideMetronomeLoopClip != null)
        {
            Destroy(generatedGuideMetronomeLoopClip);
            generatedGuideMetronomeLoopClip = null;
        }
    }

    /// <summary>
    /// 지정한 DSP 시간이 될 때까지 기다린다.
    /// 튜토리얼 첫 대사와 첫 메트로놈을 맞추는 데 사용한다.
    /// </summary>
    private IEnumerator WaitUntilDspTime(double targetDspTime)
    {
        while (AudioSettings.dspTime < targetDspTime)
        {
            yield return null;
        }
    }

    /// <summary>
    /// 원본 메트로놈 효과음 뒤에 무음을 붙여,
    /// guideMetronomeIntervalBeats 박자 길이의 루프 클립을 만든다.
    /// </summary>
    private AudioClip CreateGuideMetronomeLoopClip()
    {
        double beatSeconds = 60.0 / Mathf.Max(1f, tutorialBpm);
        double intervalSeconds = beatSeconds * Mathf.Max(1, guideMetronomeIntervalBeats);

        int channels = guideMetronomeClip.channels;
        int frequency = guideMetronomeClip.frequency;
        int intervalSamples = Mathf.CeilToInt((float)(intervalSeconds * frequency));

        if (intervalSamples <= 0)
        {
            Debug.LogError("TutorialManager: 메트로놈 루프 길이가 올바르지 않음.");
            return null;
        }

        int sourceSamples = guideMetronomeClip.samples;
        int copySamples = Mathf.Min(sourceSamples, intervalSamples);

        float[] sourceData = new float[sourceSamples * channels];
        float[] loopData = new float[intervalSamples * channels];

        bool canRead = guideMetronomeClip.GetData(sourceData, 0);

        if (!canRead)
        {
            Debug.LogError(
                "TutorialManager: guideMetronomeClip 데이터를 읽을 수 없음. " +
                "메트로놈 클립 Import Settings에서 Load Type을 Decompress On Load로 바꿔야 함."
            );
            return null;
        }

        Array.Copy(
            sourceData,
            0,
            loopData,
            0,
            copySamples * channels
        );

        AudioClip loopClip = AudioClip.Create(
            "Tutorial_GuideMetronome_4BeatLoop",
            intervalSamples,
            channels,
            frequency,
            false
        );

        loopClip.SetData(loopData, 0);

        return loopClip;
    }

    /// <summary>
    /// 튜토리얼 검수용 메트로놈 간격을 초 단위로 반환한다.
    /// 기본값은 90BPM 기준 4박 = 약 2.667초.
    /// </summary>
    private double GetGuideMetronomeIntervalSeconds()
    {
        double beatSeconds = 60.0 / Mathf.Max(1f, tutorialBpm);
        return beatSeconds * Mathf.Max(1, guideMetronomeIntervalBeats);
    }

    /// <summary>
    /// 현재 시각 기준 사용할 4박 경계선을 반환한다.
    /// 방금 경계선을 살짝 지난 경우에는 다음 경계선까지 기다리지 않고,
    /// 방금 지난 경계선을 그대로 사용해 긴 공백을 방지한다.
    /// </summary>
    private double GetCurrentOrNextGuideBoundaryDspTime(
        double fromDspTime, bool allowRecentBoundary = true)
    {
        double intervalSeconds = GetGuideMetronomeIntervalSeconds();

        if (intervalSeconds <= 0.0)
        {
            return fromDspTime;
        }

        double elapsed = fromDspTime - tutorialStartDspTime;

        if (elapsed <= 0.0)
        {
            return tutorialStartDspTime;
        }

        double currentIndex = Math.Floor(elapsed / intervalSeconds);
        double currentBoundary = tutorialStartDspTime + currentIndex * intervalSeconds;
        double nextBoundary = currentBoundary + intervalSeconds;

        // 코루틴 프레임 지연 때문에 경계선을 살짝 지난 경우는 같은 박자로 인정.
        if (allowRecentBoundary && fromDspTime - currentBoundary <= guideBoundaryLateGraceSeconds)
        {
            return currentBoundary;
        }

        return nextBoundary;
    }
    
    /// <summary>
    /// 방어턴 설명 대사를 재생한다.
    /// 기존처럼 설명 시작과 동시에 노트 이동을 자동 재생하지 않고,
    /// TutorialGuideLineData.playDefenseTurnDemo가 켜진 줄에서만
    /// 실제 방어턴처럼 카메라 이동 + 노트 이동 + AI 방어 데모를 재생한다.
    /// </summary>
    private IEnumerator PlayDefenseDialogueWithAttackTransfer()
    {
        if (dialoguePlayer == null)
        {
            yield break;
        }

        SetTutorialFrameVisible(true);
        HidePanelMessages();

        StopDefenseDialogueDemoCoroutine();

        if (lastAttackNotes.Count == 0)
        {
            Debug.LogWarning("TutorialManager: 방어 설명용 공격 노트가 없어 일반 대사만 재생한다.");

            yield return dialoguePlayer.PlayLines(
                defenseGuideLines,
                guideBeatsPerLine,
                hideWhenFinished: true,
                onLineStarted: HandleDefenseGuideLineStarted,
                forcedStartDspTime: AudioSettings.dspTime
            );

            yield break;
        }

        // 방어 설명 자체는 즉시 시작한다.
        // 실제 방어 데모는 playDefenseTurnDemo가 켜진 대사에서 별도로 시작한다.
        yield return dialoguePlayer.PlayLines(
            defenseGuideLines,
            guideBeatsPerLine,
            hideWhenFinished: true,
            onLineStarted: HandleDefenseGuideLineStarted,
            forcedStartDspTime: AudioSettings.dspTime
        );

        // 정상 흐름에서는 대사가 방어 데모 종료를 기다리므로 이미 null이어야 한다.
        // 예외적으로 남아 있으면 여기서 마저 기다린다.
        if (defenseDialogueDemoCoroutine != null)
        {
            yield return defenseDialogueDemoCoroutine;
        }

        attackTurnRenderer.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        hud?.ClearPanelMessages();
    }

    /// <summary>
    /// 연습 단계 시작 안내 문구를 짧게 표시한다.
    /// 4박자 설명 대사와 별개로, 턴 진행 시간을 추가로 차지하지 않는다.
    /// </summary>
    private void ShowPracticeStartMessage(string message)
    {
        if (dialoguePlayer == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        dialoguePlayer.ShowReactionForBeats(
            message,
            practiceStartMessageBeats,
            hideWhenFinished: true
        );
    }

    /// <summary>
    /// 공격턴 설명 문장 시작 시 호출된다.
    /// UI 노트 예시, 실제 공격턴 데모, Glow 연출을 대사 줄 설정에 따라 실행한다.
    /// </summary>
    private void HandleAttackGuideLineStarted(int lineIndex, TutorialGuideLineData lineData)
    {
        if (lineData == null)
        {
            return;
        }

        if (attackDialogueDemoCoroutine != null)
        {
            StopAttackDialogueDemoCoroutine();
        }

        bool shouldStartBeatDemo = playAttackBeatDemo && lineData.playHighThenLowDemo;
        bool shouldStartAttackTurnDemo = lineData.playAttackTurnDemo;
        bool shouldShowGlow = lineData.highlightHighBit || lineData.highlightLowBit;

        // 1. 실제 공격턴 데모
        if (shouldStartAttackTurnDemo)
        {
            StopAttackBeatDemoCoroutine();
            ClearBeatDemoNotes();

            if (attackDialogueDemoCoroutine != null)
            {
                StopAttackDialogueDemoCoroutine();
            }

            attackDialogueDemoCoroutine = StartCoroutine(
                RunAttackDialogueDemo(lineIndex, lineData)
            );

            return;
        }

        // 2. F/J UI 노트 예시 등장
        if (shouldStartBeatDemo)
        {
            StopAttackBeatDemoCoroutine();
            ClearBeatDemoNotes();

            attackBeatDemoCoroutine = StartCoroutine(
                PlayAttackBeatDemoSequence(lineIndex, lineData)
            );

            return;
        }

        // 3. 이미 떠 있는 F/J UI 노트의 Glow 켜기
        if (shouldShowGlow)
        {
            ShowBeatDemoGlow(
                high: lineData.highlightHighBit,
                low: lineData.highlightLowBit
            );

            return;
        }

        // 4. 지정 줄에서 F/J UI 노트 예시 제거
        int clearLineIndex = Mathf.Max(1, beatDemoClearLineNumber) - 1;

        if (lineIndex == clearLineIndex)
        {
            StopAttackBeatDemoCoroutine();
            ClearBeatDemoNotes();
        }
    }

    /// <summary>
    /// 방어 설명 문장 시작 시 호출된다.
    /// playDefenseTurnDemo가 켜진 줄에서 실제 방어턴 데모를 재생한다.
    /// </summary>
    private void HandleDefenseGuideLineStarted(int lineIndex, TutorialGuideLineData lineData)
    {
        if (lineData == null)
        {
            return;
        }

        if (!lineData.playDefenseTurnDemo)
        {
            return;
        }

        if (defenseDialogueDemoCoroutine != null)
        {
            StopDefenseDialogueDemoCoroutine();
        }

        defenseDialogueDemoCoroutine = StartCoroutine(
            RunDefenseDialogueDemo(lineIndex, lineData)
        );
    }

    /// <summary>
    /// 방어 설명 중 실제 방어턴처럼 보이는 AI 데모를 재생한다.
    /// 카메라를 방어 시점으로 이동시키고,
    /// 공격 연습에서 생성한 노트를 방어 판정선으로 이동시킨 뒤
    /// AI가 자동 PERFECT 판정으로 받아치는 모습을 보여준다.
    /// 
    /// 데모가 끝나기 전까지 TutorialDialoguePlayer의 F/J 넘기기를 잠근다.
    /// </summary>
    private IEnumerator RunDefenseDialogueDemo(int lineIndex, TutorialGuideLineData lineData)
    {
        dialoguePlayer?.BeginExternalManualAdvanceLock();

        if (lastAttackNotes.Count == 0)
        {
            Debug.LogWarning("TutorialManager: 방어 데모를 재생할 lastAttackNotes가 없음.");
            dialoguePlayer?.EndExternalManualAdvanceLock();
            defenseDialogueDemoCoroutine = null;
            yield break;
        }

        // 기존 판정선 강조 UI 대신 실제 방어턴 데모를 보여준다.
        dialoguePlayer?.ClearHighlights();

        AttackSide attackerSide = playerSide;

        // 카메라 워킹이 먼저 시작되도록 방어 뷰를 미리 요청한다.
        gameCamera?.SetDefenseView(attackerSide);

        // 카메라가 이동할 약간의 시간을 확보한 뒤 다음 4박 경계에 방어 데모를 맞춘다.
        double demoStartDspTime =
            GetCurrentOrNextGuideBoundaryDspTime(AudioSettings.dspTime + viewTransitionDelay);

        yield return RunDefenseTurnForExistingNotes(
            attackerSide: attackerSide,
            isAiDefense: true,
            inputStep: TutorialStep.None,
            useViewTransitionDelay: true,
            forcedDefenseStartDspTime: demoStartDspTime
        );

        dialoguePlayer?.EndExternalManualAdvanceLock();

        defenseDialogueDemoCoroutine = null;

    }

    /// <summary>
    /// 공격 설명 중 실제 공격턴처럼 보이는 데모를 재생한다.
    /// 첫 번째 데모가 끝난 뒤에는 Space 넘기기를 허용한다.
    /// 사용자가 넘기지 않으면 4박 경계마다 공격 데모를 반복 재생한다.
    /// </summary>
    private IEnumerator RunAttackDialogueDemo(int lineIndex, TutorialGuideLineData lineData)
    {
        attackDialogueDemoAdvanceRequested = false;

        if (patternProvider == null)
        {
            Debug.LogWarning("TutorialManager: patternProvider가 없어 공격 데모를 재생할 수 없음.");
            attackDialogueDemoCoroutine = null;
            yield break;
        }

        TutorialPatternData pattern = patternProvider.GetAttackDialogueDemoPattern();

        if (pattern == null || pattern.NoteCount <= 0)
        {
            Debug.LogWarning("TutorialManager: 공격 설명 데모 패턴이 비어 있음.");
            attackDialogueDemoCoroutine = null;
            yield break;
        }

        AttackSide attackerSide = playerSide;
        double fourBeatSeconds = GetGuideMetronomeIntervalSeconds();

        // 첫 데모 시작 시각을 4박 경계에 맞춘다.
        double nextDemoStartDspTime =
            GetCurrentOrNextGuideBoundaryDspTime(
                AudioSettings.dspTime + attackDialogueDemoLeadSeconds
            );

        // 너무 가까운 과거/현재 경계를 잡았으면 다음 4박 경계로 넘긴다.
        while (nextDemoStartDspTime < AudioSettings.dspTime + attackDialogueDemoLeadSeconds)
        {
            nextDemoStartDspTime += fourBeatSeconds;
        }

        bool isFirstPlayback = true;

        while (!attackDialogueDemoAdvanceRequested)
        {
            // 첫 번째 데모에서만 대사 넘기기를 잠근다.
            // 두 번째 데모부터는 재생 중이어도 Space로 즉시 넘길 수 있다.
            if (isFirstPlayback)
            {
                dialoguePlayer?.BeginExternalManualAdvanceLock();
            }

            ClearBeatDemoNotes();
            attackTurnRenderer.ClearAll();
            hud?.ClearAttackProgress();
            hud?.ClearJudgments();

            currentHudAttackerSide = attackerSide;
            showCurrentDefenseKeyHints = false;

            PrepareAttackWaitState();

            gameCamera?.SetAttackView(attackerSide);
            hud?.SetTurnOwner(GetPlayerId(attackerSide));

            if (logTurnFlow)
            {
                Debug.Log(
                    $"TutorialManager: 공격 설명 데모 시작 / " +
                    $"line:{lineIndex + 1}, side:{attackerSide}, " +
                    $"start:{nextDemoStartDspTime:0.000}, notes:{pattern.NoteCount}, " +
                    $"first:{isFirstPlayback}"
                );
            }

            attackTurn.StartTutorialAttackDemo(
                attackerSide,
                pattern.message,
                pattern.notes,
                pattern.gridSteps,
                nextDemoStartDspTime
            );

            yield return WaitAttackDemoEndOrAdvance();

            if (attackDialogueDemoAdvanceRequested)
            {
                break;
            }

            attackTurnRenderer.ClearAll();
            hud?.ClearAttackProgress();
            hud?.ClearJudgments();

            if (isFirstPlayback)
            {
                isFirstPlayback = false;
                dialoguePlayer?.EndExternalManualAdvanceLock();
            }

            if (!repeatAttackDialogueDemoUntilAdvance)
            {
                break;
            }

            nextDemoStartDspTime += fourBeatSeconds;

            // 반복 재생에서는 leadSeconds를 적용하지 않는다.
            // 데모가 끝난 직후 4박 경계를 아주 살짝 지난 정도라면,
            // 그 경계를 그대로 사용해서 바로 다음 데모를 시작한다.
            while (nextDemoStartDspTime < AudioSettings.dspTime - guideBoundaryLateGraceSeconds)
            {
                nextDemoStartDspTime += fourBeatSeconds;
            }

            // 아직 다음 4박 경계 전이면 기다린다.
            // 이미 경계를 아주 살짝 지난 상태면 기다리지 않고 바로 다음 루프로 들어간다.
            while (AudioSettings.dspTime < nextDemoStartDspTime && !attackDialogueDemoAdvanceRequested)
            {
                yield return null;
            }
        }

        attackTurn?.CancelAttack();
        attackTurnRenderer?.ClearAll();
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();

        dialoguePlayer?.EndExternalManualAdvanceLock();

        attackDialogueDemoCoroutine = null;

        if (logTurnFlow)
        {
            Debug.Log($"TutorialManager: 공격 설명 데모 종료 / line:{lineIndex + 1}");
        }
    }

    /// <summary>
    /// 공격 설명 중 F 비트와 J 비트를 박자 단위 간격으로 순서대로 보여준다.
    /// </summary>
    private IEnumerator PlayAttackBeatDemoSequence(int lineIndex, TutorialGuideLineData lineData)
    {

        SpawnBeatDemoNote(
            NoteType.HIGH,
            demoHighNotePositionRatio
        );

        float intervalSeconds = GetTutorialBeatSeconds() * Mathf.Max(0f, beatDemoIntervalBeats);

        if (intervalSeconds > 0f)
        {
            yield return new WaitForSecondsRealtime(intervalSeconds);
        }


        SpawnBeatDemoNote(
            NoteType.LOW,
            demoLowNotePositionRatio
        );

        attackBeatDemoCoroutine = null;
    }

    /// <summary>
    /// 인트로 설명 문장 시작 시 호출된다.
    /// 별 강조가 켜진 줄에서 목표 탭 수 UI를 함께 표시한다.
    /// </summary>
    private void HandleIntroGuideLineStarted(int lineIndex, TutorialGuideLineData lineData)
    {
        if (lineData == null)
        {
            return;
        }

        if (!lineData.highlightStars)
        {
            return;
        }

        //hud?.ClearAttackProgress();
        //hud?.UpdateAttackProgress(0, introStarDemoCount);

    }

    /// <summary>
    /// 튜토리얼 타격음 전용 AudioSource를 준비한다.
    /// SoundManager 풀/믹서/동시재생 제한 문제를 우회하기 위한 테스트용 구조다.
    /// </summary>
    private void PrepareDirectHitSources()
    {
        if (!useDirectTutorialHitSfx)
        {
            return;
        }

        int count = Mathf.Max(1, directHitSourceCount);

        if (directHitSources != null && directHitSources.Length == count)
        {
            return;
        }

        directHitSources = new AudioSource[count];

        for (int i = 0; i < count; i++)
        {
            GameObject sourceObject = new GameObject($"TutorialDirectHitSource_{i}");
            sourceObject.transform.SetParent(transform);

            AudioSource source = sourceObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.volume = 1f;
            source.pitch = 1f;
            source.panStereo = 0f;
            source.spatialBlend = 0f;
            source.priority = 0;
            source.bypassEffects = true;
            source.bypassListenerEffects = true;
            source.bypassReverbZones = true;
            source.outputAudioMixerGroup = null;

            directHitSources[i] = source;
        }

        nextDirectHitSourceIndex = 0;
    }

    /// <summary>
    /// 튜토리얼 타격음을 SoundManager를 거치지 않고 직접 재생한다.
    /// </summary>
    private void PlayDirectTutorialHitSfx(NoteType noteType)
    {
        if (!useDirectTutorialHitSfx)
        {
            PlayNoteHitSfxThroughSoundManager(noteType);
            return;
        }

        PrepareDirectHitSources();

        AudioClip clip = noteType == NoteType.HIGH
            ? directHitHighClip
            : directHitLowClip;

        if (clip == null)
        {
            Debug.LogWarning($"TutorialManager: 직접 재생용 타격음 클립이 비어 있음. note:{noteType}");
            return;
        }

        if (directHitSources == null || directHitSources.Length == 0)
        {
            Debug.LogWarning("TutorialManager: 직접 재생용 AudioSource가 없음.");
            return;
        }

        AudioSource source = directHitSources[nextDirectHitSourceIndex];
        nextDirectHitSourceIndex = (nextDirectHitSourceIndex + 1) % directHitSources.Length;

        source.Stop();
        source.volume = 1f;
        source.pitch = 1f;
        source.panStereo = 0f;
        source.spatialBlend = 0f;
        source.priority = 0;
        source.outputAudioMixerGroup = null;

        ApplyTutorialSoundVolumes();
        source.PlayOneShot(clip, directHitVolume);

    }

    private void PlayTutorialHitSfx(NoteType noteType)
    {
        if (!playHitSfx)
        {
            return;
        }

        if (useDirectTutorialHitSfx)
        {
            PlayDirectTutorialHitSfx(noteType);
            return;
        }

        PlayNoteHitSfxThroughSoundManager(noteType);
    }
}


/// <summary>
/// 튜토리얼 방어 연습용 메시지/노트 패턴/키 힌트 표시 여부/노트 박자 위치를 함께 담는다.
/// </summary>
[System.Serializable]
public class TutorialDefensePattern
{
    public string message;
    public NoteType[] notes;
    public int[] gridSteps;
    public bool showKeyHints;

    public int NoteCount => notes == null ? 0 : notes.Length;

    public TutorialDefensePattern(
        string message,
        NoteType[] notes,
        bool showKeyHints,
        int[] gridSteps = null
    )
    {
        this.message = message;
        this.notes = notes;
        this.showKeyHints = showKeyHints;
        this.gridSteps = gridSteps;
    }
}
