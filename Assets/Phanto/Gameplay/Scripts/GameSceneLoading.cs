using System;
using System.Collections;
using PhantoUtils;
using PhantoUtils.VR;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Owns one requested GameScene transition and its temporary loading card.</summary>
internal sealed class GameSceneLoading : MonoBehaviour
{
    private const string GameScene = "GameScene";
    private const string LoadingMessage = "遊戲載入中，請稍候...";
    private const double TransitionTimeout = 60.0;
    private static GameSceneLoading _active;

    private Canvas _canvas;
    private TextMeshProUGUI _message;
    private AsyncOperation _sceneLoad;
    private Scene _loadedGame;
    private double _requestedAt;
    private double _activatedAt;
    private double _placementReadyAt;
    private double _placementConfirmedAt;
    private double _activationRequestedAt;
    private double _returnRequestedAt;
    private bool _placementReady;
    private bool _diagnostics;
    private bool _failed;
    private bool _returning;
    private bool _gameSceneActivated;

    internal static bool TryBegin(TMP_FontAsset font, bool diagnostics, string source)
    {
        if (_active != null) return false;

        var requestedAt = Time.realtimeSinceStartupAsDouble;
        var root = new GameObject("Game Scene Loading");
        var transition = root.AddComponent<GameSceneLoading>();
        _active = transition;
        transition._requestedAt = requestedAt;
        transition._diagnostics = diagnostics;
        transition.Write(source, requestedAt);
        DontDestroyOnLoad(root);
        transition.CreateCard(font);
        transition.PositionCard();
        SceneManager.sceneLoaded += transition.OnSceneLoaded;
        SceneManager.sceneUnloaded += transition.OnSceneUnloaded;
        transition.StartCoroutine(transition.LoadGameScene());
        return true;
    }

    private static bool OwnsScene(Scene scene) =>
        _active != null && _active._gameSceneActivated && _active._loadedGame == scene;

    internal static void Mark(Scene scene, string stage, double startedAt = -1)
    {
        if (!OwnsScene(scene)) return;
        _active.Trace(stage, startedAt);
        switch (stage)
        {
            case "MRRoomLoadStarted":
                _active._message.text = "正在讀取房間資料...";
                break;
            case "MRRoomDataReady":
                _active._message.text = "正在進行空間定位...";
                break;
            case "MRWorldAligned":
                _active._message.text = "空間定位完成，正在建立場景網格與導航資料...";
                break;
            case "NavMeshValidated":
                _active._message.text = "空間安全檢查完成，正在準備據點放置...";
                break;
        }
    }

    internal static void PlacementReady(Scene scene)
    {
        if (!OwnsScene(scene)) return;
        _active._placementReady = true;
        _active._placementReadyAt = Time.realtimeSinceStartupAsDouble;
        _active._canvas.enabled = false;
        _active.Trace("PlacementInputReady");
    }

    internal static void PreparationReady(Scene scene)
    {
        if (!OwnsScene(scene)) return;
        _active.Trace("GameInputReady");
        _active.Trace("PlacementConfirmedToPreparation", _active._placementConfirmedAt);
        _active.Close();
    }

    internal static void PlacementConfirmed(Scene scene)
    {
        if (!OwnsScene(scene)) return;
        _active._placementConfirmedAt = Time.realtimeSinceStartupAsDouble;
        _active.Trace("PlacementConfirmed", _active._placementReadyAt);
    }

    internal static bool HandOffToRoomError(Scene scene)
    {
        if (!OwnsScene(scene)) return false;
        var diagnostics = _active._diagnostics;
        _active.Trace("RoomSetupFailed");
        _active.Close();
        return diagnostics;
    }

    private IEnumerator LoadGameScene()
    {
        // Render the feedback before Unity starts integrating scene assets.
        yield return null;
        var loadStarted = Time.realtimeSinceStartupAsDouble;
        Trace("SceneLoadStarted");
        try
        {
            _sceneLoad = SceneManager.LoadSceneAsync(GameScene, LoadSceneMode.Single);
        }
        catch (Exception error)
        {
            Debug.LogException(error, this);
        }

        if (_sceneLoad == null)
        {
            Fail("無法開始載入遊戲場景");
            yield break;
        }

        // Only the diagnostic path gates activation, and only for an already
        // requested transition. This makes Unity's 0.9 boundary observable.
        if (_diagnostics)
        {
            _sceneLoad.allowSceneActivation = false;
            while (_sceneLoad.progress < 0.9f && Time.realtimeSinceStartupAsDouble < loadStarted + TransitionTimeout)
                yield return null;

            if (_sceneLoad.progress >= 0.9f)
                Trace("SceneAssetsReady", loadStarted);
            _activationRequestedAt = Time.realtimeSinceStartupAsDouble;
            Trace("SceneActivationRequested");
            _sceneLoad.allowSceneActivation = true;
        }

        while (!_sceneLoad.isDone && Time.realtimeSinceStartupAsDouble < loadStarted + TransitionTimeout)
            yield return null;

        if (!_sceneLoad.isDone)
            Fail("載入遊戲逾時");
        else if (!_gameSceneActivated)
            Fail("遊戲場景未啟用");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;

        if (scene.name == GameScene && _sceneLoad != null && !_gameSceneActivated)
        {
            _loadedGame = scene;
            _gameSceneActivated = true;
            _activatedAt = Time.realtimeSinceStartupAsDouble;
            Trace("SceneActivated", _activationRequestedAt > 0 ? _activationRequestedAt : -1);
            if (_failed && !_returning)
            {
                _failed = false;
                _message.text = LoadingMessage;
            }
        }
        else
        {
            Close();
        }
    }

