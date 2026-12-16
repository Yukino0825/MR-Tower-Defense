// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System.Collections;
using Oculus.Haptics;
using Phantom.Environment.Scripts;
using PhantoUtils;
using PhantoUtils.VR;
using TMPro;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Manages the state of the Lobby UI
/// </summary>
[MetaCodeSample("Phanto")]
public class LobbyManager : MonoBehaviour
{
    private const string WINDOW_CLOSE_CLIP = "WindowClose";

    // Permission string for requesting scene data permission
    private static readonly string SCENE_PERMISSION = "com.oculus.permission.USE_SCENE";

    // references to scene manager prefabs and other UI game objects
    [SerializeField] private GameObject SceneApiDataLoaderReference;
    [SerializeField] private GameObject GameSceneLoaderReference;
    [SerializeField] private GameObject InstructionsPrefab;
    [SerializeField] private GameObject PermissionParent;
    [SerializeField] private GameObject PermissionDontAskAgain;
    [SerializeField] private GameObject NoSceneModelParent;

    // Assigned buttons to operate the menus
    [SerializeField] private OVRInput.RawButton StartGameButton;
    [SerializeField] private OVRInput.RawButton RescanButton;

    [SerializeField] private HapticCollection uiHaptics;
    [SerializeField] private Texture2D startupCover;
    [SerializeField] private Texture2D flyingWraithInfoCard;
    [SerializeField] private TMP_FontAsset startupFont;
    [SerializeField] private Phantom.PhantomManager gameRulesPrefab;
    [SerializeField] private GameplaySettings gameWaveSettings;

    [Header("Lobby cards")]
    [SerializeField, Min(0.1f)] private float lobbyCardScaleMultiplier = 1.5f;
    private const float OriginalRoomCardDepth = 1.2f;
    private const float OriginalCoverDepth = 1.4f;
    [SerializeField, Min(0f)] private float roomCardCenterOffset = 0.27f;

    // Keep the lobby watchdog longer than SceneDataLoader's 25 second MRUK timeout.
    private const float RoomLoadTimeout = 30f;
    private static readonly OVRInput.RawButton[] LeftCoverButtons =
    {
        OVRInput.RawButton.X, OVRInput.RawButton.Y, OVRInput.RawButton.Start,
        OVRInput.RawButton.LIndexTrigger, OVRInput.RawButton.LHandTrigger, OVRInput.RawButton.LThumbstick
    };
    private static readonly OVRInput.RawButton[] RightCoverButtons =
    {
        OVRInput.RawButton.A, OVRInput.RawButton.B,
        OVRInput.RawButton.RIndexTrigger, OVRInput.RawButton.RHandTrigger, OVRInput.RawButton.RThumbstick
    };

    private SceneDataLoader _dataLoader;
    private SceneLoader _sceneLoader;

    private bool _permissionGranted = false;
    private bool _roomModelLoaded;
    private bool _sceneTransitionRequested;
    private bool _showingTitle;
    private bool _inputReady;
    private bool _rescanning;
    private Canvas _coverCanvas;
    private Canvas _statusCanvas;
    private TextMeshProUGUI _statusText;
    private LobbyGameGuide _guide;
    private Coroutine _roomLoadWatchdog;
    private bool _cardsShown;
    private bool _invalidCardConfiguration;
    private Transform _cardView;
    private Vector3 _roomCardsBaseScale;
    private (GameObject Root, Vector3 BaseScale)[] _noticeCards;
    private bool _coverInputSampled;
    private OVRInput.RawButton _coverHeldButtons;
    private bool _coverSpaceHeld;
    private bool? _coverOvrReady;
    private OVRInput.Controller _coverConnectedControllers;

    public static void ReloadLobby()
    {
        Debug.Log("[Lobby] 以 Single 模式載入 LobbyScene。");
        var load = SceneManager.LoadSceneAsync("LobbyScene", LoadSceneMode.Single);
        load.completed += _ => Debug.Log($"[Lobby] LobbyScene 載入完成，activeScene={SceneManager.GetActiveScene().name}。");
    }

