using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// 게임 상태 머신 + 컴포넌트 간 이벤트 중계자 역할.
/// DSP 페이즈 루프로 턴 흐름을 제어하고, 입력 라우팅, 이벤트 중계, 카메라 뷰 전환 등 게임 루프 전반을 관리.
/// </summary>

[System.Serializable]
public class RoundSetting
{
    [Header("Round")]
    public string roundName = "R1";

    [Header("BPM")]
    public float bpm = 106f;

    [Header("Target Note Count")]
    public int minTargetNoteCount = 2;
    public int maxTargetNoteCount = 4;

    [Header("Sound")]
    public SfxId roundUpSfx = SfxId.RoundStart1;

    [Header("Turns")]
    public int introTurns = 4;   // 라운드 시작 후 카메라 중앙 대기 + 입력 차단 구간 (턴 단위)
    public int totalTurns = 12;  // 이 라운드의 전체 턴 수 (BGM 전체 길이와 일치)
    public int notesPerTurn = 8; // 1턴 = 8분음표 몇 개. 4/4 = 8, 3/4 = 6
}
public class GameManager : MonoBehaviour
{
    [Header("Turn Components")]
    [SerializeField] private AttackTurn attackTurn;
    [SerializeField] private DefenseTurn defenseTurn;
    [SerializeField] private AttackTurnRenderer attackTurnRenderer;
    [Header("Generators")]
    [SerializeField] private NoteCountGenerator noteCountGenerator;
    [SerializeField] private RandomMessageProvider randomMessageProvider;

    [Header("HUD")]
    [SerializeField] private HUD hud;
    [Header("Settings")]
    [SerializeField] private SettingsWindowController settingsWindowController;

    [Header("Judgment Labels")]
    [SerializeField] private JudgmentLabel p1DefenseJudgmentLabel;
    [SerializeField] private JudgmentLabel p2DefenseJudgmentLabel;

    [Header("Camera")]
    [SerializeField] private GameCamera gameCamera;

    [Header("Sanity System")]
    [SerializeField] private SanitySystem sanitySystem;

    [Header("Score System")]
    [SerializeField] private ScoreSystem scoreSystem;

    [Header("Surprise Event")]
    [SerializeField] private SurpriseEventManager surpriseEventManager;

    private int lastSurpriseEventPreparePhaseIndex = -1;

    [Header("Result UI")]
    [SerializeField] private ResultPanelUI resultPanelUI;

    [Header("Profile Players")]
    [SerializeField] private SpineUIPlayer[] profilePlayers;

    [Header("Intro Dialogue")]
    [SerializeField] private IntroDialogueController introDialogueController;

    [Header("Background")]
    [SerializeField] private ParallaxBackground parallaxBackground;
    [SerializeField] private RoundTransitionVideoPlayer roundTransitionVideoPlayer;
    [SerializeField] private LaneController laneController;

    [Header("Round Settings")]
    [SerializeField] private RoundSetting[] roundSettings44 =
    {
        new RoundSetting
        {
            roundName = "R1",
            bpm = 106f,
            minTargetNoteCount = 2,
            maxTargetNoteCount = 4,
            roundUpSfx = SfxId.RoundStart1,
            introTurns = 4,
            totalTurns = 12,
            notesPerTurn = 8,
        },
        new RoundSetting
        {
            roundName = "R2",
            bpm = 120f,
            minTargetNoteCount = 2,
            maxTargetNoteCount = 6,
            roundUpSfx = SfxId.RoundStart2,
            introTurns = 2,
            totalTurns = 12,
            notesPerTurn = 8,
        },
        new RoundSetting
        {
            roundName = "R3",
            bpm = 144f,
            minTargetNoteCount = 2,
            maxTargetNoteCount = 7,
            roundUpSfx = SfxId.RoundStart3,
            introTurns = 4,
            totalTurns = 16,
            notesPerTurn = 8,
        },
    };

    [Header("Time Signature Mode")]
    [SerializeField] private TimeSignatureMode timeSignatureMode = TimeSignatureMode.FourFour;

    [Header("Round Settings (3/4)")]
    [SerializeField] private RoundSetting[] roundSettings34 =
    {
        new RoundSetting
        {
            roundName = "R1",
            bpm = 108f,
            minTargetNoteCount = 1,
            maxTargetNoteCount = 3,
            roundUpSfx = SfxId.RoundStart1,
            introTurns = 2,
            totalTurns = 13,
            notesPerTurn = 6,
        },
        new RoundSetting
        {
            roundName = "R2",
            bpm = 132f,
            minTargetNoteCount = 2,
            maxTargetNoteCount = 4,
            roundUpSfx = SfxId.RoundStart2,
            introTurns = 4,
            totalTurns = 20,
            notesPerTurn = 6,
        },
        new RoundSetting
        {
            roundName = "R3",
            bpm = 148f,
            minTargetNoteCount = 2,
            maxTargetNoteCount = 5,
            roundUpSfx = SfxId.RoundStart3,
            introTurns = 4,
            totalTurns = 16,
            notesPerTurn = 6,
        },
    };

    [Header("Game Start Delay")]
    [SerializeField] private bool useMillisecondStartDelay = true;
    [SerializeField] private int gameStartDelayMs = 1000;

    [SerializeField] private bool useBeatStartDelay = true;
    [SerializeField] private int gameStartDelayBeats = 4;
    
    [Header("Sound")]
    [SerializeField] private bool playCoreLoopBgm = true;
    [SerializeField] private double bpmChangeBgmLeadTime = 0.1;

    [Header("Communication Success")]
    [SerializeField] private bool onlyHostSendsCommunicationSuccessPacket = true;
    // 상대 공격 종료 패킷이 내 시계의 공격 종료 시각보다 살짝 먼저 도착해도 인정하는 여유
    [SerializeField, Min(0f)] private float remoteAttackEndToleranceSeconds = 0.05f;

    [Header("Game End Presentation")]
    [SerializeField] private CanvasGroup endFadeGroup;
    [SerializeField] private MainLoopControlUI mainLoopControlUI;
    [SerializeField, Min(0f)] private float endFadeDuration = 0.8f;
    [SerializeField, Min(0.1f)] private float endCameraTimeout = 2f;
    [SerializeField, Min(0f)] private float endBeforeFadeDelay = 0.5f;
    
    private Coroutine gameEndCoroutine;
    private CanvasGroup resultCanvasGroup;
    private bool isGameEndPresentationPlaying;
    private int sessionSeed;

    // [임시 모드] 로컬 테스트 시 NetworkManager 없이 박자 모드를 지정한다.
    public static TimeSignatureMode? LocalTestModeOverride;
    internal static bool LocalTestAutoStart;
    internal static bool SinglePlayerRequested;
    private bool isSinglePlayer;
    internal bool IsSinglePlayer => isSinglePlayer;

    private sealed class BotAttackPattern
    {
        public int[] Steps;
        public NoteType[] Types;
    }

    // 박자당 슬롯 수와 목표 개수별로, 이번 경기에서 소비할 순서대로 저장한다.
    private readonly Dictionary<(int slots, int count), Queue<BotAttackPattern>> botAttackPatterns = new();
    internal TimeSignatureMode CurrentTimeSignatureMode => timeSignatureMode;
    internal bool IsWaitingForLocalTestStart => nextPhaseDspTime == double.MaxValue && !IsGameEnded;

    public bool IsGameEnded => currentState == GameState.END;

    /// <summary>
    /// [임시 모드] 3/4박자 로컬 테스트용. 모드를 ThreeFour로 고정 후 StartGame을 호출한다.
    /// </summary>
    public void StartLocalTest34() => StartLocalTest(TimeSignatureMode.ThreeFour);

    internal void StartLocalTest(TimeSignatureMode mode)
    {
        if (NetworkManager.Instance != null)
            return;

        LocalTestModeOverride = mode;
        timeSignatureMode = mode;
        StartGame();
    }
    public bool IsGameEndPresentationPlaying => isGameEndPresentationPlaying;

    // DSP 페이즈 루프
    private int    phaseIndex;
    private double nextPhaseDspTime  = double.MaxValue;  // StartGame() 호출 전 루프 실행 방지
    private double currentTurnDuration;
    private double localAttackStartDspTime;

    // 네트워크 노트 수신 추적
    private int currentTargetNoteCount;
    private int currentReceivedNoteCount;

    // noteId로 HIGH/LOW 타입을 다시 찾기 위한 캐시.
    // 상대 방어 JUDGMENT 패킷은 noteId만 들고 오므로, HitHigh/HitLow 재생에 필요하다.
    private readonly Dictionary<int, NoteType> noteTypeByNoteId = new();

    // 내가 공격자일 때 상대 방어 결과를 JUDGMENT 패킷으로 추적한다.
    // 최신 네트워크 구조에는 DEFENSE_END 패킷이 없으므로, 다음 공격 phase 진입 시 이 값으로 상대 방어 성공/실패음을 재생한다.
    private int remoteDefenseMissCount;
    private bool isWaitingRemoteDefenseResult;

    // 공격자 클라이언트에서 수신한 JUDGMENT 패킷을 noteId 순으로 보관한다.
    // AdvancePhase에서 방어자 패널 메시지를 구성할 때 사용한다.
    private readonly List<Judgment> remoteJudgmentBuffer = new();

    // 로컬 모드 및 공격자 관찰 뷰 전환에 사용할 공격 결과 캐시
    private AttackResult? lastLocalAttackResult;

    // 패널 메세지 표시에 필요한 턴 상태 캐시
    private string currentAttackMessage = "";
    private string defendingMessage = "";
    private int currentDefenderPlayerId;
    private bool currentAttackSuccess;
    private int currentJudgmentIndex;
    private int currentPhaseNoteCount; // 네트워크 공격자 클라이언트에서 방어 종료 판단에 사용

    //private int completedTurnCount;
    private int currentRoundIndex;

    private GameState currentState;
    private int attackerPlayerId = 1;
    private int myLocalPlayerId = 1; // NetworkManager.Instance에서 Awake() 시 읽어옴

    // 상대 패킷을 반영해서 정신력이 깎이는 중인지 표시.
    // true일 때 발생한 패배는 이미 상대 쪽 흐름에서 온 것이므로 GAME_END를 다시 보내지 않는다.
    private bool isApplyingRemoteGameState;
    private bool pendingRemoteCommunicationSuccess;

    // 양측 씬 로드 완료 핸드쉐이크. 둘 다 true가 되면 StartGame() 진행.
    private bool sceneSelfReady;
    private bool scenePeerReady;

    // GAME_CLOCK_SET으로 받은 fresh 게임 시작 DSP 시간 (로컬 클럭 기준).
    // 0 이하면 미설정 → StartGame()이 LocalGameStartDspTime으로 fallback.
    private double freshRhythmStart = -1.0;