    private void OnSceneUnloaded(Scene scene)
    {
        if (_gameSceneActivated && scene == _loadedGame) Close();
    }

    private void Update()
    {
        if (_returning)
        {
            if (_returnRequestedAt > 0 && Time.realtimeSinceStartupAsDouble >= _returnRequestedAt + TransitionTimeout)
            {
                _returnRequestedAt = 0;
                _message.text = "系統仍在載入，請從 Quest 選單關閉遊戲後重開";
            }
            return;
        }
        if (!_failed && _gameSceneActivated && !_placementReady &&
            Time.realtimeSinceStartupAsDouble >= _activatedAt + TransitionTimeout)
            Fail("遊戲場景初始化逾時");

        if (!_failed || !OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger, OVRInput.Controller.LTouch)) return;
        _returning = true;
        _returnRequestedAt = Time.realtimeSinceStartupAsDouble;
        _message.text = "正在返回大廳...";
        try
        {
            LobbyManager.ReloadLobby();
            // A native scene load cannot be cancelled. Let the queued lobby
            // load complete and clean up this card on its sceneLoaded event.
        }
        catch (Exception error)
        {
            _returning = false;
            _message.text = "無法返回大廳，按左扳機重試";
            Debug.LogException(error, this);
        }
    }

    private void LateUpdate() => PositionCard();

    private void PositionCard()
    {
        if (!_canvas.enabled) return;
        var head = CameraRig.Instance != null ? CameraRig.Instance.CenterEyeAnchor : Camera.main?.transform;
        if (head != null) MRForegroundUI.PositionCard(_canvas.transform, head, distance: FrontUiDepth.Metres,
            verticalOffset: 0f);
    }

    private void CreateCard(TMP_FontAsset font)
    {
        _canvas = new GameObject("Loading Card", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        _canvas.transform.SetParent(transform, false);
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.sortingOrder = 100;
        var rect = (RectTransform)_canvas.transform;
        rect.sizeDelta = new Vector2(640f, 180f);
        rect.localScale = Vector3.one * 0.0012f;

        var panel = new GameObject("Background", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        Fill(panel.rectTransform, rect);
        panel.color = new Color32(35, 17, 52, 250);
        panel.raycastTarget = false;

        _message = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        Fill(_message.rectTransform, rect);
        _message.rectTransform.offsetMin = new Vector2(20f, 12f);
        _message.rectTransform.offsetMax = new Vector2(-20f, -12f);
        if (font != null)
        {
            _message.font = font;
            _message.fontSharedMaterial = font.material;
        }
        else
        {
            Debug.LogError("[GameLoad] Missing loading-card TMP font reference.", this);
        }
        _message.fontSize = 40f;
        _message.alignment = TextAlignmentOptions.Center;
        _message.raycastTarget = false;
        _message.text = LoadingMessage;
        MRForegroundUI.Apply(_canvas.gameObject);
    }

    private static void Fill(RectTransform child, RectTransform parent)
    {
        child.SetParent(parent, false);
        child.anchorMin = Vector2.zero;
        child.anchorMax = Vector2.one;
        child.offsetMin = child.offsetMax = Vector2.zero;
    }

    private void Fail(string reason)
    {
        _failed = true;
        _message.text = $"{reason}\n按左扳機返回大廳";
        Debug.LogError($"[GameLoad] {reason}", this);
        Trace("TransitionFailed");
    }

    private void Trace(string stage, double startedAt = -1) =>
        Write(stage, Time.realtimeSinceStartupAsDouble, startedAt);

    private void Write(string stage, double now, double startedAt = -1)
    {
        if (!_diagnostics) return;
        var duration = startedAt >= 0 ? $" durationMs={(now - startedAt) * 1000:F1}" : string.Empty;
        Debug.Log($"[GameLoad] id={GetEntityId()} stage={stage} realtime={now:F3} " +
                  $"elapsedMs={(now - _requestedAt) * 1000:F1}{duration}", this);
    }

    private void Close()
    {
        _canvas.enabled = false;
        if (_active == this) _active = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        StopAllCoroutines();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (_active == this) _active = null;
        if (_sceneLoad != null && !_sceneLoad.isDone) _sceneLoad.allowSceneActivation = true;
    }
}