    private void Awake()
    {
        _roomCardsBaseScale = InstructionsPrefab.transform.lossyScale * lobbyCardScaleMultiplier;
        _noticeCards = new[]
        {
            (PermissionParent, PermissionParent.transform.localScale * lobbyCardScaleMultiplier),
            (PermissionDontAskAgain, PermissionDontAskAgain.transform.localScale * lobbyCardScaleMultiplier),
            (NoSceneModelParent, NoSceneModelParent.transform.localScale * lobbyCardScaleMultiplier)
        };
        UpdateRulesCard();
        _showingTitle = true;
        Debug.Log($"[Lobby] Awake: scene={gameObject.scene.name}，等待封面輸入。", this);
        InstructionsPrefab.SetActive(false);
        PermissionParent.SetActive(false);
        PermissionDontAskAgain.SetActive(false);
        NoSceneModelParent.SetActive(false);
        SceneApiDataLoaderReference.SetActive(false);
        _dataLoader = SceneApiDataLoaderReference.GetComponent<SceneDataLoader>();
        _dataLoader.SceneDataLoaded.AddListener(OnRoomDataLoaded);
        // If permission is already granted, this subscription invokes the callback synchronously.
        ScenePermissionGrantedBroadcaster.PermissionGrantedEvent += ActOnPermissionGranted;
        Debug.Log($"[Lobby] SceneDataLoaded 已訂閱。快取就緒={_dataLoader.TryGetLoadedSceneRoot(out _)}。", this);
    }

    private void UpdateRulesCard()
    {
        var healing = gameRulesPrefab != null
            ? gameRulesPrefab.ConfiguredDefenseHealing
            : new Phantom.DefenseHealingSettings(true, 100, 100f);
        _guide = new LobbyGameGuide(gameWaveSettings != null ? gameWaveSettings.MaxWaves : 5,
            gameRulesPrefab != null ? gameRulesPrefab.PreparationSeconds : Phantom.PhantomManager.DefaultPreparationSeconds,
            gameRulesPrefab != null ? gameRulesPrefab.CombatSeconds : Phantom.PhantomManager.FormalCombatSeconds,
            Phantom.PhantomManager.MaxUpgradeLevel,
            gameRulesPrefab != null ? gameRulesPrefab.ConfiguredGroundKillReward : 10,
            gameRulesPrefab != null ? gameRulesPrefab.ConfiguredFlyingKillReward : 50,
            healing.IsAvailable, healing.Cost, healing.Amount);

        var rules = InstructionsPrefab.transform.Find("Instructions/Modal/Instructions")?.GetComponent<TMP_Text>();
        if (rules != null) _guide.BuildRoomCard(rules, flyingWraithInfoCard);
    }

    private static void StyleCardHint(Canvas canvas, Canvas layoutSource = null)
    {
        var button = canvas.transform.Find("Modal/button") as RectTransform;
        var label = button != null ? button.Find("text")?.GetComponent<TMP_Text>() : null;
        if (label == null) return;

        if (layoutSource != null &&
            layoutSource.transform.Find("Modal/button") is RectTransform sourceButton &&
            sourceButton.Find("text") is RectTransform sourceLabel)
        {
            button.anchorMin = sourceButton.anchorMin;
            button.anchorMax = sourceButton.anchorMax;
            button.pivot = sourceButton.pivot;
            button.anchoredPosition3D = sourceButton.anchoredPosition3D;
            button.sizeDelta = sourceButton.sizeDelta;
            button.localScale = sourceButton.localScale;
            label.rectTransform.anchoredPosition3D = sourceLabel.anchoredPosition3D;
            label.rectTransform.localScale = sourceLabel.localScale;
        }

        label.enableAutoSizing = false;
        label.fontSize = 26f;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = new Vector2(282.41f, 42f);
        if (button.TryGetComponent<Image>(out var backing))
            backing.color = new Color(0.12f, 0.10f, 0.16f, 0.92f);
    }

    private void StartRoomSetup()
    {
        Debug.Log("[Lobby] 開始房間設定初始化。", this);
        InstructionsPrefab.SetActive(false);
        if (ApplicationUtils.IsVR())
        {
            RequestScenePermission();
        }
        else
            ActOnPermissionGranted();
    }