    /// <summary>
    /// 필수 참조를 확인하고 각 시스템의 이벤트를 구독한다.
    /// </summary>
    private void Awake()
    {
        if (attackTurn == null || defenseTurn == null || attackTurnRenderer == null ||
            sanitySystem == null || noteCountGenerator == null || randomMessageProvider == null)
        {
            Debug.LogError("GameManager: 필수 컴포넌트가 연결되지 않았습니다.");
            return;
        }

        // 정신력 이벤트를 HUD 갱신으로 연결
        sanitySystem.OnSanityChanged += HandleSanityChanged;
        sanitySystem.OnPlayerDefeated += HandlePlayerDefeated;

        // 공격/방어 턴 이벤트를 받아 다음 상태로 전환
        attackTurn.OnAttackEnded += HandleAttackEnded;
        attackTurn.OnAttackMessageSelected += HandleAttackMessageSelected;
        attackTurn.OnAttackProgressChanged += HandleAttackProgressChanged;
        attackTurn.OnAttackInputResolved += HandleHitResolved;
        attackTurn.OnAttackBadTimingInput += HandleAttackBadTimingInput;
        attackTurn.OnAttackInputJudged += HandleAttackInputJudged;

        defenseTurn.OnDefenseEnded += HandleDefenseEnded;
        defenseTurn.OnJudgment += HandleJudgment;

        if (scoreSystem != null)
        {
            scoreSystem.OnComboChanged += HandleComboChanged;
            scoreSystem.OnScoreChanged += HandleScoreChanged;
            scoreSystem.OnPersonalComboChanged += HandlePersonalComboChanged;
        }
        defenseTurn.OnDefenseInputResolved += HandleHitResolved;

        var net = NetworkManager.Instance;
        if (net != null)
        {
            myLocalPlayerId  = net.LocalPlayerId;
            attackerPlayerId = net.FirstAttackerId;

            net.OnNoteCreated        += HandleNetworkNoteCreated;
            net.OnJudgmentReceived   += HandleNetworkJudgment;
            net.OnSanityChange       += HandleNetworkSanityChange;
            net.OnGameEnd            += HandleNetworkGameEnd;
            net.OnDisconnected       += HandleNetworkDisconnected;
        }

        if (hud != null)
        {
            hud.SetupPlayerPerspective(myLocalPlayerId);
        }

        introDialogueController?.SetLocalPlayerId(myLocalPlayerId);
    }

    /// <summary>
    /// 오브젝트 제거 시 구독한 이벤트 해제
    /// </summary>
    private void OnDestroy()
    {   
        ResetGameEndPresentation();

        if (attackTurn != null)
        {
            attackTurn.OnAttackEnded -= HandleAttackEnded;
            attackTurn.OnAttackMessageSelected -= HandleAttackMessageSelected;
            attackTurn.OnAttackProgressChanged -= HandleAttackProgressChanged;
            attackTurn.OnAttackInputResolved -= HandleHitResolved;
            attackTurn.OnAttackBadTimingInput -= HandleAttackBadTimingInput;
            attackTurn.OnAttackInputJudged -= HandleAttackInputJudged;
        }

        if (scoreSystem != null)
        {
            scoreSystem.OnComboChanged -= HandleComboChanged;
            scoreSystem.OnScoreChanged -= HandleScoreChanged;
            scoreSystem.OnPersonalComboChanged -= HandlePersonalComboChanged;
        }

        if (defenseTurn != null)
        {
            defenseTurn.OnDefenseEnded -= HandleDefenseEnded;
            defenseTurn.OnJudgment -= HandleJudgment;
            defenseTurn.OnDefenseInputResolved -= HandleHitResolved;
        }

        if (sanitySystem != null)
        {
            sanitySystem.OnSanityChanged -= HandleSanityChanged;
            sanitySystem.OnPlayerDefeated -= HandlePlayerDefeated;
        }

        var net = NetworkManager.Instance;
        if (net != null)
        {
            net.OnSceneReady         -= HandlePeerSceneReady;
            net.OnGameClockSet       -= HandleGameClockSet;
            net.OnNoteCreated        -= HandleNetworkNoteCreated;
            net.OnJudgmentReceived   -= HandleNetworkJudgment;
            net.OnSanityChange       -= HandleNetworkSanityChange;
            net.OnGameEnd            -= HandleNetworkGameEnd;
            net.OnDisconnected       -= HandleNetworkDisconnected;
        }
    }

    /// <summary>
    /// 씬 로드 직후 초기화. 네트워크 모드에서는 양측 씬 로드 확인 후 StartGame()을 호출한다.
    /// </summary>
    private void Start()
    {
        resultPanelUI?.HideAll();
        isSinglePlayer = SinglePlayerRequested;
        SinglePlayerRequested = false;
        bool autoStartLocalTest = LocalTestAutoStart;
        LocalTestAutoStart = false;

        currentRoundIndex = 0;
        attackerPlayerId = NetworkManager.Instance?.FirstAttackerId ?? 1;

        if (NetworkManager.Instance != null)
            timeSignatureMode = NetworkManager.Instance.SelectedMode;
        else if (LocalTestModeOverride.HasValue)
            timeSignatureMode = LocalTestModeOverride.Value;

        var net = NetworkManager.Instance;
        if (net != null)
        {
            net.OnSceneReady += HandlePeerSceneReady;
            net.OnGameClockSet += HandleGameClockSet;
            sceneSelfReady = false;
            scenePeerReady = false;
            freshRhythmStart = -1.0;
            net.Send(w => PacketSerializer.WriteSceneReady(w));
            sceneSelfReady = true;
            // scenePeerReady는 항상 false (Update 이후에 도착)
        }
        else if (autoStartLocalTest)
        {
            StartCoroutine(StartLocalTestAfterLoading());
        }
    }

    private IEnumerator StartLocalTestAfterLoading()
    {
        while (SceneLoadingScreen.IsLoading)
            yield return null;

        if (IsWaitingForLocalTestStart)
            StartLocalTest(timeSignatureMode);
    }

    /// <summary>
    /// 상대방 씬 로드 완료 신호를 수신했을 때 호출된다.
    /// Host: 양측 준비 완료 → fresh DSP 시간 계산 후 GAME_CLOCK_SET 전송 + StartGame().
    /// Guest: GAME_CLOCK_SET 대기.
    /// </summary>
    private void HandlePeerSceneReady()
    {
        scenePeerReady = true;
        if (!sceneSelfReady) return;

        var net = NetworkManager.Instance;
        if (net == null) return;

        if (net.IsHost)
        {
            double hostStart = AudioSettings.dspTime;
            freshRhythmStart = hostStart;
            net.Send(w => PacketSerializer.WriteGameClockSet(w, hostStart));
            StartGame();
        }
        // Guest는 GAME_CLOCK_SET 수신 후 HandleGameClockSet에서 StartGame() 호출
    }

    /// <summary>
    /// Host가 전송한 GAME_CLOCK_SET 패킷을 수신했을 때 호출된다 (Guest 전용).
    /// Host의 fresh 게임 시작 DSP 시간을 로컬 클럭 기준으로 변환한 뒤 StartGame()을 호출한다.
    /// </summary>
    private void HandleGameClockSet(double hostGameStartDspTime)
    {
        double clockOffset = NetworkManager.Instance?.TimeSync?.ClockOffset ?? 0.0;
        freshRhythmStart = hostGameStartDspTime + clockOffset;
        StartGame();
    }

    private void Update()
    {
        if (currentState == GameState.END)
        {
            return;
        }

        // 상대가 교신 성공을 먼저 알려도, 내 마지막 판정부터 마무리한다.
        if (pendingRemoteCommunicationSuccess)
        {
            if (CanFinishFinalDefense())
            {
                pendingRemoteCommunicationSuccess = false;

                EndGameByCommunicationSuccess(
                    shouldSendNetworkPacket: false);
            }

            return;
        }

        double now = AudioSettings.dspTime;

        TryEnterSurpriseEventBeforeNextPhase(now);

        if (now >= nextPhaseDspTime)
        {
            AdvancePhase();
        }
    }

    /// <summary>
    /// 게임을 초기화하고 DSP 페이즈 루프를 시작한다.
    /// 정신력, BPM 단계, 리듬 클락을 초기화한 뒤 첫 공격 phase를 예약한다.
    /// </summary>
    public void StartGame()
    {
        int sharedSeed = NetworkManager.Instance?.SharedSeed ?? 0;
        sessionSeed = sharedSeed != 0 ? sharedSeed : System.Environment.TickCount;

        PrepareBotAttackPatterns();
        pendingRemoteCommunicationSuccess = false;
        ResetGameEndPresentation();

        attackTurn?.CancelAttack();
        defenseTurn?.CancelDefense();

        attackTurn?.SetPaused(false);
        defenseTurn?.SetPaused(false);
        attackTurnRenderer?.SetPaused(false);

        NoteRenderer.Instance?.ClearGhostDisappearAnimations();
        resultPanelUI?.HideAll();
        sanitySystem?.SetSinglePlayerMode(isSinglePlayer);
        sanitySystem?.ResetSanity();
        scoreSystem?.ResetForNewMatch(isSinglePlayer);
        hud?.SetP2StatsVisible(!isSinglePlayer);
        hud?.SetComboVisible(!isSinglePlayer);
        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        p1DefenseJudgmentLabel?.ClearJudgment();
        p2DefenseJudgmentLabel?.ClearJudgment();

        phaseIndex = 0;
        currentRoundIndex = 0;
        lastSurpriseEventPreparePhaseIndex = -1;
        laneController?.SetMode(timeSignatureMode);
        hud?.SetP2Mode(timeSignatureMode);
        attackTurnRenderer?.SetMode(timeSignatureMode);
        defenseTurn?.SetMode(timeSignatureMode);
        parallaxBackground?.ApplyRound(0, animate: false);
        roundTransitionVideoPlayer?.PrepareClip(0);
        surpriseEventManager?.ResetForNewGame(sessionSeed);

        ApplyCurrentBpm(scheduleBgm: false);
        currentTurnDuration = GetCurrentTurnDuration();

        var net = NetworkManager.Instance;
        double rhythmStart = freshRhythmStart > 0
            ? freshRhythmStart
            : (net?.LocalGameStartDspTime ?? AudioSettings.dspTime);
        freshRhythmStart = -1.0;

        RhythmClock.Instance?.StartClock(rhythmStart);

        nextPhaseDspTime = rhythmStart + GetGameStartDelaySeconds();
        currentState     = GameState.TURN_CHANGE;
        attackerPlayerId = net?.FirstAttackerId ?? 1;

        // 첫 공격 phase 시작 시점에 현재 라운드 BGM을 맞춰 예약한다.
        ScheduleCurrentCoreLoopBgm(nextPhaseDspTime);

        // BGM 시작 후 introTurns 턴만큼 대기 — 카메라 중앙, 입력 차단.
        double introDuration = GetCurrentTurnDuration() * 2.0 * GetCurrentIntroTurns();
        RoundSetting startSetting = GetCurrentRoundSetting();
        if (startSetting != null)
            SoundManager.Instance?.PlaySfxScheduled(startSetting.roundUpSfx, nextPhaseDspTime);
        if (introDuration > 0.0)
        {
            introDialogueController?.StartIntro(nextPhaseDspTime);
            gameCamera?.SetCenterView();
            nextPhaseDspTime += introDuration;
        }
    }

