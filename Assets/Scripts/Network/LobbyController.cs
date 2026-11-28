using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
using System.Net.NetworkInformation;

/// <summary>
/// 로비 씬의 방 생성/입장 흐름을 제어한다.
/// PING/PONG 클럭 동기화 완료 후 세션 데이터를 NetworkManager에 저장하고 MainLoop 씬으로 전환한다.
/// Host = P1 (첫 공격자), Guest = P2.
/// </summary>
public class LobbyController : MonoBehaviour, IExclusivePanel
{
    [Header("Network")]
    [SerializeField] private NetworkManager networkManager;

    [Header("Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject hostWaitingPanel;
    [SerializeField] private GameObject joinPanel;

    [Header("Main Menu")]
    [SerializeField] private Button createRoomButton;
    [SerializeField] private Button joinRoomButton;
    [SerializeField] private Button singlePlayerButton;
    [SerializeField] private Button goTutorialButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private SettingsWindowController settingsWindowController;
    [SerializeField] private Button localTestButton;
    [SerializeField] private Button localTestButton34; // [임시 모드]

    [Header("Host — 대기 화면")]
    [SerializeField] private TMP_Text roomCodeText;
    [SerializeField] private Button cancelHostButton;

    [Header("Join Room")]
    [SerializeField] private TMP_InputField codeInputField;
    [SerializeField] private Button connectButton;
    [SerializeField] private Button cancelJoinButton;

    [Header("Mode Select Panel")]
    [SerializeField] private GameObject modeSelectPanel;
    [SerializeField] private Button modeButton44;
    [SerializeField] private Button modeButton34;
    [SerializeField] private Button cancelModeButton;
    [SerializeField] private GameObject guestOverlay;
    // [SerializeField] private TMP_Text modeSelectStatusText;

    [Header("Log Panel")]
    [SerializeField] private LobbyExitUI lobbyExitUI;
    [SerializeField] private GameObject logPanel;
    [SerializeField] private Button logReturnButton;

    [SerializeField] private string mainLoopSceneName = "MainLoop";
    [SerializeField] private string tutorialSceneName = "Tutorial";
    [SerializeField] private VideoClip synopsisClip;
    [SerializeField] private SynopsisVideoPlayer synopsisPlayerPrefab;

    private const string SynopsisSeenKey = "RhythmOrbit.SynopsisSeen";

    internal static bool ShowSinglePlayerSelectionOnEnter;
    private bool selectingSinglePlayer;
    private TimeSignatureMode pendingMode;
    private int lastScreenWidth;
    private int lastScreenHeight;

    private void Start()
    {
        if (selectingSinglePlayer)
        {
            PlayLobbyBgmOnEnter();
            return;
        }
#if !UNITY_EDITOR
        if (synopsisClip != null && PlayerPrefs.GetInt(SynopsisSeenKey, 0) == 0)
        {
            PlaySynopsisAndTutorial();
            return;
        }
#endif
        PlayLobbyBgmOnEnter();
    }

    private void Update()
    {
        if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
        {
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;
            GameCamera.EnforceAspectRatio(Camera.main);
        }

        var keyboard = Keyboard.current;
        if (keyboard == null || !mainMenuPanel.activeInHierarchy ||
            SceneLoadingScreen.IsLoading || SynopsisVideoPlayer.IsPlaying)
            return;

        if (keyboard.f1Key.wasPressedThisFrame)
            PlaySynopsisAndTutorial();
        else if (keyboard.f2Key.wasPressedThisFrame)
            OnLocalTest();
        else if (keyboard.f3Key.wasPressedThisFrame)
            LoadLocalTest(TimeSignatureMode.ThreeFour, autoStart: true);
        else if (keyboard.f4Key.wasPressedThisFrame)
            LoadLocalTest(TimeSignatureMode.FourFour, autoStart: true);
    }

    private void PlaySynopsisAndTutorial()
    {
        if (synopsisClip == null || synopsisPlayerPrefab == null)
        {
            Debug.LogWarning("LobbyController: Synopsis Clip or Player Prefab is missing. Opening the tutorial.");
            GoToTutorial();
            return;
        }

        SoundManager.Instance?.StopBgm();
        SynopsisVideoPlayer.Play(synopsisPlayerPrefab, synopsisClip, completed =>
        {
#if !UNITY_EDITOR
            if (completed)
            {
                PlayerPrefs.SetInt(SynopsisSeenKey, 1);
                PlayerPrefs.Save();
            }
#endif
            GoToTutorial();
        });
    }
    
    private void Awake()
    {
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
        GameCamera.EnforceAspectRatio(Camera.main);
        //StopGameplayBgmOnLobbyEnter();

        // 씬 재로드 시 Singleton이 씬의 NetworkManager를 즉시 Destroy한다.
        // 실제 지속 인스턴스(DontDestroyOnLoad)를 참조해야 한다.
        if (NetworkManager.Instance != null)
            networkManager = NetworkManager.Instance;

        singlePlayerButton?.onClick.AddListener(OnSinglePlayer);
        createRoomButton.onClick.AddListener(OnCreateRoom);
        joinRoomButton.onClick.AddListener(OnJoinRoom);
        goTutorialButton.onClick.AddListener(GoToTutorial);
        if (settingsButton != null && settingsWindowController != null)
            settingsButton.onClick.AddListener(settingsWindowController.Toggle);
        localTestButton?.onClick.AddListener(OnLocalTest); // [임시 모드]
        localTestButton34?.onClick.AddListener(OnLocalTest34); // [임시 모드]
        cancelHostButton.onClick.AddListener(OnCancel);
        connectButton.onClick.AddListener(OnConnect);
        cancelJoinButton.onClick.AddListener(OnCancel);
        modeButton44?.onClick.AddListener(() => OnModeButtonClicked(TimeSignatureMode.FourFour));
        modeButton34?.onClick.AddListener(() => OnModeButtonClicked(TimeSignatureMode.ThreeFour));
        cancelModeButton?.onClick.AddListener(() => lobbyExitUI?.ToggleModeExit());
        logReturnButton?.onClick.AddListener(ShowMainMenu);
        // modeExitYesButton: LobbyExitUI가 아닌 여기서 연결 (앱 종료가 아닌 메인 메뉴 복귀)
        lobbyExitUI?.SetModeExitConfirmAction(OnCancel);

        networkManager.OnConnected += HandleConnected;
        networkManager.OnConnectionFailed += HandleConnectionFailed;
        networkManager.OnDisconnected += HandleLobbyDisconnected;
        networkManager.OnGameStart += HandleGameStart;

        bool openSingleSelection = ShowSinglePlayerSelectionOnEnter;
        ShowSinglePlayerSelectionOnEnter = false;
        if (openSingleSelection)
            OnSinglePlayer();
        else if (networkManager.IsConnected)
            ShowModeSelect(enableButtons: networkManager.IsHost, "");
        else
            ShowMainMenu();
    }

    private void OnDestroy()
    {
        if (settingsButton != null && settingsWindowController != null)
            settingsButton.onClick.RemoveListener(settingsWindowController.Toggle);

        if (networkManager == null) return;
        networkManager.OnConnected -= HandleConnected;
        networkManager.OnConnectionFailed -= HandleConnectionFailed;
        networkManager.OnDisconnected -= HandleLobbyDisconnected;
        networkManager.OnGameStart -= HandleGameStart;
    }

    /// <summary>
    /// 로비 씬에 진입했을 때 게임 플레이 BGM을 정리한다.
    /// 로비 전용 BGM은 추후 이 처리 이후에 따로 재생하면 된다.
    /// 효과음은 별개로 두기 위해 StopAllSfx는 호출하지 않는다.
    /// </summary>
    private void PlayLobbyBgmOnEnter()
    {
        SoundManager.Instance?.StopBgm();
        SoundManager.Instance?.PlayBgm(BgmId.Lobby);

        Debug.Log("LobbyController: 게임 플레이 BGM 정리 완료.");
    }

    // ── 버튼 핸들러 ──────────────────────────────────────────────────────────

    private void OnCreateRoom()
    {
        string localIP = GetLocalIPAddress();
        networkManager.StartHost();

        mainMenuPanel.SetActive(false);
        hostWaitingPanel.SetActive(true);
        roomCodeText.text = localIP;
    }

    private void OnJoinRoom()
    {
        mainMenuPanel.SetActive(false);
        joinPanel.SetActive(true);
    }

    private void OnConnect()
    {
        string ip = codeInputField.text.Trim();
        if (string.IsNullOrEmpty(ip)) return;

        connectButton.interactable = false;
        networkManager.Connect(ip);
    }

    private void OnCancel()
    {
        networkManager?.Disconnect();
        ShowMainMenu();
    }

    

    // ── 네트워크 이벤트 ──────────────────────────────────────────────────────

    private void HandleConnectionFailed()
    {
        connectButton.interactable = true;
    }

    private void HandleLobbyDisconnected()
    {
        if (modeSelectPanel != null && modeSelectPanel.activeSelf && logPanel != null)
        {
            logPanel.SetActive(true);
            return;
        }

        ShowMainMenu();
    }

    private void HandleConnected()
    {
        if (networkManager.IsHost)
            ShowModeSelect(enableButtons: true, "모드를 선택하세요.");
        else
            ShowModeSelect(enableButtons: false, "방장이 모드를 선택 중...");
    }

    private void OnModeButtonClicked(TimeSignatureMode mode)
    {
        if (selectingSinglePlayer)
        {
            GameManager.SinglePlayerRequested = true;
            LoadLocalTest(mode, autoStart: true);
            return;
        }
        pendingMode = mode;
        if (modeButton44 != null) modeButton44.interactable = false;
        if (modeButton34 != null) modeButton34.interactable = false;
        // if (modeSelectStatusText != null) modeSelectStatusText.text = "최종 동기화 중...";
        networkManager.TimeSync.StartSync(OnFinalSyncComplete);
    }

    private void OnFinalSyncComplete()
    {
        double hostDspTime = AudioSettings.dspTime;
        int sharedSeed = new System.Random().Next();
        double clockOffset = networkManager.TimeSync.ClockOffset;

        networkManager.SetSessionData(localPlayerId: 1, firstAttackerId: 1,
            localGameStartDspTime: hostDspTime, sharedSeed: sharedSeed);
        networkManager.SelectedMode = pendingMode;

        networkManager.Send(w => PacketSerializer.WriteGameStart(w,
            myPlayerId: 2, firstAttackerId: 1,
            clockOffset: clockOffset,
            gameStartDspTime: hostDspTime,
            sharedSeed: sharedSeed,
            selectedMode: pendingMode));
        LoadMainLoop();
    }

    private void HandleGameStart(GameStartPacket packet)
    {
        // Guest: localOffset = +clockOffset (host→guest 변환)
        networkManager.TimeSync.SetGuestOffset(packet.clockOffset);

        // RhythmClock 동기화 기준: Host의 게임 시작 시각을 Guest 클럭으로 변환
        double guestGameStartDspTime = packet.gameStartDspTime + packet.clockOffset;
        networkManager.SetSessionData(
            localPlayerId:        packet.myPlayerId,
            firstAttackerId:      packet.firstAttackerId,
            localGameStartDspTime: guestGameStartDspTime,
            sharedSeed:           packet.sharedSeed);
        networkManager.SelectedMode = (TimeSignatureMode)packet.selectedMode;
        LoadMainLoop();
    }

    private void ShowModeSelect(bool enableButtons, string statusText)
    {
        mainMenuPanel.SetActive(false);
        hostWaitingPanel.SetActive(false);
        joinPanel.SetActive(false);
        modeSelectPanel?.SetActive(true);
        if (modeButton44 != null) modeButton44.interactable = enableButtons;
        if (modeButton34 != null) modeButton34.interactable = enableButtons;
        // if (modeSelectStatusText != null) modeSelectStatusText.text = statusText;

        SetModeButtonEnabled(modeButton44?.gameObject, enableButtons);
        SetModeButtonEnabled(modeButton34?.gameObject, enableButtons);
        guestOverlay?.SetActive(!enableButtons);
    }

    // ── 씬 전환 ──────────────────────────────────────────────────────────────

    private void LoadMainLoop()
    {
        SoundManager.Instance?.StopBgm();
        SceneLoadingScreen.Load(mainLoopSceneName);
    }

    // ── IExclusivePanel ───────────────────────────────────────────────────────

    /// <summary>
    /// 서브패널(방 생성 대기 / 방 입장)이 열려 있는지 반환한다.
    /// </summary>
    public bool IsOpen =>
        (hostWaitingPanel != null && hostWaitingPanel.activeSelf) ||
        (joinPanel        != null && joinPanel.activeSelf) ||
        (modeSelectPanel  != null && modeSelectPanel.activeSelf);

    /// <summary>
    /// ESC 입력으로 현재 서브패널을 닫는다.
    /// 모드 선택 중이면 종료 확인창을 열고, 그 외엔 메인 메뉴로 돌아간다.
    /// </summary>
    public void Close()
    {
        if (modeSelectPanel != null && modeSelectPanel.activeSelf)
        {
            lobbyExitUI?.ToggleModeExit();
            return;
        }

        OnCancel();
    }

    private void OnSinglePlayer()
    {
        selectingSinglePlayer = true;
        ShowModeSelect(true, "");
    }
    private void ShowMainMenu()
    {
        selectingSinglePlayer = false;
        mainMenuPanel.SetActive(true);
        hostWaitingPanel.SetActive(false);
        joinPanel.SetActive(false);
        modeSelectPanel?.SetActive(false);
        logPanel?.SetActive(false);

        connectButton.interactable = true;
    }

    /// <summary>
    /// [임시 모드] 네트워크 없이 로컬 1인 테스트 모드로 MainLoop를 시작한다.
    /// </summary>
    private void OnLocalTest() => LoadLocalTest(TimeSignatureMode.FourFour);
    private void OnLocalTest34() => LoadLocalTest(TimeSignatureMode.ThreeFour);

    private void LoadLocalTest(TimeSignatureMode mode, bool autoStart = false)
    {
        GameManager.LocalTestModeOverride = mode;
        GameManager.LocalTestAutoStart = autoStart;

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.Disconnect();
            Destroy(NetworkManager.Instance.gameObject);
        }

        LoadMainLoop();
    }

    private void SetModeButtonEnabled(GameObject btn, bool enabled)
    {
        if (btn == null) return;
        var cg = btn.GetComponent<CanvasGroup>();
        if (cg == null) return;
        cg.interactable = enabled;
        cg.blocksRaycasts = enabled;
    }

    public void GoToTutorial()
    {
        // 로비 BGM 정지
        SoundManager.Instance?.StopBgm();

        // 필요하면 버튼 클릭음 같은 잔여 SFX도 정리
        // SoundManager.Instance?.StopAllSfx();

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.Disconnect();
            Destroy(NetworkManager.Instance.gameObject);
        }

        Time.timeScale = 1f;
        SceneLoadingScreen.Load(tutorialSceneName);
    }