    private IEnumerator Start()
    {
        Debug.Log("[Lobby] Start: 準備顯示封面。", this);

        var deadline = Time.realtimeSinceStartup + 5f;
        Transform head;
        while ((head = GetHeadView()) == null && Time.realtimeSinceStartup < deadline)
            yield return null;

        if (head == null || startupCover == null || startupFont == null)
        {
            Debug.LogError("[Lobby] 開場封面缺少相機、圖片或字型，進入房間設定。", this);
            _showingTitle = false;
            StartRoomSetup();
            yield break;
        }

        CreateCover(head);
        _inputReady = false;
        _coverInputSampled = false;
        Debug.Log($"[Lobby] 封面 Canvas 已建立，active={_coverCanvas.isActiveAndEnabled}，" +
                  $"position={_coverCanvas.transform.position:F3}。", this);
        Debug.Log($"[Lobby Input] 封面輸入初始化，transition={_sceneTransitionRequested}，" +
                  "等待第一筆按鍵狀態。", this);
    }

    private void CreateCover(Transform head)
    {
        var coverObject = new GameObject("PHANTO Startup Cover", typeof(RectTransform), typeof(Canvas));
        _coverCanvas = coverObject.GetComponent<Canvas>();
        _coverCanvas.renderMode = RenderMode.WorldSpace;
        var coverRect = (RectTransform)coverObject.transform;
        coverRect.SetParent(head, false);
        FrontUiDepth.PlaceHeadChild(coverRect, OriginalCoverDepth, 0.0008f);
        _guide.BuildCover(coverRect, startupCover, startupFont);
        MRForegroundUI.Apply(coverObject);
    }

    private void OnDestroy()
    {
        ScenePermissionGrantedBroadcaster.PermissionGrantedEvent -= ActOnPermissionGranted;
        if (_dataLoader != null) _dataLoader.SceneDataLoaded.RemoveListener(OnRoomDataLoaded);
        if (_coverCanvas != null) Destroy(_coverCanvas.gameObject);
        if (_statusCanvas != null) Destroy(_statusCanvas.gameObject);
        if (InstructionsPrefab != null && InstructionsPrefab.transform.parent == null)
            Destroy(InstructionsPrefab);
    }

    private void OnEnable()
    {
        OVRManager.InputFocusAcquired += OnRoomInputFocusAcquired;
        Debug.Log("[Lobby] OnEnable。", this);
    }

    private void OnDisable()
    {
        OVRManager.InputFocusAcquired -= OnRoomInputFocusAcquired;
    }

    private void OnRoomInputFocusAcquired()
    {
        _inputReady = false;
        if (_showingTitle) _coverInputSampled = false;
        ShowRoomSetupCards();
    }

    private void LateUpdate()
    {
        if (_showingTitle && _coverCanvas != null)
            FrontUiDepth.PlaceHeadChild(_coverCanvas.transform, OriginalCoverDepth, 0.0008f);
        if (_statusCanvas != null && _statusCanvas.enabled)
            FrontUiDepth.PlaceHeadChild(_statusCanvas.transform, OriginalCoverDepth, 0.0008f);

        if (!_cardsShown && !_showingTitle && _permissionGranted && !_sceneTransitionRequested && !_rescanning)
            ShowRoomSetupCards();

        if (!_cardsShown && !_showingTitle)
            PositionNoticeCards();
    }