    /// <summary>
    /// 현재 게임 상태에 따라 noteType 입력을 공격/방어 턴으로 전달한다.
    /// 설정창이 열려 있을 때는 게임 입력을 막아 UI 조작과 충돌하지 않게 한다.
    /// </summary>
    public void OnTap(NoteType noteType)
    {
        if (settingsWindowController != null && settingsWindowController.IsOpen)
        {
            return;
        }

        if (isSinglePlayer &&
            ((currentState == GameState.ATTACK && attackerPlayerId == 2) ||
             (currentState == GameState.DEFENSE && attackerPlayerId == 1)))
            return;

        if (currentState == GameState.ATTACK)
        {
            attackTurn.OnTap(noteType);
        }
        else if (currentState == GameState.DEFENSE)
        {
            bool isLocalDefender = NetworkManager.Instance == null || attackerPlayerId != myLocalPlayerId;

            if (isLocalDefender)
            {
                defenseTurn.OnTap(noteType);
            }
        }
    }

    /// <summary>
    /// HIGH 노트 키 입력. HUD 또는 Input 스크립트에서 호출.
    /// </summary>
    public void OnTapHigh() => OnTap(NoteType.HIGH);

    /// <summary>
    /// LOW 노트 키 입력. HUD 또는 Input 스크립트에서 호출.
    /// </summary>
    public void OnTapLow() => OnTap(NoteType.LOW);

    // ── DSP 페이즈 루프 ──────────────────────────────────────────────────────────

    private void AdvancePhase()
    {
        // 예정 시간이 끝나도 오프셋이 적용된 마지막 판정은 남아 있을 수 있다.
        // 판정이 완료된 뒤 이벤트 정리와 교신 성공 종료를 진행한다.
        bool isFinalDefenseEnd =
            phaseIndex % 2 == 0 &&
            ShouldEndByCommunicationSuccess(phaseIndex / 2);

        if (isFinalDefenseEnd && !CanFinishFinalDefense())
        {
            return;
        }
        
        // 직전 4박 페이즈에 적용된 기습 이벤트가 있었다면 여기서 복귀 처리
        surpriseEventManager?.EndActiveEvent();

        double thisPhaseStart = nextPhaseDspTime;
        bool   isAttackPhase  = (phaseIndex % 2 == 0);
        int    attackPhaseIdx = phaseIndex / 2;

        // 새 공격 phase로 넘어가기 직전, 직전 방어 phase 결과를 먼저 정리한다.
        // 예정된 모든 공격 턴과 그에 대한 방어 phase가 끝났다면 다음 공격을 시작하지 않고 교신 성공으로 종료한다.
        if (isAttackPhase)
        {
            PlayPendingRemoteDefenseResultSfx();

            // 관찰자(공격자 클라이언트)의 방어 결과 메시지: DSP 페이즈 루프 기준으로 표시
            bool isLocalAttacker = NetworkManager.Instance != null && attackerPlayerId == myLocalPlayerId;
            if (isLocalAttacker)
            {
                if (currentPhaseNoteCount == 0)
                {
                    string msg = randomMessageProvider?.GetDefenderPanelMessage(
                        currentAttackMessage, new Judgment[0], currentAttackSuccess) ?? "";
                    hud?.ShowInDefenderPanel(msg, GetAttackSide(attackerPlayerId));
                }
                else if (remoteJudgmentBuffer.Count > 0)
                {
                    string msg = randomMessageProvider?.GetDefenderPanelMessage(
                        currentAttackMessage, remoteJudgmentBuffer.ToArray(), currentAttackSuccess) ?? "";
                    hud?.ShowInDefenderPanel(msg, GetAttackSide(attackerPlayerId));
                    remoteJudgmentBuffer.Clear();
                }
            }

            if (ShouldEndByCommunicationSuccess(attackPhaseIdx))
            {
                EndGameByCommunicationSuccess(ShouldSendCommunicationSuccessPacket());
                return;
            }
        }

        if (isAttackPhase)
        {
            int nextRoundIndex = GetRoundIndexByAttackPhase(attackPhaseIdx);

            if (nextRoundIndex != currentRoundIndex)
            {
                // 전환 갭: 전 라운드 BPM 기준 2박(4분음표) = 8분음표 4개
                // ApplyCurrentBpm 전에 읽어야 전 라운드 클락 기준으로 계산된다.
                double gapDuration = RhythmClock.Instance != null
                    ? RhythmClock.Instance.GetNoteDuration() * 4.0
                    : 2.0 * (60.0 / Mathf.Max(1f, GetCurrentBpm()));

                SoundManager.Instance?.PlaySfxScheduled(SfxId.RoundChange, thisPhaseStart);

                int oldRoundIndex = currentRoundIndex;
                currentRoundIndex = nextRoundIndex;
                int newRoundIndex = currentRoundIndex;
                if (roundTransitionVideoPlayer != null)
                    roundTransitionVideoPlayer.TriggerTransition(oldRoundIndex,
                        () => parallaxBackground?.ApplyRound(newRoundIndex, animate: false));
                else
                    parallaxBackground?.ApplyRound(currentRoundIndex);
                ApplyCurrentBpm(scheduleBgm: false);

                double nextRoundStart = thisPhaseStart + gapDuration;
                ScheduleCurrentCoreLoopBgm(nextRoundStart, stopAt: thisPhaseStart);

                RoundSetting nextSetting = GetCurrentRoundSetting();
                if (nextSetting != null)
                    SoundManager.Instance?.PlaySfxScheduled(nextSetting.roundUpSfx, nextRoundStart);

                // BGM 시작 후 introTurns 턴만큼 추가 대기 — 카메라 중앙, 입력 차단.
                double introDuration = GetCurrentTurnDuration() * 2.0 * GetCurrentIntroTurns();
                gameCamera?.SetCenterView();
                nextPhaseDspTime = nextRoundStart + introDuration;
                hud?.ClearJudgments();
                hud?.ClearAttackProgress();
                if (profilePlayers != null)
                    foreach (var p in profilePlayers)
                        p?.PlayRepeat("success", 2);
                // phaseIndex를 증가시키지 않고 리턴 — 인트로 후 동일 phaseIndex로 재진입해 attack phase 시작
                return;
            }

            currentTurnDuration     = GetCurrentTurnDuration();
            localAttackStartDspTime = thisPhaseStart;
            attackerPlayerId        = GetAttackerForPhase(attackPhaseIdx);
        }

        nextPhaseDspTime = thisPhaseStart + currentTurnDuration;

        if (isAttackPhase)
            StartAttackPhase(thisPhaseStart, attackPhaseIdx);
        else
            StartDefensePhase(thisPhaseStart);

        // 실제 공격/방어 4박 페이즈가 시작됐으므로 이벤트 적용을 시작한다.
        surpriseEventManager?.BeginActiveEventPhase();

        phaseIndex++;
    }

    private int GetAttackerForPhase(int attackPhaseIdx)
    {
        int first = NetworkManager.Instance?.FirstAttackerId ?? 1;
        int other = (first == 1) ? 2 : 1;
        return (attackPhaseIdx % 2 == 0) ? first : other;
    }

    private double GetCurrentTurnDuration()
    {
        if (RhythmClock.Instance == null) return 2.0;
        int notes = GetCurrentRoundSetting()?.notesPerTurn ?? 8;
        return RhythmClock.Instance.GetNoteDuration() * notes;
    }

    private System.Random GetSharedRng(int attackPhaseIdx)
    {
        int baseSeed = sessionSeed;
        int seed = unchecked(baseSeed + attackPhaseIdx * 997);
        return new System.Random(seed);
    }

    private void PrepareBotAttackPatterns()
    {
        botAttackPatterns.Clear();
        if (!isSinglePlayer) return;

        int botAttackTurns = 0;
        for (int i = 0; i < GetTotalPlannedAttackTurnCount(); i++)
            if (GetAttackerForPhase(i) == 2) botAttackTurns++;

        var rng = new System.Random(System.Guid.NewGuid().GetHashCode());
        var settings = ActiveRoundSettings;
        foreach (RoundSetting setting in settings)
        {
            int slots = setting.notesPerTurn;
            int maxPlayable = slots - 1;
            int minCount = Mathf.Min(Mathf.Clamp(setting.minTargetNoteCount, NoteCountGenerator.MinAllowedNoteCount, NoteCountGenerator.MaxAllowedNoteCount), maxPlayable);
            int maxCount = Mathf.Min(Mathf.Clamp(setting.maxTargetNoteCount, minCount, NoteCountGenerator.MaxAllowedNoteCount), maxPlayable);
            for (int count = minCount; count <= maxCount; count++)
            {
                var key = (slots, count);
                if (botAttackPatterns.ContainsKey(key)) continue;

                var patterns = new Queue<BotAttackPattern>();
                for (int turn = 0; turn < botAttackTurns; turn++)
                    patterns.Enqueue(CreateBotAttackPattern(rng, maxPlayable, count));
                botAttackPatterns.Add(key, patterns);
            }
        }
    }

    private static BotAttackPattern CreateBotAttackPattern(System.Random rng, int maxSlot, int count)
    {
        var candidates = new int[maxSlot];
        for (int i = 0; i < maxSlot; i++) candidates[i] = i + 1;

        // 필요한 개수만 부분 셔플해 같은 슬롯이 중복 선택되지 않게 한다.
        var steps = new int[count];
        for (int i = 0; i < count; i++)
        {
            int selected = rng.Next(i, maxSlot);
            (candidates[i], candidates[selected]) = (candidates[selected], candidates[i]);
            steps[i] = candidates[i];
        }
        System.Array.Sort(steps);

        var types = new NoteType[count];
        for (int i = 0; i < count; i++)
            types[i] = rng.Next(2) == 0 ? NoteType.HIGH : NoteType.LOW;

        return new BotAttackPattern { Steps = steps, Types = types };
    }

    // ── Attack Phase ─────────────────────────────────────────────────────────────

