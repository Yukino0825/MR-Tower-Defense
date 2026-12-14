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
        private const float HealingSectionHeight = 184f;
        private static readonly Color DefaultTextColor = new Color(0.06f, 0.06f, 0.06f, 1f);
        private static readonly Color HealingGreen = new Color32(86, 230, 148, 255);
        private static readonly Color FilledUpgradeLevelColor = new Color(0.08f, 0.58f, 1f, 1f);
        private static readonly Color PriceColor = new Color32(113, 76, 0, 255);
        private static readonly Color UnavailablePriceColor = new Color32(111, 33, 33, 255);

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
        private double _feedbackUntil;
        private float _distance;
        private float _verticalOffset;
        private float _canvasScale;
        private readonly (UpgradeTarget Target, UpgradeStat Stat, Image[] Levels, Button Plus, TextMeshProUGUI Price,
            TextMeshProUGUI Bonus)[,] _rows = new (UpgradeTarget, UpgradeStat, Image[], Button, TextMeshProUGUI, TextMeshProUGUI)[2, 2];

        public bool IsOpen => _shopCanvas != null && _shopCanvas.gameObject.activeSelf;
        private readonly ScoreBalanceBinding _pointsBinding = new();
        private TextMeshProUGUI _availablePoints;
        private TextMeshProUGUI _healingHealthText;
        private Image _healingBar;
        private Button _healingButton;
        private TextMeshProUGUI _healingButtonText;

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
            if (_feedbackUntil > 0 && Time.unscaledTimeAsDouble >= _feedbackUntil) ResetFeedback();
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
                ResetFeedback();
                _pointsBinding.Bind(_match.Score, ShowAvailablePoints);
            }
            else
            {
                _feedbackUntil = 0;
                _pointsBinding.Unbind();
                ClearPointer();
                _pointerRay.enabled = false;
                _shopCanvas.gameObject.SetActive(false);
            }
            ShopOpenStateChanged?.Invoke(open);
        }

        private void OnDisable() => SetOpen(false);

        private void OnDestroy()
        {
            _pointsBinding.Unbind();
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

            if (!TryGetPanelPose(head, _distance, _verticalOffset, out var pose))
                return false;

            if (_shopCanvas == null) _shopCanvas = CreateShopCanvas();
            _shopRect.SetPositionAndRotation(pose.position, pose.rotation);
            return true;
        }

        internal static bool TryGetPanelPose(Transform head, float distance, float verticalOffset, out Pose pose)
        {
            pose = default;
            if (head == null || !head.gameObject.activeInHierarchy) return false;
            var heading = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (heading.sqrMagnitude < 0.0001f)
                heading = Vector3.Cross(Vector3.ProjectOnPlane(head.right, Vector3.up), Vector3.up);
            if (heading.sqrMagnitude < 0.0001f) return false;
            heading.Normalize();
            pose = new Pose(head.position + heading * distance + Vector3.up * verticalOffset,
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
            var extraHeight = _match.DefenseHealing.IsAvailable ? HealingSectionHeight : 0f;
            var totalHeight = CanvasHeight + extraHeight;
            _shopRect.sizeDelta = new Vector2(CanvasWidth, totalHeight);
            // Extend the panel downwards while preserving the original header and controller targets.
            _shopRect.pivot = new Vector2(0.5f, 0.5f + extraHeight * 0.5f / totalHeight);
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

            var upgrades = CreateRect(panelRect, "Upgrades", new Vector2(CanvasWidth, CanvasHeight),
                Vector2.up * (extraHeight * 0.5f));
            _font = _font != null ? _font : FindAnyObjectByType<TMP_Text>()?.font;
            CreateText(upgrades, "Title", "升級商店", new Vector2(0f, 218f),
                new Vector2(560f, 72f), 54f);
            _availablePoints = CreateText(upgrades, "AvailablePoints", string.Empty,
                new Vector2(0f, 169f), new Vector2(560f, 24f), 27f);
            _availablePoints.color = new Color32(113, 76, 0, 255);
            CreateColumn(upgrades, UpgradeTarget.Weapon, "武器提升", -300f);
            CreateColumn(upgrades, UpgradeTarget.Turret, "砲台提升", 300f);

            _upgradeAvailability = CreateText(upgrades, "UpgradeAvailability", string.Empty,
                new Vector2(0f, -241f), new Vector2(1120f, 44f), 30f);

            if (Debug.isDebugBuild)
            {
                var test = CreateButton(upgrades, "PointerTest", new Vector2(431f, 218f),
                    new Vector2(240f, 54f));
                CreateText(test.transform, "Label", "指向測試", Vector2.zero, new Vector2(240f, 54f), 32f);
                test.onClick.AddListener(() =>
                {
                    if (IsOpen && _match != null && _match.CanOpenUpgradeShop)
                        Debug.Log("[UpgradeShop] Right trigger pointer click.", this);
                });
            }

            if (extraHeight > 0f) CreateHealingSection(panelRect);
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

        private void CreateHealingSection(RectTransform parent)
        {
            var section = CreateRect(parent, "DefenseHealing", new Vector2(1120f, 168f), Vector2.down * (CanvasHeight * 0.5f));
            var background = section.gameObject.AddComponent<Image>();
            background.color = new Color(0.15f, 0.15f, 0.15f, 0.85f);
            background.raycastTarget = false;
            CreateText(section, "Heading", "據點生命值回復", new Vector2(0f, 57f), new Vector2(600f, 40f), 36f)
                .color = Color.white;
            _healingHealthText = CreateText(section, "Health", string.Empty, new Vector2(-293f, 9f),
                new Vector2(470f, 40f), 31f);
            var track = CreateRect(section, "HealthBar", new Vector2(470f, 24f), new Vector2(-293f, -40f));
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = new Color(0.37f, 0.37f, 0.37f, 1f);
            trackImage.raycastTarget = false;
            var fill = CreateRect(track, "Fill", Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            _healingBar = fill.gameObject.AddComponent<Image>();
            _healingBar.raycastTarget = false;

            var settings = _match.DefenseHealing;
            CreateText(section, "Amount", $"最多回復 +{settings.Amount:0.##} HP", new Vector2(110f, 9f),
                new Vector2(310f, 36f), 31f).color = HealingGreen;
            CreateText(section, "Price", $"消費 {settings.Cost} 點", new Vector2(110f, -40f),
                new Vector2(310f, 36f), 31f).color = new Color32(255, 211, 91, 255);
            var buttonSize = new Vector2(240f, 65f);
            _healingButton = CreateButton(section, "Heal", new Vector2(385f, -13f), buttonSize);
            _healingButton.interactable = false;
            _healingButtonText = CreateText(_healingButton.transform, "Label", string.Empty, Vector2.zero, buttonSize, 32f);
            _healingButton.onClick.AddListener(RequestDefenseHeal);
        }

        private void RefreshHealing()
        {
            if (_healingButton == null) return;
            var health = _match.DefenseHealth;
            var maximum = _match.DefenseMaximumHealth;
            var ratio = maximum > 0f && float.IsFinite(health) ? Mathf.Clamp01(health / maximum) : 0f;
            Color color = ratio > 0.5f ? HealingGreen : ratio > 0.3f
                ? (Color)new Color32(254, 255, 104, 255) : new Color32(255, 92, 92, 255);
            _healingHealthText.text = $"目前生命值　{health:0.##} / {maximum:0.##} HP";
            _healingHealthText.color = color;
            _healingBar.color = color;
            _healingBar.rectTransform.anchorMax = new Vector2(ratio, 1f);

            var status = _match.GetDefenseHealStatus();
            _healingButton.interactable = status == UpgradePurchaseStatus.Ready;
            _healingButtonText.text = status switch
            {
                UpgradePurchaseStatus.Ready => "回復生命值",
                UpgradePurchaseStatus.InsufficientPoints => "點數不足",
                UpgradePurchaseStatus.DefenseAtFullHealth => "生命值已滿",
                _ => "暫時無法回復"
            };
        }

        private void RequestDefenseHeal()
        {
            if (_match == null || !IsOpen) return;
            var status = _match.AuthorizeDefenseHealPurchase(out var actualHeal);
            if (!IsOpen || status == UpgradePurchaseStatus.DuplicateRequest) return;
            RefreshHealing();
            _upgradeAvailability.color = status == UpgradePurchaseStatus.Success
                ? (Color)new Color32(15, 94, 52, 255) : DefaultTextColor;
            _upgradeAvailability.text = status == UpgradePurchaseStatus.Success
                ? $"據點生命值 +{actualHeal:0.##} HP" : _healingButtonText.text;
            _feedbackUntil = Time.unscaledTimeAsDouble + 1.5;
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
            var price = CreateText(parent, $"{target}{stat}Price", string.Empty,
                new Vector2(centerX, y - 51f), new Vector2(480f, 30f), 26f);
            var bonus = CreateText(parent, $"{target}{stat}Bonus", string.Empty,
                new Vector2(centerX - 30f, y + 48f), new Vector2(320f, 28f), 24f);
            bonus.color = PriceColor;
            _rows[(int)target, (int)stat] = (target, stat, levelImages, plus, price, bonus);
            plus.interactable = false;
            plus.onClick.AddListener(() =>
            {
                if (_match == null || !IsOpen) return;
                var result = _match.RequestShopUpgrade(target, stat);
                if (!IsOpen) return;
                if (_match.SimulatesShopUpgrades) RefreshLevels();
                else ShowPurchaseFeedback(result, target, label);
            });
        }

        private void RefreshLevels()
        {
            var simulation = _match.SimulatesShopUpgrades;
            foreach (var row in _rows)
            {
                var level = _match.GetShopUpgradeLevel(row.Target, row.Stat);
                for (var i = 0; i < row.Levels.Length; i++)
                    row.Levels[i].color = i < level ? FilledUpgradeLevelColor : new Color(0.1f, 0.1f, 0.1f, 0.04f);

                row.Price.gameObject.SetActive(!simulation);
                row.Bonus.gameObject.SetActive(!simulation);
                if (simulation)
                {
                    row.Plus.interactable = _match.CanRequestShopUpgrade(row.Target, row.Stat);
                    continue;
                }

                var status = _match.GetFormalUpgradeStatus(row.Target, row.Stat);
                var bonus = _match.GetCombatUpgradeBonus(row.Target, row.Stat) * 100f;
                row.Bonus.text = $"{(row.Stat == UpgradeStat.Damage ? "傷害" : "射速")} +{bonus:0.##}%";
                row.Plus.interactable = status == UpgradePurchaseStatus.Ready;
                row.Price.color = status == UpgradePurchaseStatus.InsufficientPoints
                    ? UnavailablePriceColor : PriceColor;
                if (_match.IsUpgradeMaxLevel(row.Target, row.Stat))
                    row.Price.text = "已滿級";
                else if (_match.TryGetNextUpgradePrice(row.Target, row.Stat, out var price))
                    row.Price.text = status == UpgradePurchaseStatus.InsufficientPoints
                        ? $"升級需要{price}點　點數不足" : $"升級需要{price}點";
                else
                    row.Price.text = "價格未設定";
            }
        }

        private void ResetFeedback()
        {
            _feedbackUntil = 0;
            _upgradeAvailability.color = DefaultTextColor;
            _upgradeAvailability.text = _match.SimulatesShopUpgrades
                ? "模擬升級模式－暫不影響實際戰鬥能力"
                : string.Empty;
        }

        private void ShowPurchaseFeedback(UpgradePurchaseStatus status, UpgradeTarget target, string label)
        {
            if (status == UpgradePurchaseStatus.DuplicateRequest) return;
            _upgradeAvailability.color = DefaultTextColor;
            _upgradeAvailability.text = status switch
            {
                UpgradePurchaseStatus.Success => $"{(target == UpgradeTarget.Weapon ? "武器" : "砲台")}{label}升級成功",
                UpgradePurchaseStatus.InsufficientPoints => "點數不足",
                UpgradePurchaseStatus.MaxLevel => "已達最高等級",
                UpgradePurchaseStatus.PreparationEnded or UpgradePurchaseStatus.NotPreparing => "準備時間已結束",
                UpgradePurchaseStatus.InvalidPrice => "價格未設定",
                _ => "目前無法購買"
            };
            _feedbackUntil = Time.unscaledTimeAsDouble + 1.5;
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
            text.color = DefaultTextColor;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private void ShowAvailablePoints(int available)
        {
            _availablePoints.text = $"可用點數：{available}";
            RefreshLevels();
            RefreshHealing();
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