    private void Update()
    {
        if (_sceneTransitionRequested || _rescanning) return;
        if (_showingTitle)
        {
            if (_coverCanvas != null) UpdateCoverInput();
            return;
        }

        if (!_inputReady)
        {
            _inputReady = !OVRInput.Get(RescanButton, OVRInput.Controller.LTouch) &&
                          !OVRInput.Get(StartGameButton, OVRInput.Controller.RTouch) &&
                          !ApplicationUtils.ReadKeyboardShortcut(KeyCode.Space, false);
            if (_inputReady && _cardsShown)
                Debug.Log("[Lobby] 房間設定輸入已啟用：右扳機確認，左扳機重新掃描。", this);
            return;
        }

        // Handle cases when the user does not granted scene data permission
        if (PermissionParent.activeSelf)
        {
            if (OVRInput.GetDown(StartGameButton) || ApplicationUtils.ReadKeyboardShortcut(KeyCode.Space))
            {
                _inputReady = false;
                PlayHaptic(WINDOW_CLOSE_CLIP, StartGameButton);
                RequestScenePermission();
            }
        }

        // Handle cases when the user does not have a space setup
        if (NoSceneModelParent.activeSelf)
        {
            if (_dataLoader == null) _dataLoader = SceneApiDataLoaderReference.GetComponent<SceneDataLoader>();
            if (_sceneLoader == null) _sceneLoader = GameSceneLoaderReference.GetComponent<SceneLoader>();

            // Handle notification where no scene model is present
            if (OVRInput.GetDown(RescanButton) || ApplicationUtils.ReadKeyboardShortcut(KeyCode.R))
            {
                PlayHaptic(WINDOW_CLOSE_CLIP, RescanButton);
                RescanRoom();
            }
            return;
        }

        // If permission is granted and there is a scene model, show the lobby menu
        if (_cardsShown && InstructionsPrefab.activeInHierarchy)
        {
            if (_dataLoader == null) _dataLoader = SceneApiDataLoaderReference.GetComponent<SceneDataLoader>();

            if (_sceneLoader == null) _sceneLoader = GameSceneLoaderReference.GetComponent<SceneLoader>();

            if (OVRInput.GetDown(RescanButton, OVRInput.Controller.LTouch) || ApplicationUtils.ReadKeyboardShortcut(KeyCode.R))
            {
                PlayHaptic(WINDOW_CLOSE_CLIP, RescanButton);
                RescanRoom();
            }
            else if (OVRInput.GetDown(StartGameButton, OVRInput.Controller.RTouch) || ApplicationUtils.ReadKeyboardShortcut(KeyCode.Space))
            {
                InstructionsPrefab.SetActive(false);
                _cardsShown = false;
                _sceneTransitionRequested = true;
                PlayHaptic(WINDOW_CLOSE_CLIP, StartGameButton);
                _sceneLoader.LoadScene();
            }
        }
    }

    private void UpdateCoverInput()
    {
        var ovrReady = OVRManager.instance != null && OVRManager.instance.isActiveAndEnabled &&
                       OVRManager.OVRManagerinitialized;
        var connected = OVRInput.GetConnectedControllers();
        if (_coverOvrReady != ovrReady || _coverConnectedControllers != connected)
        {
            _coverOvrReady = ovrReady;
            _coverConnectedControllers = connected;
            _coverInputSampled = false;
            Debug.Log($"[Lobby Input] OVR ready={ovrReady}，connected={connected}，" +
                      $"active={OVRInput.GetActiveController()}，focus={OVRManager.hasInputFocus}。", this);
        }

        var held = ovrReady
            ? ReadCoverButtons(LeftCoverButtons, OVRInput.Controller.LTouch) |
              ReadCoverButtons(RightCoverButtons, OVRInput.Controller.RTouch)
            : OVRInput.RawButton.None;
        var spaceHeld = ApplicationUtils.ReadKeyboardShortcut(KeyCode.Space, false);
        if (!_coverInputSampled)
        {
            // Treat any button already held at entry as old input, including the returning left trigger.
            _coverHeldButtons = held;
            _coverSpaceHeld = spaceHeld;
            _coverInputSampled = true;
            Debug.Log($"[Lobby Input] 封面開始接受新按鍵。須先放開的按鍵={held}，Space={spaceHeld}；" +
                      $"控制器阻擋條件={(ovrReady ? "無" : "OVRManager 未就緒")}。", this);
            return;
        }

        var released = _coverHeldButtons & ~held;
        var pressed = held & ~_coverHeldButtons;
        var spacePressed = spaceHeld && !_coverSpaceHeld;
        if (released != OVRInput.RawButton.None || (_coverSpaceHeld && !spaceHeld))
            Debug.Log($"[Lobby Input] 封面按鍵已放開：{released}，Space={_coverSpaceHeld && !spaceHeld}。", this);
        _coverHeldButtons = held;
        _coverSpaceHeld = spaceHeld;

        if (pressed == OVRInput.RawButton.None && !spacePressed) return;

        Debug.Log($"[Lobby Input] 偵測到新按鍵={pressed}，Space={spacePressed}。封面關閉。", this);
        _showingTitle = false;
        _inputReady = false;
        _coverCanvas.gameObject.SetActive(false);
        Destroy(_coverCanvas.gameObject);
        StartRoomSetup();
    }

