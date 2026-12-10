// Copyright (c) Meta Platforms, Inc. and affiliates.

using System;
using Meta.XR.Samples;
using Oculus.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using PhantoUtils;
using PhantoUtils.VR;

namespace Phantom
{
    [MetaCodeSample("Phanto")]
    public sealed class UpgradeShopUI : MonoBehaviour
    {
        public enum UpgradeTarget
        {
            Weapon,
            Turret
        }

        public enum UpgradeStat
        {
            Damage,
            FireRate
        }

        private const float CanvasWidth = 1200f;
        private const float CanvasHeight = 560f;
        private static readonly Color FilledUpgradeLevelColor = new Color(0.08f, 0.58f, 1f, 1f);

        private const float MinimumRayLength = 3f;
        private const OVRInput.Controller RightController = OVRInput.Controller.RTouch;
        private const OVRInput.RawButton SelectButton = OVRInput.RawButton.RIndexTrigger;

        private Transform _rightControllerAnchor;
        private Canvas _shopCanvas;
        private RectTransform _shopRect;
        private PointableCanvas _pointableCanvas;
        private PointableCanvasModule _inputModule;
        private LineRenderer _pointerRay;
        private UniqueIdentifier _pointerId;
        private Pose _pointerPose;
        private bool _pointerOverPanel;
        private bool _pointerPressed;
        private bool _waitForTriggerRelease;
        private int _openedFrame;
        private PhantomManager _match;
        private TMP_FontAsset _font;
        private TextMeshProUGUI _upgradeAvailability;
        private float _distance;
        private float _verticalOffset;
        private float _canvasScale;
        private readonly (UpgradeTarget Target, UpgradeStat Stat, Image[] Levels, Button Plus)[,] _rows =
            new (UpgradeTarget, UpgradeStat, Image[], Button)[2, 2];

        public bool IsOpen => _shopCanvas != null && _shopCanvas.gameObject.activeSelf;

        public event Action<UpgradeTarget, UpgradeStat> UpgradeRequested;
        public event Action<bool> ShopOpenStateChanged;

        public void Initialize(PhantomManager match, TMP_FontAsset font,
            float distance, float verticalOffset, float canvasScale)
        {
            if (match == null)
            {
                Debug.LogError($"{nameof(UpgradeShopUI)} requires a match.", this);
                enabled = false;
                return;
            }

            if (_shopCanvas != null)
            {
                Debug.LogError($"{nameof(UpgradeShopUI)} has already been initialized.", this);
                return;
            }

            _match = match;
            _font = font;
            _distance = distance;
            _verticalOffset = verticalOffset;
            _canvasScale = canvasScale;
        }

        private void Update()
        {
            if (_match == null || !_match.CanOpenUpgradeShop)
            {
                SetOpen(false);
                return;
            }

            if (OVRInput.GetDown(OVRInput.Button.Two, RightController))
                SetOpen(!IsOpen);

            if (!IsOpen) return;
            if (_inputModule == null || !_inputModule.isActiveAndEnabled)
            {
                SetOpen(false);
                return;
            }

            // On first activation PointableCanvas registers with the module in Start.
            if (Time.frameCount != _openedFrame) UpdatePointer();
        }

        public void SetOpen(bool open)
        {
            if (IsOpen == open) return;
            if (open)
            {
                if (_match == null || !_match.CanOpenUpgradeShop || !TryPrepareOpen()) return;
                _waitForTriggerRelease = true;
                _openedFrame = Time.frameCount;
                _shopCanvas.gameObject.SetActive(true);
                RefreshLevels();
            }
            else
            {
                ClearPointer();
                _pointerRay.enabled = false;
                _shopCanvas.gameObject.SetActive(false);
            }
            ShopOpenStateChanged?.Invoke(open);
        }

        private void OnDisable() => SetOpen(false);

        private void OnDestroy()
        {
            if (_pointerId != null) UniqueIdentifier.Release(_pointerId);
            if (_shopCanvas != null) Destroy(_shopCanvas.gameObject);
        }

        private bool TryPrepareOpen()
        {
            var rig = CameraRig.Instance;
            if (rig == null || rig.OVRCameraRig == null || !HasRightController ||
                !OVRPlugin.GetNodeOrientationValid(OVRPlugin.Node.EyeCenter) ||
                !OVRPlugin.GetNodePositionValid(OVRPlugin.Node.EyeCenter)) return false;

            var head = rig.CenterEyeAnchor;
            if (head == null || !head.gameObject.activeInHierarchy)
                head = Camera.main?.transform;
            _rightControllerAnchor = rig.RightControllerAnchor;
            if (head == null || !head.gameObject.activeInHierarchy || _rightControllerAnchor == null ||
                !_rightControllerAnchor.gameObject.activeInHierarchy) return false;

            var eventSystem = EventSystem.current;
            if (eventSystem == null || !eventSystem.TryGetComponent(out _inputModule) ||
                !_inputModule.isActiveAndEnabled)
            {
                Debug.LogWarning("[UpgradeShop] The runtime PointableCanvasModule is unavailable.", this);
                return false;
            }

            var heading = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (heading.sqrMagnitude < 0.0001f)
                heading = Vector3.Cross(Vector3.ProjectOnPlane(head.right, Vector3.up), Vector3.up);
            if (heading.sqrMagnitude < 0.0001f) return false;
            heading.Normalize();

            if (_shopCanvas == null) _shopCanvas = CreateShopCanvas();
            _shopRect.SetPositionAndRotation(head.position + heading * _distance + Vector3.up * _verticalOffset,
                Quaternion.LookRotation(heading, Vector3.up));
            return true;
        }