    // ── 유틸 ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// 현재 PC가 외부 네트워크로 나갈 때 실제로 사용하는 IPv4 주소를 우선 찾는다.
    /// 실패하면 활성화된 Wi-Fi/Ethernet 어댑터의 IPv4 주소를 찾는다.
    /// </summary>
    private static string GetLocalIPAddress()
    {
        // 1순위: 유선 Ethernet 어댑터 (직결 LAN 테스트 우선)
        // 2순위: Wi-Fi 어댑터 (인터넷 연결)
        foreach (NetworkInterfaceType ifType in new[] { NetworkInterfaceType.Ethernet, NetworkInterfaceType.Wireless80211 })
        {
            try
            {
                foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (networkInterface.OperationalStatus != OperationalStatus.Up)
                        continue;

                    if (networkInterface.NetworkInterfaceType != ifType)
                        continue;

                    string name = networkInterface.Name.ToLower();
                    string description = networkInterface.Description.ToLower();

                    // 가상 어댑터 제외
                    if (name.Contains("virtual") || description.Contains("virtual") ||
                        name.Contains("vmware") || description.Contains("vmware") ||
                        name.Contains("virtualbox") || description.Contains("virtualbox") ||
                        name.Contains("docker") || description.Contains("docker") ||
                        name.Contains("wsl") || description.Contains("wsl") ||
                        name.Contains("bluetooth") || description.Contains("bluetooth"))
                    {
                        continue;
                    }

                    foreach (UnicastIPAddressInformation addressInfo in networkInterface.GetIPProperties().UnicastAddresses)
                    {
                        if (addressInfo.Address.AddressFamily != AddressFamily.InterNetwork)
                            continue;

                        string ip = addressInfo.Address.ToString();

                        if (IsUsableIPv4(ip))
                            return ip;
                    }
                }
            }
            catch { }
        }

        return "IP 주소를 찾을 수 없음";
    }

    /// <summary>
    /// 방 코드로 표시하기에 적절한 IPv4인지 확인한다.
    /// </summary>
    private static bool IsUsableIPv4(string ip)
    {
        if (string.IsNullOrEmpty(ip))
            return false;

        if (ip == "127.0.0.1")
            return false;

        if (ip.StartsWith("169.254."))
            return false;

        return true;
    }
}