    private static OVRInput.RawButton ReadCoverButtons(OVRInput.RawButton[] buttons, OVRInput.Controller controller)
    {
        var held = OVRInput.RawButton.None;
        foreach (var button in buttons)
            if (OVRInput.Get(button, controller)) held |= button;
        return held;
    }

    private async void RescanRoom()
    {
        if (_rescanning || _sceneTransitionRequested) return;
        _rescanning = true;
        _inputReady = false;
        SetInitializationStatus("正在進行空間掃描，完成後會重新讀取房間資料...");
        StopRoomLoadWatchdog();
        try
        {
            var confirmedNewLayout = await _dataLoader.RequestRoomScan("Lobby left trigger");
            if (this != null && confirmedNewLayout)
            {
                Debug.Log("[RoomSetup] Reloading saved room data in a fresh LobbyScene.", this);
                _sceneTransitionRequested = true;
                ReloadLobby();
            }
            else if (this != null)
            {
                SetInitializationStatus(null);
                Debug.LogWarning("[RoomSetup] 未確認有新的房間設定，保留目前資料，左扳機可重試。", this);
                if (!_dataLoader.TryGetLoadedSceneRoot(out _))
                {
                    Debug.LogWarning("[RoomSetup] 掃描未確認新資料，重試讀取目前已儲存的 MRUK 房間資料。", this);
                    SetInitializationStatus("正在重新讀取房間資料...");
                    _dataLoader.RetryLoadMeshes();
                }
            }
        }
        catch (System.Exception error)
        {
            if (this != null) SetInitializationStatus(null);
            Debug.LogException(error);
        }
        finally
        {
            if (this != null) _rescanning = false;
        }
    }

    private void PlayHaptic(string clip, OVRInput.RawButton button)
    {
        if (uiHaptics.TryGetPlayer(clip, out var player))
        {
            var controller = Controller.Right;

            if ((button & (OVRInput.RawButton.LHandTrigger
                           | OVRInput.RawButton.LIndexTrigger
                           | OVRInput.RawButton.X
                           | OVRInput.RawButton.Y
                           | OVRInput.RawButton.Start
                           | OVRInput.RawButton.LThumbstick)) != 0)
            {
                controller = Controller.Left;
            }

            player.Play(controller);
        }
    }

    /// <summary>
    /// Activate rescan option if no scene model is available
    /// </summary>
    public void OnNoSceneModelAvailable()
    {
        StopRoomLoadWatchdog();
        Debug.LogWarning("[Lobby] 無法載入有效的 MR 房間資料，請重新掃描房間。", this);
        SetInitializationStatus(null);
        _roomModelLoaded = false;
        _cardsShown = false;
        PermissionParent.SetActive(false);
        PermissionDontAskAgain.SetActive(false);
        InstructionsPrefab.SetActive(false);
        NoSceneModelParent.SetActive(true); // Set this to true
    }

    public void OnNewSceneModelAvailable()
    {
        ShowRoomSetupCards();
    }

    private void OnRoomDataLoaded(Transform _)
    {
        _roomModelLoaded = true;
        Debug.Log("[RoomSetup] 階段=房間資料有效；等待玩家確認房間。", this);
        SetInitializationStatus(null);
        ShowRoomSetupCards();
    }

    /// <summary>
    /// Request scene data permission
    /// </summary>
    public void RequestScenePermission()
    {
        if (Permission.HasUserAuthorizedPermission(SCENE_PERMISSION))
        {
            ActOnPermissionGranted();
        }
        else
        {
            PermissionParent.SetActive(true);
            InstructionsPrefab.SetActive(false);

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionDenied += PermissionCallbacks_PermissionDenied;
            callbacks.PermissionGranted += PermissionCallbacks_PermissionGranted;
            callbacks.PermissionDeniedAndDontAskAgain += PermissionCallbacks_PermissionDeniedAndDontAskAgain;
            Permission.RequestUserPermission(SCENE_PERMISSION, callbacks);
        }
    }