    private void StartAttackPhase(double phaseStartDspTime, int attackPhaseIdx)
    {
        noteTypeByNoteId.Clear();

        currentState = GameState.ATTACK;
        AttackSide attackerSide = GetAttackSide(attackerPlayerId);

        attackTurnRenderer?.ClearAll();
        hud?.ClearJudgments();
        hud?.ClearAttackProgress();
        p1DefenseJudgmentLabel?.ClearJudgment();
        p2DefenseJudgmentLabel?.ClearJudgment();
        hud?.SetTurnOwner(attackerPlayerId);
        gameCamera?.SetAttackView(attackerSide);

        if (!isSinglePlayer)
            TryPrepareDefensePreludeForCurrentAttack(phaseStartDspTime, attackPhaseIdx);

        var rng = GetSharedRng(attackPhaseIdx);
        RoundSetting setting = GetRoundSettingByAttackPhase(attackPhaseIdx);

        // notesPerTurn - 1 = 이 턴에서 실제로 입력 가능한 최대 스텝 수.
        // (step 0은 공격 시작 경계라 제외, step notesPerTurn은 공격 종료 경계라 제외)
        int maxPlayable = (setting?.notesPerTurn ?? 8) - 1;

        var activeEvent = surpriseEventManager?.ActiveEvent;
        if (activeEvent != null &&
            activeEvent.eventId == SurpriseEventId.EVT_ATK_01_IncompleteTransmission &&
            activeEvent.targetPlayerId == attackerPlayerId)
        {
            var handler = surpriseEventManager.GetComponentInChildren<Atk01SurpriseEventHandler>(true);
            if (handler != null)
                maxPlayable = Mathf.Min(maxPlayable, handler.GetMaximumNoteCount(timeSignatureMode));
        }

        int noteCount = setting == null
            ? noteCountGenerator.CreateRandomNoteCount(rng, maxPlayable)
            : noteCountGenerator.CreateRandomNoteCount(
                rng, setting.minTargetNoteCount, setting.maxTargetNoteCount, maxPlayable);
        string msg = randomMessageProvider.GetRandomMessage(noteCount, rng);
        currentAttackMessage = msg;

        if (isSinglePlayer)
        {
            currentTargetNoteCount = noteCount;
            TryPrepareDefensePreludeForCurrentAttack(phaseStartDspTime, attackPhaseIdx);
        }

        bool isLocalAttacker = (attackerPlayerId == myLocalPlayerId ||
                                NetworkManager.Instance == null);

        int notesPerTurn = setting?.notesPerTurn ?? 8;

        if (isLocalAttacker)
        {
            if (isSinglePlayer && attackerPlayerId == 2)
            {
                BotAttackPattern pattern = botAttackPatterns[(notesPerTurn, noteCount)].Dequeue();
                attackTurn.StartOpponentAttackDemo(
                    msg, pattern.Types, pattern.Steps, phaseStartDspTime, notesPerTurn);
            }
            else
            {
                attackTurn.StartLocalPlayerAttack(attackerSide, noteCount, msg, phaseStartDspTime, notesPerTurn);
            }
            hud?.UpdateAttackProgress(0, noteCount);
        }
        else
        {
            currentTargetNoteCount   = noteCount;
            currentReceivedNoteCount = 0;
            hud?.UpdateAttackProgress(0, noteCount);

            defenseTurn?.PrepareForIncomingAttack(attackerSide, currentTurnDuration);
            attackTurnRenderer?.BeginAttackVisual(attackerSide, phaseStartDspTime,
                currentTurnDuration, noteCount);
        }
    }

    // ── Defense Phase ─────────────────────────────────────────────────────────────

    private void StartDefensePhase(double phaseStartDspTime)
    {
        currentJudgmentIndex = 0;
        // 유령 변환 패킷이 로컬 페이즈 전환보다 먼저 도착한 경우도 집계한다.
        if (NetworkManager.Instance != null && attackerPlayerId == myLocalPlayerId)
            foreach (Judgment result in remoteJudgmentBuffer)
                if (result == Judgment.SKIPPED) currentJudgmentIndex++;
        defendingMessage = currentAttackMessage;
        currentDefenderPlayerId = GetDefenderPlayerId();

        AttackSide attackerSide = GetAttackSide(attackerPlayerId);
        hud?.SetTurnOwner(GetDefenderPlayerId());
        gameCamera?.SetDefenseView(attackerSide);
        attackTurnRenderer?.StopLine();

        float judgeLineX   = attackTurnRenderer?.GetJudgeLineX(attackerSide) ?? 0f;
        float attackStartX = attackTurnRenderer?.GetStartX(attackerSide) ?? 5f;
        float attackEndX   = attackTurnRenderer?.GetEndX(attackerSide) ?? -5f;

        bool isLocalAttacker = (attackerPlayerId == myLocalPlayerId);
        bool isNetworkMode   = NetworkManager.Instance != null;

        currentState = GameState.DEFENSE;

        if (!isLocalAttacker && isNetworkMode)
        {
            bool remoteAttackSuccess = currentReceivedNoteCount == currentTargetNoteCount;
            currentAttackSuccess = remoteAttackSuccess;
            PlayTurnResultSfx(remoteAttackSuccess);

            // 방어 판정보다 먼저 공격자 콤보를 리셋해야 공동 콤보 순서가 맞는다.
            if (!remoteAttackSuccess)
                scoreSystem?.RecordAttackTurnMismatch(attackerPlayerId);

            remoteJudgmentBuffer.Clear();

            defenseTurn?.BeginTransfer(judgeLineX, attackStartX, attackEndX,
                currentTurnDuration, NetworkManager.Instance, phaseStartDspTime);
        }
        else if (isLocalAttacker && isNetworkMode)
        {
            // 공격자 관찰 뷰: 렌더링만 시작, 판정 없음
            // HandleAttackEnded보다 늦게 실행됐으면 여기서 바로 시작, 아니면 HandleAttackEnded가 처리
            BeginAttackerObserverTransfer();
        }
        else
        {
            BeginLocalDefense();  // lastLocalAttackResult이 이미 세팅돼 있으면 즉시 시작, 아니면 HandleAttackEnded 쪽이 처리
        }

    }

    /// <summary>
    /// DEF_02처럼 방어 페이즈 전에 선행 연출이 필요한 이벤트를 위해,
    /// 현재 공격 페이즈 시작 시점에 다음 방어 이벤트를 미리 예약한다.
    /// 공식 진입 토스트와 적용은 기존 TryEnterSurpriseEventBeforeNextPhase / BeginActiveEventPhase 흐름을 따른다.
    /// </summary>
    private void TryPrepareDefensePreludeForCurrentAttack(double attackPhaseStartDspTime, int attackPhaseIdx)
    {
        if (surpriseEventManager == null)
        {
            return;
        }

        if (surpriseEventManager.HasActiveEvent || surpriseEventManager.HasPreparedEvent)
        {
            return;
        }

        double defensePhaseStartDspTime = attackPhaseStartDspTime + currentTurnDuration;
        int defenderPlayerId = GetOtherPlayerId(attackerPlayerId);

        bool isExcludedTransition =
            IsSurpriseEventExcludedTransition(isAttackPhase: false, attackPhaseIdx);

        int remainingValidTransitions =
            CountRemainingValidTransitionsIncludingCurrent(phaseIndex + 1);

        bool prepared = surpriseEventManager.TryPrepareEvent(
            SurpriseEventPhase.Defense,
            defenderPlayerId,
            defensePhaseStartDspTime,
            isExcludedTransition,
            remainingValidTransitions,
            isSinglePlayer ? currentTargetNoteCount : null
        );

        if (prepared)
        {
            surpriseEventManager.BeginPreparedEventPrelude();
        }
    }

    // AttackTurn.Update()와 GameManager.Update() 실행 순서에 무관하게 defenseTurn.Begin()을 정확히 한 번 호출한다.
    private void BeginLocalDefense()
    {
        if (!lastLocalAttackResult.HasValue) return;

        AttackSide attackerSide = GetAttackSide(attackerPlayerId);
        float judgeLineX   = attackTurnRenderer?.GetJudgeLineX(attackerSide) ?? 0f;
        float attackStartX = attackTurnRenderer?.GetStartX(attackerSide) ?? 5f;
        float attackEndX   = attackTurnRenderer?.GetEndX(attackerSide) ?? -5f;

        defenseTurn?.Begin(
            lastLocalAttackResult.Value.Notes,
            judgeLineX, attackStartX, attackEndX,
            currentTurnDuration,
            isAiDefense: isSinglePlayer && attackerPlayerId == 1,
            networkManager: null,
            playAiHitSfx: isSinglePlayer && attackerPlayerId == 1,
            remoteAttackStartDspTime: localAttackStartDspTime  // 로컬 모드: DSP 페이즈 루프 기준 정확한 이론 시작 시각
        );
        lastLocalAttackResult = null;
    }

    // 네트워크 공격자 클라이언트에서 방어 페이즈 전환 시 노트 이동 렌더링만 시작한다.
    // AttackTurn.Update()와 GameManager.Update() 실행 순서에 무관하게 정확히 한 번 호출된다.
    private void BeginAttackerObserverTransfer()
    {
        if (!lastLocalAttackResult.HasValue) return;

        var notes = lastLocalAttackResult.Value.Notes;
        lastLocalAttackResult = null;

        if (notes == null || notes.Count == 0) return;

        AttackSide attackerSide = GetAttackSide(attackerPlayerId);
        float judgeLineX   = attackTurnRenderer?.GetJudgeLineX(attackerSide) ?? 0f;
        float attackStartX = attackTurnRenderer?.GetStartX(attackerSide) ?? 5f;
        float attackEndX   = attackTurnRenderer?.GetEndX(attackerSide) ?? -5f;

        double firstRelativeTime = double.MaxValue;
        foreach (var n in notes)
            if (n.noteRelativeTime < firstRelativeTime) firstRelativeTime = n.noteRelativeTime;

        float firstInitialX = Mathf.Lerp(attackStartX, attackEndX,
            (float)(firstRelativeTime / System.Math.Max(0.01, currentTurnDuration)));
        float transferSpeed = firstRelativeTime > 0.0
            ? Mathf.Abs(judgeLineX - firstInitialX) / (float)firstRelativeTime
            : 5f;

        double defenseStartDspTime = localAttackStartDspTime + currentTurnDuration;
        foreach (var n in notes)
            attackTurnRenderer?.SetNoteJudgeTime(n.noteId, defenseStartDspTime + n.noteRelativeTime);

        attackTurnRenderer?.StartTransfer(judgeLineX, transferSpeed);
    }

    // ── Attack/Defense Event Handlers ─────────────────────────────────────────────

    /// <summary>
    /// 공격 구간 밖 입력 또는 박자 이탈 시 즉각 정신력 패널티를 적용한다.
    /// </summary>
    private void HandleAttackBadTimingInput()
    {
        if (sanitySystem == null) return;
        int penalty = sanitySystem.BadTimingInputPenalty;
        sanitySystem.ApplyDirect(attackerPlayerId, penalty);
        if (NetworkManager.Instance != null && penalty > 0)
        {
            byte targetId = (byte)attackerPlayerId;
            NetworkManager.Instance.Send(w => PacketSerializer.WriteSanityChange(w, targetId, penalty));
        }
    }

