// Copyright (c) Meta Platforms, Inc. and affiliates.

using System;
using Meta.XR.Samples;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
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

        private Transform _handAnchor;
        private Canvas _shopCanvas;
        private Canvas _rightHandHud;
        private TMP_FontAsset _font;
        private Vector3 _canvasOffset;
        private Vector3 _canvasRotation;
        private float _canvasScale;
        private bool _rightHandHudWasActive;
        private readonly int[,] _upgradeLevels = new int[2, 2];

        public bool IsOpen => _shopCanvas != null && _shopCanvas.gameObject.activeSelf;

        public event Action<UpgradeTarget, UpgradeStat> UpgradeRequested;
        public event Action<bool> ShopOpenStateChanged;

        public void Initialize(Transform handAnchor, TMP_FontAsset font, Canvas rightHandHud,
            Vector3 canvasOffset, Vector3 canvasRotation, float canvasScale)
        {
            if (handAnchor == null || rightHandHud == null)
            {
                Debug.LogError($"{nameof(UpgradeShopUI)} requires the right-hand anchor and HUD.", this);
                enabled = false;
                return;
            }

            if (_shopCanvas != null)
            {
                Debug.LogError($"{nameof(UpgradeShopUI)} has already been initialized.", this);
                return;
            }

            _handAnchor = handAnchor;
            _rightHandHud = rightHandHud;
            _font = font;
            _canvasOffset = canvasOffset;
            _canvasRotation = canvasRotation;
            _canvasScale = canvasScale;

            _shopCanvas = CreateShopCanvas();
            PositionShop(CameraRig.Instance != null ? CameraRig.Instance.CenterEyeAnchor : null);
            _shopCanvas.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_shopCanvas != null &&
                OVRInput.GetDown(OVRInput.Button.Two, OVRInput.Controller.RTouch))
                SetOpen(!IsOpen);
        }

        private void LateUpdate()
        {
            if (_shopCanvas != null && CameraRig.Instance != null)
                PositionShop(CameraRig.Instance.CenterEyeAnchor);
        }

        public void SetOpen(bool open)
        {
            if (_shopCanvas == null || IsOpen == open) return;

            if (open)
            {
                _rightHandHudWasActive = _rightHandHud.gameObject.activeSelf;
                _rightHandHud.gameObject.SetActive(false);
            }
            else
            {
                _rightHandHud.gameObject.SetActive(_rightHandHudWasActive);
            }

            _shopCanvas.gameObject.SetActive(open);
            ShopOpenStateChanged?.Invoke(open);
        }

        private Canvas CreateShopCanvas()
        {
            var canvasObject = new GameObject("UpgradeShopCanvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(_handAnchor, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 3;

            var canvasRect = (RectTransform)canvasObject.transform;
            canvasRect.sizeDelta = new Vector2(CanvasWidth, CanvasHeight);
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

            MRForegroundUI.Apply(canvasObject);
            canvasObject.AddComponent<AutoInteractableUI>();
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
            var levelImages = new Image[4];
            for (var level = 0; level < 4; level++)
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
            plus.onClick.AddListener(() => RequestUpgrade(target, stat, levelImages));
        }

        private void RequestUpgrade(UpgradeTarget target, UpgradeStat stat, Image[] levelImages)
        {
            var targetIndex = (int)target;
            var statIndex = (int)stat;
            var currentLevel = _upgradeLevels[targetIndex, statIndex];
            if (currentLevel >= levelImages.Length) return;

            levelImages[currentLevel].color = FilledUpgradeLevelColor;
            _upgradeLevels[targetIndex, statIndex] = currentLevel + 1;
            UpgradeRequested?.Invoke(target, stat);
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

        private void CreateText(Transform parent, string name, string value, Vector2 position,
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

        private void PositionShop(Transform head)
        {
            _shopCanvas.transform.localPosition = _canvasOffset;
            _shopCanvas.transform.localScale = Vector3.one * _canvasScale;
            if (head == null) return;

            var awayFromEye = _shopCanvas.transform.position - head.position;
            var facing = Vector3.Cross(awayFromEye, head.up).sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(awayFromEye, head.up)
                : head.rotation;
            _shopCanvas.transform.rotation = facing * Quaternion.Euler(_canvasRotation);
        }
    }
}