    private IEnumerator WaitForRoomLoad()
    {
        yield return new WaitForSecondsRealtime(RoomLoadTimeout);
        _roomLoadWatchdog = null;
        if (!_cardsShown)
        {
            Debug.LogError($"[Lobby] 房間設定初始化逾時，roomReady={_roomModelLoaded}, " +
                           $"cameraReady={CameraRig.Instance != null || Camera.main != null}。", this);
            OnNoSceneModelAvailable();
        }
    }

    private void StopRoomLoadWatchdog()
    {
        if (_roomLoadWatchdog == null) return;
        StopCoroutine(_roomLoadWatchdog);
        _roomLoadWatchdog = null;
    }

    /// <summary>
    /// Show lobby when permission is granted
    /// </summary>
    private void ActOnPermissionGranted()
    {
        _permissionGranted = true;
        if (_showingTitle) return;
        SetInitializationStatus("正在讀取房間資料...");
        if (!_roomModelLoaded && _roomLoadWatchdog == null)
            _roomLoadWatchdog = StartCoroutine(WaitForRoomLoad());
        SceneApiDataLoaderReference.SetActive(true);// Set this to true
        GameSceneLoaderReference.SetActive(true);// Set this to true

        Debug.Log($"[Lobby] 空間權限就緒。房間資料已載入={_dataLoader.TryGetLoadedSceneRoot(out _)}。", this);
        ShowRoomSetupCards();
    }

    private void ShowRoomSetupCards()
    {
        if (_showingTitle || !_permissionGranted || _sceneTransitionRequested || _rescanning ||
            _cardsShown || _invalidCardConfiguration)
            return;

        if (!_roomModelLoaded && !_dataLoader.TryGetLoadedSceneRoot(out _)) return;
        _roomModelLoaded = true;
        var head = GetHeadView();
        if (ApplicationUtils.IsVR() && (OVRManager.instance == null ||
            !OVRPlugin.GetNodeOrientationValid(OVRPlugin.Node.EyeCenter) ||
            !OVRPlugin.GetNodePositionValid(OVRPlugin.Node.EyeCenter)))
            return;
        var verticalOffset = gameRulesPrefab != null
            ? gameRulesPrefab.ConfiguredShopVerticalOffset
            : Phantom.PhantomManager.DefaultShopVerticalOffset;
        if (!Phantom.UpgradeShopUI.TryGetPanelPose(head, FrontUiDepth.Metres, verticalOffset, out var pose))
            return;

        if (InstructionsPrefab.transform.childCount != 2 ||
            !InstructionsPrefab.transform.GetChild(0).TryGetComponent<Canvas>(out var firstCanvas) ||
            !InstructionsPrefab.transform.GetChild(1).TryGetComponent<Canvas>(out var secondCanvas))
        {
            Debug.LogError("[Lobby] 房間設定 Prefab 缺少原有的兩個 Canvas。", this);
            _invalidCardConfiguration = true;
            OnNoSceneModelAvailable();
            return;
        }

        Debug.Log("[Lobby] 開始顯示房間設定字卡。", this);
        PermissionParent.SetActive(false);
        PermissionDontAskAgain.SetActive(false);
        NoSceneModelParent.SetActive(false);
        PositionRoomSetupCards(pose);
        StyleCardHint(secondCanvas);
        StyleCardHint(firstCanvas, secondCanvas);
        MRForegroundUI.Apply(InstructionsPrefab);
        firstCanvas.enabled = true;
        secondCanvas.enabled = true;
        firstCanvas.gameObject.SetActive(true);
        secondCanvas.gameObject.SetActive(true);
        InstructionsPrefab.SetActive(true);
        _cardsShown = true;
        _inputReady = false;
        StopRoomLoadWatchdog();
        LogCardState(firstCanvas);
        LogCardState(secondCanvas);
        Debug.Log("[Lobby] 字卡顯示完成，等待控制器放開。", this);
    }

    private static Transform GetHeadView()
    {
        var head = CameraRig.Instance != null ? CameraRig.Instance.CenterEyeAnchor : null;
        return head != null && head.gameObject.activeInHierarchy ? head : Camera.main?.transform;
    }