    /// <summary>
    /// 공격 턴 종료 시 공격자 패널티를 적용하고 네트워크 모드에서 관찰 뷰 렌더링을 시작한다.
    /// 공격자의 정신력이 0이 되는 경우 게임 종료 처리는 SanitySystem.OnPlayerDefeated 이벤트가 담당한다.
    /// </summary>
    private void HandleAttackEnded(AttackResult attackResult)
    {
        if (currentState == GameState.END) return;

        RegisterNoteTypes(attackResult.Notes);

        bool attackSuccess = IsAttackTurnSuccess(attackResult);
        currentAttackSuccess = attackSuccess;
        PlayTurnResultSfx(attackSuccess);

        currentPhaseNoteCount = attackResult.Notes.Count;

        AttackSide attackerSide = GetAttackSide(attackerPlayerId);

        // 정신력이 0이 되면 ApplyAttackResult 안에서 결과가 바로 확정되므로 콤보 리셋을 먼저 기록한다.
        if (attackerPlayerId == myLocalPlayerId && !attackSuccess)
            scoreSystem?.RecordAttackTurnMismatch(attackerPlayerId);

        sanitySystem?.ApplyAttackResult(attackerPlayerId, attackResult);
        lastLocalAttackResult = attackResult;

        // DSP 루프가 먼저 defense phase를 시작했고 이쪽이 늦게 실행된 경우 여기서 Begin() 호출
        if (NetworkManager.Instance == null && currentState == GameState.DEFENSE)
            BeginLocalDefense();

        if (NetworkManager.Instance != null)
        {
            int penalty = sanitySystem?.CalculateAttackPenalty(attackResult) ?? 0;
            if (penalty > 0)
            {
                byte targetId = (byte)attackerPlayerId;
                NetworkManager.Instance.Send(w =>
                    PacketSerializer.WriteSanityChange(w, targetId, penalty));
            }
        }

        if (currentState == GameState.END) return;

        // 네트워크 공격자: JUDGMENT 패킷 수신 대기 및 관찰 뷰 전환
        if (NetworkManager.Instance != null && attackerPlayerId == myLocalPlayerId)
        {
            remoteDefenseMissCount = 0;
            isWaitingRemoteDefenseResult = true;

            // StartDefensePhase보다 늦게 실행됐으면 여기서 바로 렌더링 시작
            if (currentState == GameState.DEFENSE)
                BeginAttackerObserverTransfer();
        }
    }

    /// <summary>
    /// 실제 방어자의 노트 판정 결과를 처리한다.
    /// MISS일 경우 방어자의 정신력을 감소시키고 SANITY_CHANGE를 전송한다.
    /// </summary>
    private void HandleJudgment(Judgment judgment)
    {
        if (currentState == GameState.END) return;

        if (judgment == Judgment.SKIPPED)
        {
            currentJudgmentIndex++;
            return;
        }

        AttackSide attackerSide = GetAttackSide(attackerPlayerId);
        hud?.ShowJudgment(judgment, attackerSide);
        GetDefenseLabel(GetDefenderPlayerId())?.ShowJudgment(judgment);

        if (judgment != Judgment.MISS)
            hud?.SetStarSuccess(defenseTurn.LastJudgedOriginalIndex);

        if (currentDefenderPlayerId == myLocalPlayerId)
            scoreSystem?.RecordDefenseJudgment(currentDefenderPlayerId, judgment);

        currentJudgmentIndex++;

        if (judgment != Judgment.MISS) return;

        int defenderPlayerId = GetDefenderPlayerId();
        int penalty = sanitySystem?.ApplyDefenseMiss(defenderPlayerId) ?? 0;

        if (NetworkManager.Instance != null && penalty > 0)
        {
            byte targetId = (byte)defenderPlayerId;
            NetworkManager.Instance.Send(w =>
                PacketSerializer.WriteSanityChange(w, targetId, penalty));
        }
    }

    /// <summary>
    /// 방어 턴 종료 이벤트를 처리한다.
    /// DSP 페이즈 루프가 다음 phase를 자동으로 시작하므로 턴 전환은 하지 않는다.
    /// 실제 방어자인 경우 방어 성공/실패 효과음만 재생한다.
    /// </summary>
    private void HandleDefenseEnded(DefenseResult result)
    {
        if (currentState == GameState.END) return;

        bool defenseSuccess = IsDefenseTurnSuccess(result);
        PlayTurnResultSfx(defenseSuccess);

        Judgment[] judgments = result.Judgments ?? new Judgment[0];
        string msg = randomMessageProvider?.GetDefenderPanelMessage(
            defendingMessage, judgments, currentAttackSuccess) ?? "";
        if (currentDefenderPlayerId == 1)
            hud?.ShowP1PanelMessage(msg);
        else
            hud?.ShowP2PanelMessage(msg);

    }

    // ── Network Event Handlers ────────────────────────────────────────────────────

    /// <summary>
    /// 원격 공격자가 생성한 노트 패킷을 처리한다.
    /// 노트 타입을 캐시에 저장하고, 상대 공격 성공 입력음으로 HitHigh/HitLow를 재생한다.
    /// </summary>
    private void HandleNetworkNoteCreated(NoteCreatedPacket packet)
    {   
        if (currentState == GameState.END) return;

        defenseTurn?.OnNoteReceived(packet, localAttackStartDspTime + currentTurnDuration);

        RegisterNoteType(packet.noteId, packet.noteType);

        currentReceivedNoteCount++;

        if (currentTargetNoteCount > 0)
        {
            hud?.UpdateAttackProgress(currentReceivedNoteCount, currentTargetNoteCount);
            scoreSystem?.RecordAttackInput(attackerPlayerId, true, currentReceivedNoteCount <= currentTargetNoteCount);
        }

        PlayHitResultSfx(packet.noteType, true);
    }

    /// <summary>
    /// 상대 클라이언트에서 전송한 SANITY_CHANGE 패킷을 처리한다.
    /// </summary>
    private void HandleNetworkSanityChange(SanityChangePacket packet)
    {
        if (currentState == GameState.END) return;
        isApplyingRemoteGameState = true;
        try
        {
            sanitySystem?.ApplyDirect(packet.targetPlayerId, packet.amount);
        }
        finally
        {
            isApplyingRemoteGameState = false;
        }
    }

    /// <summary>
    /// 상대 클라이언트에서 받은 판정 패킷을 처리한다.
    /// JUDGMENT는 시각 동기화 전용 — 정신력 처리 없음 (SANITY_CHANGE가 별도 처리).
    /// </summary>
    private void HandleNetworkJudgment(JudgmentPacket packet)
    {
        if (currentState == GameState.END) return;

        Judgment judgment = (Judgment)packet.judgment;
        if (judgment == Judgment.SKIPPED)
        {
            while (remoteJudgmentBuffer.Count <= packet.noteId)
                remoteJudgmentBuffer.Add(Judgment.MISS);
            if (remoteJudgmentBuffer[packet.noteId] == Judgment.SKIPPED) return;
            int ghostOrder = 0;
            foreach (Judgment result in remoteJudgmentBuffer)
                if (result == Judgment.SKIPPED) ghostOrder++;
            remoteJudgmentBuffer[packet.noteId] = Judgment.SKIPPED;
            currentJudgmentIndex++;
            attackTurnRenderer?.ConvertNoteToGhost(new GhostNoteData
            {
                noteId = packet.noteId,
                noteType = noteTypeByNoteId.TryGetValue(packet.noteId, out NoteType type) ? type : NoteType.HIGH
            }, 0.7f, ghostOrder * 0.12f);
            return;
        }
        // 유령 MISS(noteId -1): 시각 처리 없이 점수·콤보만 기록한다.
        if (packet.noteId == -1)
        {
            scoreSystem?.RecordDefenseJudgment(currentDefenderPlayerId, judgment);
            return;
        }

        AttackSide attackerSide = GetAttackSide(attackerPlayerId);

        PlayHitResultSfxByNoteId(packet.noteId, judgment);

        // noteId 순서대로 버퍼 확장 후 판정 기록
        while (remoteJudgmentBuffer.Count <= packet.noteId)
            remoteJudgmentBuffer.Add(Judgment.MISS);
        remoteJudgmentBuffer[packet.noteId] = judgment;

        scoreSystem?.RecordDefenseJudgment(currentDefenderPlayerId, judgment);

        if (judgment == Judgment.MISS)
        {
            remoteDefenseMissCount++;
        }
        else
        {
            hud?.SetStarSuccess(packet.noteId);
        }
        currentJudgmentIndex++;

        // JUDGMENT는 시각 동기화 전용 — 정신력 처리 없음 (SANITY_CHANGE가 별도 처리)
        // 관찰자 메시지는 AdvancePhase에서 remoteJudgmentBuffer로 표시
        // 상대가 타격한 경우에만 관찰 화면에서도 즉시 제거한다.
        // 자동 MISS인 노트는 레인 끝까지 이동한다.
        if (packet.wasHit)
        {
            attackTurnRenderer?.RemoveNote(packet.noteId); // 공격자 관찰 뷰에서 판정된 노트 제거
        }
        hud?.ShowJudgment(judgment, attackerSide);
        GetDefenseLabel(GetDefenderPlayerId())?.ShowJudgment(judgment);

        if (judgment != Judgment.MISS && attackTurnRenderer != null
            && noteTypeByNoteId.TryGetValue(packet.noteId, out NoteType hitNoteType))
        {
            HitEffectSpawner.Instance?.Play(hitNoteType, attackTurnRenderer.GetTransferJudgeLineWorldPos(), judgment == Judgment.PERFECT);
        }
    }

    /// <summary>
    /// 특정 플레이어의 정신력이 0이 되어 게임이 종료되었을 때 호출된다.
    /// 내 화면에는 localPlayerId 기준으로 승리/패배 패널을 표시하고,
    /// 내가 직접 감지한 종료라면 상대에게 GAME_END 패킷을 전송한다.
    /// </summary>
    private void HandlePlayerDefeated(int defeatedPlayerId)
    {
        bool shouldSendNetworkPacket =
            NetworkManager.Instance != null &&
            !isApplyingRemoteGameState;

        EndGameByDefeatedPlayer(defeatedPlayerId, shouldSendNetworkPacket);
    }

    /// <summary>
    /// 상대의 게임 종료 패킷을 처리한다.
    /// 교신 성공인 경우 내 마지막 방어 판정이 끝난 뒤 종료한다.
    /// </summary>
    private void HandleNetworkGameEnd(GameEndPacket packet)
    {
        if (currentState == GameState.END)
        {
            return;
        }

        switch (packet.reason)
        {
            case GameEndReason.PlayerDefeated:
                EndGameByDefeatedPlayer(
                    packet.defeatedPlayerId,
                    shouldSendNetworkPacket: false);
                break;

            case GameEndReason.CommunicationSuccess:
                if (!CanFinishFinalDefense())
                {
                    pendingRemoteCommunicationSuccess = true;
                    return;
                }

                EndGameByCommunicationSuccess(
                    shouldSendNetworkPacket: false);
                break;
        }
    }

