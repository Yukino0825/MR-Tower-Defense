// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
using System.Collections;
using Oculus.Haptics;
using Phanto.Audio.Scripts;
using Phantom.Environment.Scripts;
using PhantoUtils;
using PhantoUtils.VR;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Shows the game menu after the tutorial scene has loaded its room data.
/// </summary>
[MetaCodeSample("Phanto")]
public class TutorialManager : MonoBehaviour
{
    public const KeyCode ACTION_KEY = KeyCode.Alpha1;
    private const KeyCode ACTION2_KEY = KeyCode.Alpha2;
    private const string WINDOW_CLOSE_CLIP = "WindowClose";

    [SerializeField] private float startDelayTime = 1.5f;
    [SerializeField] private TutorialPageData[] tutorialPages;
    [SerializeField] private float overrideEnableAnimTime = 0.15f;
    [SerializeField] private float overrideEnableAnimScale = 0.5f;
    [SerializeField] private float overrideButtonBlinkTime = 0.2f;
    [SerializeField] private PhantoGooSfxManager soundManager;
    [SerializeField] private AudioSource showPageSound;
    [SerializeField] private GameObject modalDebug;
    [SerializeField] private HapticCollection uiHaptics;

    [Header("Welcome card layout")]
    private const float OriginalWelcomeCardDepth = 1.2f;
    [SerializeField, Min(0.1f)] private float welcomeCardScaleMultiplier = 1.8f;

    private TutorialContinueButton _menuButton;
    private Transform _menuCanvas;
    private Vector3 _menuBaseScale;
    private SceneDataLoader _sceneDataLoader;
    private bool _menuScheduled;
    private bool _inputReady;
    private bool _sceneTransitionRequested;

    [Serializable]
    public struct TutorialPageData
    {
        public string id;
        public GameObject pageUI;
        public OVRInput.RawButton actionButton;
        public OVRInput.RawButton actionButton2;
        public bool visible;
        public bool waitForPhantoms;
        public int completeTries;
    }

    private void Awake()
    {
        foreach (var page in tutorialPages)
            if (page.pageUI != null) page.pageUI.SetActive(false);

        if (modalDebug != null) modalDebug.SetActive(false);

        _menuButton = tutorialPages[0].pageUI.GetComponent<TutorialContinueButton>();
        _menuButton.SetAnimationTime(overrideEnableAnimTime);
        _menuButton.SetButtonScale(overrideEnableAnimScale);
        _menuButton.SetButtonBlinkTime(overrideButtonBlinkTime);
        var canvas = _menuButton.GetComponentInParent<Canvas>(true);
        _menuCanvas = canvas.transform;
        if (canvas.TryGetComponent<SoftParent>(out var handFollow))
            handFollow.enabled = false;

        _menuBaseScale = _menuCanvas.localScale * welcomeCardScaleMultiplier;
        MRForegroundUI.Apply(_menuButton.gameObject);

        _sceneDataLoader = FindAnyObjectByType<SceneDataLoader>();
        if (_sceneDataLoader != null)
            _sceneDataLoader.NoSceneModelAvailable.AddListener(ReturnForMissingRoom);
    }

    private void OnDestroy()
    {
        if (_sceneDataLoader != null)
            _sceneDataLoader.NoSceneModelAvailable.RemoveListener(ReturnForMissingRoom);
    }

    private void ReturnForMissingRoom()
    {
        if (_sceneTransitionRequested) return;
        _sceneTransitionRequested = true;
        LobbyManager.ReloadLobby();
    }

    private IEnumerator Start()
    {
        yield return new WaitUntil(() => PhantoGooSfxManager.Instance != null);
        PhantoGooSfxManager.Instance.StartTutorialMusic();
    }

    public void OnSceneDataLoaded()
    {
        if (_menuScheduled) return;
        _menuScheduled = true;
        StartCoroutine(ShowMenu());
    }

    private IEnumerator ShowMenu()
    {
        yield return new WaitForSeconds(startDelayTime);
        _menuButton.gameObject.SetActive(true);
        if (showPageSound != null) showPageSound.Play();
    }

    private void LateUpdate()
    {
        if (!_menuButton.isActiveAndEnabled) return;

        var head = CameraRig.Instance != null ? CameraRig.Instance.CenterEyeAnchor : Camera.main?.transform;
        if (head == null) return;
        var distance = FrontUiDepth.UprightCardDistance(head.forward.y);
        _menuCanvas.localScale = _menuBaseScale * (distance / OriginalWelcomeCardDepth);
        MRForegroundUI.PositionCard(_menuCanvas, head, upright: true, distance: distance, verticalOffset: 0f);
    }

    private void Update()
    {
        if (_sceneTransitionRequested || !_menuButton.isActiveAndEnabled || !_menuButton.GetButtonActive()) return;

        if (!_inputReady)
        {
            _inputReady = !OVRInput.Get(OVRInput.RawButton.Any, OVRInput.Controller.LTouch) &&
                          !OVRInput.Get(OVRInput.RawButton.Any, OVRInput.Controller.RTouch);
            return;
        }

        var menu = tutorialPages[0];
        if (OVRInput.GetDown(menu.actionButton2, OVRInput.Controller.RTouch) ||
            ApplicationUtils.ReadKeyboardShortcut(ACTION2_KEY))
        {
            BeginTransition(Controller.Right);
            SceneManager.LoadSceneAsync("GameScene");
        }
        else if (OVRInput.GetDown(menu.actionButton, OVRInput.Controller.LTouch) ||
                 ApplicationUtils.ReadKeyboardShortcut(ACTION_KEY))
        {
            Debug.Log("[WelcomeMenu] 左扳機：返回大廳。", this);
            BeginTransition(Controller.Left);
            LobbyManager.ReloadLobby();
        }
    }

    private void BeginTransition(Controller controller)
    {
        _sceneTransitionRequested = true;
        if (uiHaptics != null && uiHaptics.TryGetPlayer(WINDOW_CLOSE_CLIP, out var player))
            player.Play(controller);

        if (soundManager == null) soundManager = FindAnyObjectByType<PhantoGooSfxManager>();
        if (soundManager != null) soundManager.StopMusic(true);
    }

}
