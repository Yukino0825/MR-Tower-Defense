// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
using System.Collections;
using Oculus.Haptics;
using Phanto.Audio.Scripts;
using Phantom.Environment.Scripts;
using PhantoUtils;
using PhantoUtils.VR;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
    [SerializeField] private Texture2D welcomeCardArtwork;
    [SerializeField] private TMP_FontAsset loadingFont;
    [SerializeField, Tooltip("Log unscaled GameScene loading milestones and overlapping work.")]
    private bool logGameSceneLoading;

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
        ApplyWelcomeArtwork();
        MRForegroundUI.Apply(_menuButton.gameObject);

        _sceneDataLoader = FindAnyObjectByType<SceneDataLoader>();
        if (_sceneDataLoader != null)
            _sceneDataLoader.NoSceneModelAvailable.AddListener(ReturnForMissingRoom);
    }

    private void ApplyWelcomeArtwork()
    {
        if (welcomeCardArtwork == null) return;

        var card = (RectTransform)_menuButton.transform;
        var prompt = card.Find("Button")?.GetComponent<TextMeshProUGUI>();
        if (prompt == null) return;
        const float footerHeight = 145f;
        const float footerGap = 12f;
        const float artworkSlotAspect = 688f / 936f;
        var width = card.rect.width;
        var artworkSlotHeight = width / artworkSlotAspect;
        var textureAspect = (float)welcomeCardArtwork.width / welcomeCardArtwork.height;
        var artworkWidth = Mathf.Min(width, artworkSlotHeight * textureAspect);
        var artworkHeight = artworkWidth / textureAspect;
        card.sizeDelta = new Vector2(width, artworkSlotHeight + footerGap + footerHeight);
        foreach (var name in new[] { "background", "logo", "Instructions" })
        {
            var legacy = card.Find(name);
            if (legacy != null) legacy.gameObject.SetActive(false);
        }
        if (card.TryGetComponent<Mask>(out var mask)) mask.enabled = false;
        if (card.TryGetComponent<Image>(out var background)) background.enabled = false;

        var artwork = new GameObject("Ghost Welcome Artwork", typeof(RectTransform), typeof(RawImage))
            .GetComponent<RawImage>();
        var rect = artwork.rectTransform;
        rect.SetParent(card, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, (artworkHeight - artworkSlotHeight) * 0.5f);
        rect.sizeDelta = new Vector2(artworkWidth, artworkHeight);
        artwork.texture = welcomeCardArtwork;
        artwork.raycastTarget = false;

        var footer = new GameObject("Welcome Controls", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        var footerRect = footer.rectTransform;
        footerRect.SetParent(card, false);
        footerRect.anchorMin = footerRect.anchorMax = footerRect.pivot = new Vector2(0.5f, 0f);
        footerRect.anchoredPosition = Vector2.zero;
        footerRect.sizeDelta = new Vector2(width, footerHeight);
        footer.color = new Color32(35, 17, 52, 250);
        footer.raycastTarget = false;

        var promptRect = prompt.rectTransform;
        promptRect.SetParent(footerRect, false);
        promptRect.anchorMin = promptRect.anchorMax = promptRect.pivot = new Vector2(0.5f, 0.5f);
        promptRect.anchoredPosition3D = Vector3.zero;
        promptRect.sizeDelta = new Vector2(width - 48f, footerHeight - 34f);
        prompt.text = "按下右扳機開始遊戲\n按下左扳機返回大廳";
        prompt.fontSize = 32f;
        prompt.enableAutoSizing = false;
        prompt.lineSpacing = 8f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.textWrappingMode = TextWrappingModes.NoWrap;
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
            if (!GameSceneLoading.TryBegin(loadingFont, logGameSceneLoading,
                    "StartInputAccepted")) return;
            BeginTransition(Controller.Right);
            _menuButton.gameObject.SetActive(false);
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