    /// <summary>
    /// 상대방 연결이 예기치 않게 끊어졌을 때 호출.
    /// </summary>
    private void HandleNetworkDisconnected()
    {
        if (currentState == GameState.END) return;
        currentState = GameState.END;

        introDialogueController?.Pause();
        attackTurn?.SetPaused(true);
        defenseTurn?.SetPaused(true);
        attackTurnRenderer?.SetPaused(true);

        Debug.Log("GameManager: 상대방 연결 끊김");
    }

    // ── AttackTurn 이벤트 포워딩 ──────────────────────────────────────────────────

    /// <summary>
    /// AttackTurn에서 선택된 공격 메시지를 HUD에 표시한다.
    /// </summary>
    private void HandleAttackMessageSelected(string message, int noteCount)
    {
        currentAttackMessage = message;
    }

    /// <summary>
    /// AttackTurn의 노트 생성 진행도를 HUD의 별 UI에 반영한다.
    /// </summary>
    private void HandleAttackProgressChanged(int actualCount, int targetCount)
    {
        if (hud == null) return;

        hud.UpdateAttackProgress(actualCount, targetCount);
    }

    // ── ScoreSystem 이벤트 ────────────────────────────────────────────────────────

    private void HandleAttackInputJudged(bool noteCreated, bool withinTarget)
    {
        scoreSystem?.RecordAttackInput(attackerPlayerId, noteCreated, withinTarget);
    }

    private void HandleComboChanged(int hudCombo)
    {
        hud?.SetCombo(hudCombo);
    }

    private void HandleScoreChanged(int p1, int p2)
    {
        hud?.UpdateScores(p1, p2);
    }

    private void HandlePersonalComboChanged(int p1Combo, int p2Combo)
    {
        hud?.UpdatePersonalCombos(p1Combo, p2Combo);
    }

    // ── SanitySystem 이벤트 ───────────────────────────────────────────────────────

    /// <summary>
    /// SanitySystem의 정신력 변경 이벤트를 HUD에 반영한다.
    /// </summary>
    private void HandleSanityChanged(int p1Sanity, int p2Sanity, int maxSanity)
    {
        if (hud == null) return;
        hud.UpdateSanity(p1Sanity, p2Sanity, maxSanity);
    }

    // ── Game End ─────────────────────────────────────────────────────────────────

    private void EndGameByDefeatedPlayer(
    int defeatedPlayerId,
    bool shouldSendNetworkPacket)
    {
        if (currentState == GameState.END)
        {
            return;
        }

        GameResultType resultType = defeatedPlayerId == 1
            ? GameResultType.P2Win
            : GameResultType.P1Win;

        RecordPendingRemoteAttackMismatch(defeatedPlayerId);
        PrepareGameEndPresentation(resultType);

        if (shouldSendNetworkPacket && NetworkManager.Instance != null)
        {
            StartCoroutine(SendGameEndAfterJudgment(
                GameEndReason.PlayerDefeated,
                defeatedPlayerId));
        }

        gameEndCoroutine =
            StartCoroutine(PlayGameEndPresentation());

        Debug.Log(
            $"Game End / P{defeatedPlayerId} sanity depleted. " +
            $"Result: {resultType}");
    }

    /// <summary>
    /// 상대 공격이 목표 수 불일치로 끝나 상대가 패배했는데 내 화면은 아직 수비 페이즈로 넘어가지 않은 경우,
    /// StartDefensePhase에서 하던 콤보 리셋을 결과 확정 전에 대신 기록한다.
    /// </summary>
    private void RecordPendingRemoteAttackMismatch(int defeatedPlayerId)
    {
        if (NetworkManager.Instance == null || currentState != GameState.ATTACK) return;
        if (attackerPlayerId == myLocalPlayerId || defeatedPlayerId != attackerPlayerId) return;
        if (currentReceivedNoteCount == currentTargetNoteCount) return;

        // 공격 도중의 박자 이탈 패배는 콤보를 끊지 않으므로 공격 구간이 끝난 시점에만 적용한다.
        double attackEndDspTime = localAttackStartDspTime + currentTurnDuration;
        if (AudioSettings.dspTime < attackEndDspTime - remoteAttackEndToleranceSeconds) return;

        scoreSystem?.RecordAttackTurnMismatch(attackerPlayerId);
    }

    /// <summary>
    /// 양쪽 플레이어가 교신 성공 조건을 만족했을 때 호출한다.
    /// </summary>
    private void EndGameByCommunicationSuccess(
        bool shouldSendNetworkPacket)
    {
        if (currentState == GameState.END)
        {
            return;
        }

        PrepareGameEndPresentation(
            GameResultType.CommunicationSuccess);

        if (shouldSendNetworkPacket && NetworkManager.Instance != null)
        {
            StartCoroutine(SendGameEndAfterJudgment(
                GameEndReason.CommunicationSuccess,
                defeatedPlayerId: 0));
        }

        gameEndCoroutine = StartCoroutine(
            PlayGameEndPresentation());

        Debug.Log("Game End / Communication Success.");
    }