        private static bool HasRightController =>
            (OVRInput.GetConnectedControllers() & RightController) != 0;

        private void UpdatePointer()
        {
            if (_rightControllerAnchor == null || !_rightControllerAnchor.gameObject.activeInHierarchy ||
                !HasRightController || !OVRInput.GetControllerOrientationValid(RightController) ||
                !OVRInput.GetControllerPositionValid(RightController))
            {
                ClearPointer();
                _pointerRay.enabled = false;
                _waitForTriggerRelease = true;
                return;
            }

            var triggerHeld = OVRInput.Get(SelectButton, RightController);
            var canPress = !_waitForTriggerRelease;
            if (!triggerHeld) _waitForTriggerRelease = false;

            var ray = new Ray(_rightControllerAnchor.position, _rightControllerAnchor.forward);
            var maxLength = Mathf.Max(MinimumRayLength, _distance + 1f);
            var point = ray.GetPoint(maxLength);
            var hitPanel = TryHitPanel(ray, maxLength, out var panelPoint);
            if (hitPanel) point = panelPoint;

            _pointerRay.enabled = true;
            _pointerRay.SetPosition(0, ray.origin);
            _pointerRay.SetPosition(1, point);
            _pointerRay.startColor = _pointerRay.endColor = hitPanel ? Color.cyan : new Color(0.75f, 0.9f, 1f, 0.55f);

            if (!hitPanel)
            {
                ClearPointer();
                return;
            }

            _pointerPose = new Pose(point, _rightControllerAnchor.rotation);
            SendPointer(_pointerOverPanel ? PointerEventType.Move : PointerEventType.Hover);
            _pointerOverPanel = true;

            if (canPress && !_pointerPressed && OVRInput.GetDown(SelectButton, RightController))
            {
                SendPointer(PointerEventType.Select);
                _pointerPressed = true;
            }
            else if (_pointerPressed && !triggerHeld)
            {
                SendPointer(PointerEventType.Unselect);
                _pointerPressed = false;
            }
        }

        private bool TryHitPanel(Ray ray, float maxLength, out Vector3 point)
        {
            point = default;
            var normal = _shopRect.forward;
            var plane = new Plane(-normal, _shopRect.position);
            if (Vector3.Dot(normal, ray.direction) <= 0f || !plane.Raycast(ray, out var distance) ||
                distance > maxLength) return false;

            point = ray.GetPoint(distance);
            return _shopRect.rect.Contains(_shopRect.InverseTransformPoint(point));
        }

        private void SendPointer(PointerEventType type) =>
            _pointableCanvas.ProcessPointerEvent(new PointerEvent(_pointerId.ID, type, _pointerPose));

        private void ClearPointer()
        {
            // Cancel clears the module's press and selection without turning a held trigger into a click.
            if (_pointerOverPanel && _pointableCanvas != null) SendPointer(PointerEventType.Cancel);
            _pointerOverPanel = false;
            _pointerPressed = false;
        }