    private void PositionRoomSetupCards(Pose pose)
    {
        var cards = InstructionsPrefab.transform;
        var ratio = FrontUiDepth.Metres / OriginalRoomCardDepth;
        cards.SetParent(null, true);
        cards.localScale = _roomCardsBaseScale * ratio;
        cards.SetPositionAndRotation(pose.position, pose.rotation);
        var offset = cards.right * (roomCardCenterOffset * ratio);
        cards.GetChild(0).SetPositionAndRotation(cards.position + offset, cards.rotation);
        cards.GetChild(1).SetPositionAndRotation(cards.position - offset, cards.rotation);
    }

    private void PositionNoticeCards()
    {
        foreach (var (root, baseScale) in _noticeCards)
        {
            if (!root.activeSelf) continue;
            if (_cardView == null)
                _cardView = CameraRig.Instance != null ? CameraRig.Instance.CenterEyeAnchor : Camera.main?.transform;
            if (_cardView == null) return;

            var depth = FrontUiDepth.CameraPlaneDistance(_cardView.forward.y);
            root.transform.localScale = baseScale * (depth / OriginalRoomCardDepth);
            MRForegroundUI.PositionCard(root.transform, _cardView, distance: depth, verticalOffset: 0f);
            MRForegroundUI.Apply(root);
        }
    }

    private static void LogCardState(Canvas card)
    {
        var modal = card.transform.Find("Modal");
        Debug.Log($"[Lobby] 字卡 {card.name}: active={card.gameObject.activeInHierarchy}, " +
                  $"canvas={card.enabled}, modal={modal != null && modal.gameObject.activeInHierarchy}, " +
                  $"world={card.transform.position:F3}, scale={card.transform.lossyScale:F4}。", card);
    }

    /// <summary>
    /// Handle denied permission states
    /// </summary>
    /// <param name="dontAskAgain">Whether the user has clicked the 'DontAskAgain' checkbox on the permission dialog</param>
    private void ActOnPermissionDenied(bool dontAskAgain = false)
    {
        SetInitializationStatus(null);
        if (dontAskAgain)
        {
            PermissionParent.SetActive(false);
            PermissionDontAskAgain.SetActive(true);
        }
        else
        {
            PermissionParent.SetActive(true);
            PermissionDontAskAgain.SetActive(false);
        }

        SceneApiDataLoaderReference.SetActive(false);
        InstructionsPrefab.SetActive(false);
        NoSceneModelParent.SetActive(false);
    }

    private void SetInitializationStatus(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            if (_statusCanvas != null) _statusCanvas.enabled = false;
            return;
        }

        if (_statusCanvas == null)
        {
            var head = GetHeadView();
            if (head == null || startupFont == null) return;
            var root = new GameObject("PHANTO Room Setup Status", typeof(RectTransform), typeof(Canvas));
            _statusCanvas = root.GetComponent<Canvas>();
            _statusCanvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)root.transform;
            rect.SetParent(head, false);
            rect.sizeDelta = new Vector2(1200f, 100f);
            rect.localScale = Vector3.one * 0.001f;

            var labelObject = new GameObject("Status", typeof(RectTransform), typeof(TextMeshProUGUI));
            var labelRect = (RectTransform)labelObject.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            _statusText = labelObject.GetComponent<TextMeshProUGUI>();
            _statusText.font = startupFont;
            _statusText.fontSize = 38f;
            _statusText.color = Color.white;
            _statusText.alignment = TextAlignmentOptions.Center;
            _statusText.textWrappingMode = TextWrappingModes.NoWrap;
            MRForegroundUI.Apply(root);
        }

        _statusText.text = message;
        _statusCanvas.enabled = true;
        FrontUiDepth.PlaceHeadChild(_statusCanvas.transform, OriginalCoverDepth, 0.0008f);
    }

    internal void PermissionCallbacks_PermissionDeniedAndDontAskAgain(string permissionName)
    {
        Debug.Log($"{permissionName} PermissionDeniedAndDontAskAgain");
        ActOnPermissionDenied(true);
    }

    internal void PermissionCallbacks_PermissionGranted(string permissionName)
    {
        ActOnPermissionGranted();
        Debug.Log($"{permissionName} PermissionCallbacks_PermissionGranted");
    }

    internal void PermissionCallbacks_PermissionDenied(string permissionName)
    {
        Debug.Log($"{permissionName} PermissionCallbacks_PermissionDenied");
        ActOnPermissionDenied();
    }
}