    /// <summary>
    /// 메인루프 진행 중 재시작 또는 로비 이동을 위해 현재 게임 진행 상태를 정리한다.
    /// 씬을 다시 로드하기 직전에 호출한다.
    /// </summary>
    public void StopCurrentMainLoopForSceneChange()
    {   
        ResetGameEndPresentation();

        NoteRenderer.Instance?.ClearGhostDisappearAnimations();
        currentState = GameState.END;
        nextPhaseDspTime = double.MaxValue;

        phaseIndex = 0;
        currentRoundIndex = 0;
        lastSurpriseEventPreparePhaseIndex = -1;

        currentTargetNoteCount = 0;
        currentReceivedNoteCount = 0;
        remoteDefenseMissCount = 0;
        isWaitingRemoteDefenseResult = false;

        currentAttackMessage = "";
        defendingMessage = "";
        currentAttackSuccess = false;
        currentJudgmentIndex = 0;
        currentPhaseNoteCount = 0;
        isApplyingRemoteGameState = false;

        noteTypeByNoteId.Clear();
        remoteJudgmentBuffer.Clear();
        lastLocalAttackResult = null;

        attackTurn?.CancelAttack();
        defenseTurn?.CancelDefense();

        attackTurnRenderer?.ClearAll();

        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        hud?.ClearPanelMessages();

        p1DefenseJudgmentLabel?.ClearJudgment();
        p2DefenseJudgmentLabel?.ClearJudgment();

        surpriseEventManager?.ResetForNewGame(sessionSeed);
        resultPanelUI?.HideAll();

        SoundManager.Instance?.StopBgm();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────────

    private RoundSetting[] ActiveRoundSettings
    {
        get
        {
            if (timeSignatureMode == TimeSignatureMode.ThreeFour)
            {
                if (roundSettings34 != null && roundSettings34.Length > 0)
                    return roundSettings34;
                Debug.LogWarning("GameManager: roundSettings34가 비어 있어 roundSettings44로 대체합니다.");
            }
            return roundSettings44;
        }
    }

    /// <summary>
    /// 현재 공격자의 반대 플레이어를 방어자로 반환한다.
    /// P1이 공격 중이면 P2가 방어자, P2가 공격 중이면 P1이 방어자다.
    /// </summary>
    private int GetDefenderPlayerId()
    {
        return (attackerPlayerId == 1) ? 2 : 1;
    }

    /// <summary>
    /// 플레이어 ID를 HUD와 Renderer에서 사용하는 AttackSide 값으로 변환한다.
    /// </summary>
    private AttackSide GetAttackSide(int playerId)
    {
        return playerId == 1 ? AttackSide.P1 : AttackSide.P2;
    }

    /// <summary>
    /// 현재 라운드 설정에 맞는 BPM을 RhythmClock과 HUD에 적용한다.
    /// 필요하면 SoundManager에 현재 BPM의 코어 루프 BGM 전환도 요청한다.
    /// </summary>
    private void ApplyCurrentBpm(bool scheduleBgm = true)
    {
        RoundSetting setting = GetCurrentRoundSetting();

        if (setting == null)
        {
            Debug.LogWarning("GameManager: RoundSetting이 비어 있습니다.");
            return;
        }

        float bpm = Mathf.Max(1f, setting.bpm);

        RhythmClock.Instance?.SetBpm(bpm);
        hud?.UpdateBpm(bpm);

        // 3/4 모드면 3박, 4/4 모드면 4박 단위로 대사 줄 간격을 맞춘다.
        bool isThreeFour = timeSignatureMode == TimeSignatureMode.ThreeFour;
        int beatsPerLine = isThreeFour ? 3 : 4;
        introDialogueController?.SetBeatsPerLine(beatsPerLine);
        introDialogueController?.SetThreeFourMode(isThreeFour);
        introDialogueController?.SetSinglePlayerMode(isSinglePlayer);

        if (scheduleBgm)
        {
            double scheduleTime = AudioSettings.dspTime + bpmChangeBgmLeadTime;
            ScheduleCurrentCoreLoopBgm(scheduleTime);
        }

        Debug.Log($"Round Applied / round:{setting.roundName}, index:{currentRoundIndex}, bpm:{bpm}");
    }

    /// <summary>
    /// 인스펙터 체크박스 설정에 따라 첫 턴 시작 전 대기 시간을 초 단위로 계산한다.
    /// ms 체크박스와 beat 체크박스가 모두 켜져 있으면 두 값을 더해서 사용한다.
    /// 둘 다 꺼져 있으면 0초를 반환한다.
    /// </summary>
    private double GetGameStartDelaySeconds()
    {
        double delaySeconds = 0.0;

        if (useMillisecondStartDelay)
        {
            delaySeconds += Mathf.Max(0, gameStartDelayMs) / 1000.0;
        }

        if (useBeatStartDelay)
        {
            delaySeconds += GetCurrentBeatDurationSeconds() * Mathf.Max(0, gameStartDelayBeats);
        }

        return delaySeconds;
    }

    /// <summary>
    /// 현재 라운드 BPM 기준으로 1박자의 길이를 초 단위로 반환한다.
    /// 게임 시작 딜레이를 beat 단위로 계산할 때 사용한다.
    /// </summary>
    private double GetCurrentBeatDurationSeconds()
    {
        float bpm = GetCurrentBpm();
        return 60.0 / Mathf.Max(1f, bpm);
    }

    /// <summary>
    /// 현재 라운드 설정의 introTurns를 반환한다.
    /// 인트로 구간(카메라 중앙 대기) 동안 게임플레이가 시작되지 않는 턴 수.
    /// </summary>
    private int GetCurrentIntroTurns()
    {
        return GetCurrentRoundSetting()?.introTurns ?? 0;
    }

    /// <summary>
    /// 현재 라운드 인덱스에 해당하는 RoundSetting을 반환한다.
    /// 라운드 설정이 비어 있으면 null을 반환한다.
    /// </summary>
    private RoundSetting GetCurrentRoundSetting()
    {
        var settings = ActiveRoundSettings;
        if (settings == null || settings.Length == 0) return null;
        int safeIndex = Mathf.Clamp(currentRoundIndex, 0, settings.Length - 1);
        return settings[safeIndex];
    }

    /// <summary>
    /// 공격 phase 인덱스를 기준으로 현재 라운드 인덱스를 계산한다.
    /// 라운드별 totalTurns를 누적해 해당 인덱스가 어느 라운드에 속하는지 판단한다.
    /// </summary>
    private int GetRoundIndexByAttackPhase(int attackPhaseIdx)
    {
        var settings = ActiveRoundSettings;
        if (settings == null || settings.Length == 0) return 0;

        int cumulative = 0;
        for (int i = 0; i < settings.Length; i++)
        {
            cumulative += Mathf.Max(1, settings[i].totalTurns - settings[i].introTurns);
            if (attackPhaseIdx < cumulative) return i;
        }
        return settings.Length - 1;
    }

    /// <summary>
    /// 모든 라운드의 totalTurns 합을 전체 예정 공격 턴 수로 반환한다.
    /// </summary>
    private int GetTotalPlannedAttackTurnCount()
    {
        var settings = ActiveRoundSettings;
        if (settings == null || settings.Length == 0) return 0;

        int total = 0;
        foreach (RoundSetting s in settings)
            total += Mathf.Max(1, s.totalTurns - s.introTurns);
        return total;
    }

    /// <summary>
    /// 정해진 모든 공격 턴과 그에 대한 방어 phase가 끝났는지 확인한다.
    /// attackPhaseIdx는 지금 새로 시작하려는 공격 phase 번호이므로,
    /// 전체 예정 공격 턴 수 이상이면 이전 방어 phase까지 끝난 상태로 본다.
    /// </summary>
    private bool ShouldEndByCommunicationSuccess(int attackPhaseIdx)
    {
        int totalPlannedAttackTurnCount = GetTotalPlannedAttackTurnCount();

        if (totalPlannedAttackTurnCount <= 0)
        {
            return false;
        }

        return attackPhaseIdx >= totalPlannedAttackTurnCount;
    }

    /// <summary>
    /// 교신 성공 GAME_END 패킷을 보낼지 결정한다.
    /// 양쪽 클라이언트가 같은 DSP phase 기준으로 동시에 교신 성공을 판단할 수 있으므로,
    /// 네트워크 중복 전송을 줄이기 위해 기본적으로 Host만 전송한다.
    /// </summary>
    private bool ShouldSendCommunicationSuccessPacket()
    {
        NetworkManager net = NetworkManager.Instance;

        if (net == null)
        {
            return false;
        }

        if (!onlyHostSendsCommunicationSuccessPacket)
        {
            return true;
        }

        return net.IsHost;
    }

    /// <summary>
    /// 공격 phase 인덱스를 기준으로 해당 phase에서 사용할 RoundSetting을 반환한다.
    /// 라운드별 목표 노트 수 범위를 결정할 때 사용한다.
    /// </summary>
    private RoundSetting GetRoundSettingByAttackPhase(int attackPhaseIdx)
    {
        var settings = ActiveRoundSettings;
        if (settings == null || settings.Length == 0) return null;

        int roundIndex = GetRoundIndexByAttackPhase(attackPhaseIdx);
        return settings[roundIndex];
    }

    /// <summary>
    /// 현재 라운드 BPM 값을 반환한다.
    /// 라운드 설정이 없으면 기본 BPM 120을 반환한다.
    /// </summary>
    private float GetCurrentBpm()
    {
        RoundSetting setting = GetCurrentRoundSetting();

        if (setting == null)
        {
            return 120f;
        }

        return Mathf.Max(1f, setting.bpm);
    }

    /// <summary>
    /// 현재 BPM에 매핑된 코어 루프 BGM을 지정한 DSP 시각에 예약 재생한다.
    /// SoundManager가 없거나 BGM 재생이 꺼져 있으면 아무것도 하지 않는다.
    /// </summary>
    private void ScheduleCurrentCoreLoopBgm(double dspTime, double stopAt = -1)
    {
        if (!playCoreLoopBgm) return;
        if (SoundManager.Instance == null) return;

        float bpm = GetCurrentBpm();
        SoundManager.Instance.ScheduleCoreLoopBgm(bpm, dspTime, stopAt);
    }

    /// <summary>
    /// 공격/방어 입력 결과에 따라 성공 타격음 또는 MISS음을 재생한다.
    /// AttackTurn과 DefenseTurn의 입력 결과 이벤트가 이 함수를 호출한다.
    /// </summary>
    private void HandleHitResolved(
    NoteType noteType,
    bool isSuccess)
    {
        if (currentState == GameState.END)
        {
            return;
        }

        PlayHitResultSfx(noteType, isSuccess);
    }

    /// <summary>
    /// 여러 노트의 noteId와 NoteType을 캐시에 등록한다.
    /// 상대 방어 JUDGMENT 패킷이 noteId만 들고 오기 때문에 HitHigh/HitLow 재생에 필요하다.
    /// </summary>
    private void RegisterNoteTypes(IEnumerable<NoteData> notes)
    {
        if (notes == null) return;

        foreach (NoteData note in notes)
        {
            if (note == null) continue;
            RegisterNoteType(note.noteId, note.noteType);
        }
    }

    /// <summary>
    /// noteId와 NoteType을 캐시에 등록한다.
    /// NOTE_CREATED 수신 또는 로컬 공격 결과 저장 시 호출한다.
    /// </summary>
    private void RegisterNoteType(int noteId, NoteType noteType)
    {
        noteTypeByNoteId[noteId] = noteType;
    }

    /// <summary>
    /// 입력 또는 판정 결과에 따라 HitHigh, HitLow, Miss 중 하나를 재생한다.
    /// 성공 시 NoteType에 따라 고주파/저주파 타격음을 선택한다.
    /// </summary>
    private void PlayHitResultSfx(NoteType noteType, bool isSuccess)
    {
        if (SoundManager.Instance == null) return;

        if (!isSuccess)
        {
            SoundManager.Instance.PlaySfx(SfxId.Miss);
            return;
        }

        SfxId sfxId = noteType == NoteType.HIGH
            ? SfxId.HitHigh
            : SfxId.HitLow;

        SoundManager.Instance.PlaySfx(sfxId);
    }

    /// <summary>
    /// noteId 기반 JUDGMENT 결과에 따라 상대 방어 타격음 또는 MISS음을 재생한다.
    /// 성공 판정이면 noteId로 NoteType을 찾아 HitHigh/HitLow를 재생한다.
    /// </summary>
    private void PlayHitResultSfxByNoteId(int noteId, Judgment judgment)
    {
        bool isSuccess = judgment != Judgment.MISS;

        if (!isSuccess)
        {
            SoundManager.Instance?.PlaySfx(SfxId.Miss);
            return;
        }

        if (!noteTypeByNoteId.TryGetValue(noteId, out NoteType noteType))
        {
            Debug.LogWarning($"GameManager: noteId에 해당하는 NoteType을 찾을 수 없습니다. noteId:{noteId}");
            return;
        }

        PlayHitResultSfx(noteType, true);
    }

    /// <summary>
    /// 공격 턴에서 목표 노트 수에 맞게 노트를 생성했는지 판단한다.
    /// 박자 어긋남과 중복 입력은 턴 성공/실패 기준에 포함하지 않는다.
    /// </summary>
    private bool IsAttackTurnSuccess(AttackResult result)
    {
        return result.MissingNoteCount <= 0
            && result.ExtraNoteCount <= 0;
    }

    /// <summary>
    /// 방어 턴에서 MISS 없이 모든 노트를 처리했는지 판단한다.
    /// MISS가 하나라도 있으면 방어 턴 실패로 본다.
    /// </summary>
    private bool IsDefenseTurnSuccess(DefenseResult result)
    {
        return result.MissCount <= 0;
    }

    /// <summary>
    /// 턴 성공/실패 여부에 따라 TurnSuccess 또는 TurnFail 효과음을 재생한다.
    /// 공격/방어/상대 턴 결과음에 공통으로 사용한다.
    /// </summary>
    private void PlayTurnResultSfx(bool isSuccess)
    {
        if (SoundManager.Instance == null)
        {
            Debug.LogWarning("[TurnResultSFX] SoundManager.Instance가 없습니다.");
            return;
        }

        SfxId sfxId = isSuccess
            ? SfxId.TurnSuccess
            : SfxId.TurnFail;


        SoundManager.Instance.PlaySfx(sfxId);
    }

    /// <summary>
    /// DEFENSE_END 패킷이 없는 최신 네트워크 구조에서,
    /// 내가 공격자였던 직전 방어 phase의 상대 방어 성공/실패음을 재생한다.
    /// 상대가 보낸 JUDGMENT 패킷 중 MISS가 하나도 없으면 방어 성공으로 본다.
    /// </summary>
    private void PlayPendingRemoteDefenseResultSfx()
    {
        if (!isWaitingRemoteDefenseResult) return;
        if (NetworkManager.Instance == null) return;

        bool defenseSuccess = remoteDefenseMissCount <= 0;
        PlayTurnResultSfx(defenseSuccess);

        isWaitingRemoteDefenseResult = false;
        remoteDefenseMissCount = 0;
    }

    private JudgmentLabel GetDefenseLabel(int defenderPlayerId)
    {
        return defenderPlayerId == 1 ? p1DefenseJudgmentLabel : p2DefenseJudgmentLabel;
    }

    /// <summary>
    /// 다음 페이즈 시작 직전에 기습 이벤트를 미리 진입시킨다.
    /// 실제 적용은 AdvancePhase에서 BeginActiveEventPhase가 호출될 때 시작된다.
    /// </summary>
    private void TryEnterSurpriseEventBeforeNextPhase(double now)
    {
        if (surpriseEventManager == null)
        {
            return;
        }

        if (nextPhaseDspTime == double.MaxValue)
        {
            return;
        }

        if (phaseIndex == lastSurpriseEventPreparePhaseIndex)
        {
            return;
        }

        double timeUntilNextPhase = nextPhaseDspTime - now;

        if (timeUntilNextPhase > surpriseEventManager.EventEntryLeadSeconds)
        {
            return;
        }

        if (timeUntilNextPhase < 0.0 &&
            !surpriseEventManager.HasPreparedSinglePlayerGhostEventFor(nextPhaseDspTime))
        {
            return;
        }

        lastSurpriseEventPreparePhaseIndex = phaseIndex;

        bool nextIsAttackPhase = phaseIndex % 2 == 0;
        int nextAttackPhaseIdx = phaseIndex / 2;

        SurpriseEventPhase nextPhase = nextIsAttackPhase
            ? SurpriseEventPhase.Attack
            : SurpriseEventPhase.Defense;

        int nextAttackerPlayerId = GetAttackerForPhase(nextAttackPhaseIdx);

        int targetPlayerId = nextIsAttackPhase
            ? nextAttackerPlayerId
            : GetOtherPlayerId(nextAttackerPlayerId);

        if (surpriseEventManager.HasPreparedEventFor(nextPhase, nextPhaseDspTime))
        {
            surpriseEventManager.EnterPreparedEvent();
            return;
        }

        bool isExcludedTransition =
            IsSurpriseEventExcludedTransition(nextIsAttackPhase, nextAttackPhaseIdx);

        int remainingValidTransitions =
            CountRemainingValidTransitionsIncludingCurrent(phaseIndex);

        bool prepared = surpriseEventManager.TryPrepareEvent(
            nextPhase,
            targetPlayerId,
            nextPhaseDspTime,
            isExcludedTransition,
            remainingValidTransitions,
            isSinglePlayer && nextPhase == SurpriseEventPhase.Defense ? currentTargetNoteCount : null
        );

        if (prepared)
        {
            surpriseEventManager.EnterPreparedEvent();
        }
    }

    private int GetOtherPlayerId(int playerId)
    {
        return playerId == 1 ? 2 : 1;
    }

    /// <summary>
    /// 기습 이벤트 발생 제외 구간인지 판단한다.
    /// 현재 GameManager 구조에서는 첫 공격과 첫 방어가 같은 attackPhaseIdx를 공유하므로,
    /// 라운드 안에서 attackIndex가 0이면 둘 다 제외하면 된다.
    /// </summary>
    private bool IsSurpriseEventExcludedTransition(bool isAttackPhase, int attackPhaseIdx)
    {
        int totalAttackTurnCount = GetTotalPlannedAttackTurnCount();

        if (attackPhaseIdx < 0 || attackPhaseIdx >= totalAttackTurnCount)
        {
            return true;
        }

        int attackIndexInRound = GetAttackIndexInRound(attackPhaseIdx);

        // 라운드의 첫 공격 / 첫 방어는 이벤트 제외
        return attackIndexInRound == 0;
    }

    /// <summary>
    /// 전체 attackPhaseIdx를 현재 라운드 안의 공격 인덱스로 변환한다.
    /// </summary>
    private int GetAttackIndexInRound(int attackPhaseIdx)
    {
        var settings = ActiveRoundSettings;
        if (settings == null || settings.Length == 0)
        {
            return attackPhaseIdx;
        }

        int remainingAttackIndex = attackPhaseIdx;

        for (int i = 0; i < settings.Length; i++)
        {
            int attackCountInRound = GetPlayableAttackTurnCountInRound(i);

            if (remainingAttackIndex < attackCountInRound)
            {
                return remainingAttackIndex;
            }

            remainingAttackIndex -= attackCountInRound;
        }

        return remainingAttackIndex;
    }

    /// <summary>
    /// 특정 라운드에서 실제 플레이되는 공격 턴 수를 반환한다.
    /// 현재 GameManager는 totalTurns - introTurns를 실제 공격 턴 수로 사용하고 있다.
    /// </summary>
    private int GetPlayableAttackTurnCountInRound(int roundIndex)
    {
        var settings = ActiveRoundSettings;
        if (settings == null || settings.Length == 0) return 0;

        int safeIndex = Mathf.Clamp(roundIndex, 0, settings.Length - 1);
        RoundSetting setting = settings[safeIndex];
        return Mathf.Max(1, setting.totalTurns - setting.introTurns);
    }

    /// <summary>
    /// 현재 phaseIndex부터 게임 종료 전까지 남은 유효 이벤트 판정 기회를 계산한다.
    /// 최소 횟수 보장 규칙은 현재 기회까지 포함해서 계산해야 한다.
    /// </summary>
    private int CountRemainingValidTransitionsIncludingCurrent(int fromPhaseIndex)
    {
        int totalAttackTurnCount = GetTotalPlannedAttackTurnCount();

        if (totalAttackTurnCount <= 0)
        {
            return 0;
        }

        // 공격 1개마다 공격 페이즈 1개 + 방어 페이즈 1개가 있으므로 * 2
        int totalPhaseCount = totalAttackTurnCount * 2;

        int count = 0;

        for (int testPhaseIndex = fromPhaseIndex; testPhaseIndex < totalPhaseCount; testPhaseIndex++)
        {
            bool testIsAttackPhase = testPhaseIndex % 2 == 0;
            int testAttackPhaseIdx = testPhaseIndex / 2;

            if (IsSurpriseEventExcludedTransition(testIsAttackPhase, testAttackPhaseIdx))
            {
                continue;
            }

            count++;
        }

        return count;
    }

    /// <summary>
    /// 게임 진행을 멈추고 결과 표시를 준비한다.
    /// 실제 화면 표시는 카메라 이동과 페이드가 끝난 뒤에 한다.
    /// </summary>
    private void PrepareGameEndPresentation(GameResultType resultType)
    {
        currentState = GameState.END;
        nextPhaseDspTime = double.MaxValue;
        isGameEndPresentationPlaying = true;

        // 판정 콜백 안에서 호출될 수 있으므로
        // 판정 목록을 비우는 대신 진행을 일시정지한다.
        attackTurn?.SetPaused(true);
        defenseTurn?.SetPaused(true);
        attackTurnRenderer?.SetPaused(true);

        introDialogueController?.Stop();
        roundTransitionVideoPlayer?.CancelTransition();

        attackTurnRenderer?.ClearAll();
        NoteRenderer.Instance?.ClearGhostDisappearAnimations();

        hud?.ClearAttackProgress();
        hud?.ClearJudgments();
        hud?.ClearPanelMessages();

        if (profilePlayers != null)
        {
            string anim = resultType == GameResultType.CommunicationSuccess ? "success" : "fail";
            foreach (var p in profilePlayers)
                p?.Play(anim, true);
        }

        p1DefenseJudgmentLabel?.ClearJudgment();
        p2DefenseJudgmentLabel?.ClearJudgment();

        surpriseEventManager?.ResetForNewGame();

        settingsWindowController?.Close();
        mainLoopControlUI?.CloseExitPanel();

        SoundManager.Instance?.StopAllSfx();
        SoundManager.Instance?.SetBgmFadeMultiplier(1f);

        if (endFadeGroup != null)
        {
            endFadeGroup.alpha = 0f;
            endFadeGroup.interactable = false;
            endFadeGroup.blocksRaycasts = true;

            endFadeGroup.transform.SetAsLastSibling();
            endFadeGroup.gameObject.SetActive(true);
        }

        if (resultPanelUI != null)
        {
            resultCanvasGroup =
                resultPanelUI.GetComponent<CanvasGroup>();

            if (resultCanvasGroup == null)
            {
                resultCanvasGroup =
                    resultPanelUI.gameObject.AddComponent<CanvasGroup>();
            }

            resultCanvasGroup.alpha = 0f;
            resultCanvasGroup.interactable = false;
            resultCanvasGroup.blocksRaycasts = false;

            // 숨겨진 활성 상태로 두어 연출 중에도 네트워크 이벤트를 받는다.
            // 마지막에 Show를 다시 호출하면 재시작 요청 상태가 초기화된다.
            MatchResult matchResult = scoreSystem != null
                ? scoreSystem.Finalize(resultType)
                : new MatchResult { ResultType = resultType, IsSinglePlayer = isSinglePlayer, P1Stats = new PlayerMatchStats(), P2Stats = new PlayerMatchStats() };
            resultPanelUI.Show(matchResult);
        }
    }

    private IEnumerator PlayGameEndPresentation()
    {
        // 1. 카메라 중앙 이동.
        gameCamera?.SetCenterView();

        float elapsed = 0f;

        while (gameCamera != null &&
            Mathf.Abs(gameCamera.transform.position.x) > 0.05f)
        {
            if (elapsed >= endCameraTimeout)
            {
                break;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        gameCamera?.SnapToCenterView();

        gameCamera?.SnapToCenterView();

        // 중앙에 도착한 화면을 잠깐 유지한 뒤 페이드를 시작한다.
        if (endBeforeFadeDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(endBeforeFadeDelay);
        }

        // 2. 화면과 BGM을 함께 페이드 아웃.
        elapsed = 0f;

        // 2. 화면과 BGM을 함께 페이드 아웃.
        elapsed = 0f;

        while (elapsed < endFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / endFadeDuration);

            if (endFadeGroup != null)
            {
                endFadeGroup.alpha = t;
            }

            SoundManager.Instance?.SetBgmFadeMultiplier(1f - t);

            yield return null;
        }

        if (endFadeGroup != null)
        {
            endFadeGroup.alpha = 1f;
        }

        SoundManager.Instance?.StopBgm();

        // 3. 검은 화면 위에 결과 패널 표시.
        if (resultPanelUI != null && resultCanvasGroup != null)
        {
            resultPanelUI.transform.SetAsLastSibling();

            resultCanvasGroup.alpha = 1f;
            resultCanvasGroup.interactable = true;
            resultCanvasGroup.blocksRaycasts = true;
        }

        isGameEndPresentationPlaying = false;
        gameEndCoroutine = null;
    }

    /// <summary>
    /// 재시작 또는 씬 이동 시 종료 연출 상태를 정리한다.
    /// </summary>
    private void ResetGameEndPresentation()
    {
        if (gameEndCoroutine != null)
        {
            StopCoroutine(gameEndCoroutine);
            gameEndCoroutine = null;
        }

        if (isGameEndPresentationPlaying)
        {
            SoundManager.Instance?.StopBgm();
        }

        isGameEndPresentationPlaying = false;

        if (endFadeGroup != null)
        {
            endFadeGroup.alpha = 0f;
            endFadeGroup.blocksRaycasts = false;
            endFadeGroup.gameObject.SetActive(false);
        }

        if (resultCanvasGroup != null)
        {
            resultCanvasGroup.alpha = 1f;
            resultCanvasGroup.interactable = true;
            resultCanvasGroup.blocksRaycasts = true;
        }
    }

    /// <summary>
    /// 마지막 방어 턴의 실제 판정이 모두 완료됐는지 확인한다.
    /// 방어자는 DefenseTurn 종료를, 공격자 관찰 화면은 판정 패킷 수신을 기다린다.
    /// </summary>
    private bool CanFinishFinalDefense()
    {
        NetworkManager net = NetworkManager.Instance;

        bool isLocalDefender =
            net == null || attackerPlayerId != myLocalPlayerId;

        if (isLocalDefender)
        {
            return defenseTurn == null || !defenseTurn.IsRunning;
        }

        return currentJudgmentIndex >= currentPhaseNoteCount;
    }

    /// <summary>
    /// 현재 판정과 체력 감소 패킷 전송이 마무리된 뒤 종료 패킷을 보낸다.
    /// 사망 이벤트 내부에서 GAME_END가 먼저 전송되는 것을 방지한다.
    /// </summary>
    private IEnumerator SendGameEndAfterJudgment(
        GameEndReason reason,
        int defeatedPlayerId)
    {
        yield return null;

        NetworkManager net = NetworkManager.Instance;

        if (net == null || currentState != GameState.END)
        {
            yield break;
        }

        net.Send(writer =>
            PacketSerializer.WriteGameEnd(
                writer,
                reason,
                defeatedPlayerId
            )
        );
    }
}