        private Canvas CreateShopCanvas()
        {
            var canvasObject = new GameObject("UpgradeShopCanvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.SetActive(false);
            canvasObject.transform.SetParent(transform, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 3;

            _shopRect = (RectTransform)canvasObject.transform;
            _shopRect.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
            _shopRect.localScale = Vector3.one * _canvasScale;
            canvasObject.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;

            var panelObject = new GameObject("Panel",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObject.transform.SetParent(canvasObject.transform, false);
            var panelRect = (RectTransform)panelObject.transform;
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panelObject.GetComponent<Image>().color =
                new Color(0.75f, 0.75f, 0.75f, PhantomManager.RightHandUiPanelOpacity);

            _font = _font != null ? _font : FindAnyObjectByType<TMP_Text>()?.font;
            CreateText(panelObject.transform, "Title", "升級商店", new Vector2(0f, 218f),
                new Vector2(560f, 72f), 54f);
            CreateColumn(panelObject.transform, UpgradeTarget.Weapon, "武器提升", -300f);
            CreateColumn(panelObject.transform, UpgradeTarget.Turret, "砲台提升", 300f);

            _upgradeAvailability = CreateText(panelObject.transform, "UpgradeAvailability", string.Empty,
                new Vector2(0f, -241f), new Vector2(1120f, 44f), 30f);

            if (Debug.isDebugBuild)
            {
                var test = CreateButton(panelObject.transform, "PointerTest", new Vector2(431f, 218f),
                    new Vector2(240f, 54f));
                CreateText(test.transform, "Label", "指向測試", Vector2.zero, new Vector2(240f, 54f), 32f);
                test.onClick.AddListener(() =>
                {
                    if (IsOpen && _match != null && _match.CanOpenUpgradeShop)
                        Debug.Log("[UpgradeShop] Right trigger pointer click.", this);
                });
            }

            MRForegroundUI.Apply(canvasObject);
            _pointableCanvas = canvasObject.AddComponent<PointableCanvas>();
            _pointableCanvas.InjectAllPointableCanvas(canvas);
            _pointerId = UniqueIdentifier.Generate(Context.Global.GetInstance(), this);

            var rayObject = new GameObject("UpgradeShopPointerRay");
            rayObject.transform.SetParent(canvasObject.transform, false);
            _pointerRay = rayObject.AddComponent<LineRenderer>();
            _pointerRay.useWorldSpace = true;
            _pointerRay.positionCount = 2;
            _pointerRay.startWidth = _pointerRay.endWidth = 0.003f;
            _pointerRay.sharedMaterial = panelObject.GetComponent<Image>().material;
            _pointerRay.sortingOrder = canvas.sortingOrder + 1;
            _pointerRay.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pointerRay.receiveShadows = false;
            _pointerRay.enabled = false;
            return canvas;
        }

        private void CreateColumn(Transform parent, UpgradeTarget target, string heading, float centerX)
        {
            CreateText(parent, $"{target}Heading", heading, new Vector2(centerX, 126f),
                new Vector2(480f, 60f), 38f);

            CreateUpgradeRow(parent, target, UpgradeStat.Damage, "傷害", centerX, 20f);
            CreateUpgradeRow(parent, target, UpgradeStat.FireRate, "射速", centerX, -150f);
        }

        private void CreateUpgradeRow(Transform parent, UpgradeTarget target, UpgradeStat stat,
            string label, float centerX, float y)
        {
            CreateText(parent, $"{target}{stat}Label", label, new Vector2(centerX - 220f, y),
                new Vector2(100f, 60f), 34f);

            var firstSlotX = centerX - 135f;
            var levelImages = new Image[PhantomManager.MaxUpgradeLevel];
            for (var level = 0; level < levelImages.Length; level++)
            {
                var slot = CreateRect(parent, $"{target}{stat}Level{level + 1}",
                    new Vector2(58f, 36f), new Vector2(firstSlotX + level * 70f, y));
                var image = slot.gameObject.AddComponent<Image>();
                image.sprite = GetRoundedSprite();
                image.type = Image.Type.Sliced;
                image.color = new Color(0.1f, 0.1f, 0.1f, 0.04f);
                levelImages[level] = image;
                var outline = slot.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.05f, 0.05f, 0.05f, 1f);
                outline.effectDistance = new Vector2(2f, 2f);
                outline.useGraphicAlpha = false;
            }

            var plus = CreateButton(parent, $"{target}{stat}Plus",
                new Vector2(centerX + 225f, y), new Vector2(64f, 64f));
            CreateText(plus.transform, "PlusLabel", "+", Vector2.zero, new Vector2(64f, 64f), 54f);
            _rows[(int)target, (int)stat] = (target, stat, levelImages, plus);
            plus.interactable = false;
            plus.onClick.AddListener(() =>
            {
                if (_match == null || !_match.CanRequestShopUpgrade(target, stat)) return;
                UpgradeRequested?.Invoke(target, stat);
                RefreshLevels();
            });
        }

        private void RefreshLevels()
        {
            _upgradeAvailability.text = _match.SimulatesShopUpgrades
                ? "模擬升級模式－暫不影響實際戰鬥能力"
                : "正式升級功能尚未開放";
            foreach (var row in _rows)
            {
                var level = _match.GetShopUpgradeLevel(row.Target, row.Stat);
                for (var i = 0; i < row.Levels.Length; i++)
                    row.Levels[i].color = i < level ? FilledUpgradeLevelColor : new Color(0.1f, 0.1f, 0.1f, 0.04f);
                row.Plus.interactable = _match.CanRequestShopUpgrade(row.Target, row.Stat);
            }
        }

        private Button CreateButton(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var rect = CreateRect(parent, name, size, position);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = GetRoundedSprite();
            image.type = Image.Type.Sliced;
            image.color = new Color(0.74f, 0.74f, 0.74f, 0.9f);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.colors = new ColorBlock
            {
                normalColor = image.color,
                highlightedColor = new Color(0.88f, 0.88f, 0.88f, 0.95f),
                pressedColor = new Color(0.55f, 0.55f, 0.55f, 1f),
                selectedColor = image.color,
                disabledColor = new Color(0.65f, 0.65f, 0.65f, 0.5f),
                colorMultiplier = 1f,
                fadeDuration = 0.1f
            };
            return button;
        }

        private TextMeshProUGUI CreateText(Transform parent, string name, string value, Vector2 position,
            Vector2 size, float fontSize)
        {
            var rect = CreateRect(parent, name, size, position);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.font = _font;
            text.fontSize = fontSize;
            text.color = new Color(0.06f, 0.06f, 0.06f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 size, Vector2 position)
        {
            var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            var rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Sprite GetRoundedSprite()
        {
            return Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
        }

    }
}
