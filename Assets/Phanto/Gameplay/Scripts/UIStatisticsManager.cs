// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Phanto.Audio.Scripts;

/// <summary>
/// Manages statistics UI element
/// </summary>
[MetaCodeSample("Phanto")]
public class UIStatisticsManager : MonoBehaviour
{
    [Header("UI Elements 2D")]
    [SerializeField]
    private GameObject mainPanel;

    [SerializeField] private TextMeshProUGUI gooCounterText;
    [SerializeField] private Image gooIcon;

    [Space(10)]
    [Header("UI Elements Hand")]
    [SerializeField]
    private GameObject mainPanelHand;

    [SerializeField] private TextMeshProUGUI gooCounterTextHand;
    [SerializeField] private Image gooIconHand;
    [SerializeField] private bool useHand = true;

    [Space(10)]
    [Header("Alert Levels configuration")]
    [SerializeField]
    private float gooAlertStart = 0.2f;

    [SerializeField] private float gooAlertLow = 0.3f;
    [SerializeField] private float gooAlertMid = 0.5f;
    [SerializeField] private float gooAlertMax = 0.7f;
    [SerializeField] private float gooAlertEnd = 0.8f;

    [Space(10)]
    [Header("Blink Anim configuration")]
    [SerializeField]
    private float gooAlertBlinkLevel = 2f;

    [SerializeField] private float gooAlertBlinkTime = 0.15f;
    [Space(10)]

    [Header("Warning sfx")]
    [SerializeField] private PhantoRandomOneShotSfxBehavior alertSfx;

    [Space(10)]
    [Header("Debug configuration")]
    [SerializeField]
    private bool debugInfo;

    [Header("Defense health warning")]
    [SerializeField, Range(0f, 1f)] private float defenseWarningRatio = 0.50f;
    [SerializeField, Range(0f, 1f)] private float defenseCriticalRatio = 0.30f;
    [SerializeField, Min(0.05f)] private float defenseCriticalBlinkInterval = 0.5f;

    internal enum DefenseWarning { Hidden, Low, Critical }
    private bool _useDefenseWarning;
    private DefenseWarning _defenseWarning;
    private double _nextDefenseBlink;

    private int _alertLevel = -1;
    private bool _blinkCurrentStatus;

    private float _blinkCurrentTime;

    private bool _lose;

    private void Awake()
    {
        _useDefenseWarning = gameObject.scene.name == "GameScene";
        if (gooCounterText != null) gooCounterText.gameObject.SetActive(false);
        if (gooCounterTextHand != null) gooCounterTextHand.gameObject.SetActive(false);
        if (gooIconHand != null) gooIconHand.gameObject.SetActive(false);
        if (!_useDefenseWarning) return;

        if (gooIcon != null) gooIcon.gameObject.SetActive(false);
        if (gooCounterTextHand == null || gooIconHand == null) return;

        // Keep the original Canvas, right-hand attachment and triangle sprite.
        gooCounterTextHand.text = "據點生命值";
        gooCounterTextHand.color = Color.white;
        gooCounterTextHand.alignment = TextAlignmentOptions.Center;
        gooCounterTextHand.raycastTarget = false;
        gooIconHand.raycastTarget = false;
        gooIconHand.enabled = false;
        gooIconHand.gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        if (_useDefenseWarning)
        {
            if (_defenseWarning == DefenseWarning.Critical && gooIconHand != null &&
                Time.unscaledTimeAsDouble >= _nextDefenseBlink)
            {
                gooIconHand.enabled = !gooIconHand.enabled;
                _nextDefenseBlink = Time.unscaledTimeAsDouble + defenseCriticalBlinkInterval;
            }
            return;
        }

        if (_alertLevel >= gooAlertBlinkLevel)
        {
            _blinkCurrentTime += Time.deltaTime;

            if (_blinkCurrentTime > gooAlertBlinkTime * (4.00f / (_alertLevel + 1)))
            {
                _blinkCurrentTime = 0;
                _blinkCurrentStatus = !_blinkCurrentStatus;

                if (_alertLevel == 2)
                {
                    alertSfx.pitchMin = 1.5f;
                    alertSfx.pitchMax = 1.5f;
                }
                else if (_alertLevel == 3)
                {
                    alertSfx.pitchMin = 1.7f;
                    alertSfx.pitchMax = 1.7f;
                }
                {
                    alertSfx.pitchMin = 1f;
                    alertSfx.pitchMax = 1f;
                }

                if (_blinkCurrentStatus)
                    alertSfx.PlaySfx();
            }
        }
        else
        {
            _blinkCurrentStatus = true;
        }

        if (useHand)
            gooCounterTextHand.gameObject.SetActive(_blinkCurrentStatus);
        else
            gooCounterText.gameObject.SetActive(_blinkCurrentStatus);
    }

    private void HideMainPanel()
    {
        FindAnyObjectByType<GameplayManager>().OnGameOver(false);
        _lose = true;
        mainPanel.SetActive(false);
    }

    /// <summary>
    /// Updates statistics UI
    /// </summary>
    public void UpdateGooCounter(float value)
    {
        if (_useDefenseWarning) return;

        var iconColor = Color.white;

        //default values
        var color = "#FEFF68";
        var msg = "";
        _alertLevel = -1;

        // per level config.
        if (value >= gooAlertStart && value < gooAlertLow)
        {
            color = "#FEFF68";
            _alertLevel = 0;
            msg = "<b>警告</b>\n房間內有黏液";
        }

        if (value >= gooAlertLow && value < gooAlertMid)
        {
            color = "#FEFF68";
            _alertLevel = 1;
            msg = "<b>危險</b>\n黏液量正在上升";
        }

        if (value >= gooAlertMid && value < gooAlertMax)
        {
            color = "#FF687F";
            _alertLevel = 2;
            msg = "<b>注意</b>\n黏液量過高";
        }

        if (value >= gooAlertMax && value < gooAlertEnd)
        {
            color = "#FF687F";
            _alertLevel = 3;
            msg = "<b>緊急</b>\n請優先清除黏液";
        }

        //icon values
        bool iconVisible;
        string iconText;
        if (_alertLevel >= gooAlertBlinkLevel)
        {
            if (debugInfo)
                iconText = $"<color={color}>黏液：{value}</color>";
            else
                iconText = $"<color={color}>{msg}</color>";
            iconVisible = true;
            ColorUtility.TryParseHtmlString(color, out iconColor);
        }
        else
        {
            iconText = "";
            iconVisible = false;
        }

        if (useHand)
        {
            gooCounterTextHand.text = iconText;
            gooIconHand.color = iconColor;
            gooIconHand.gameObject.SetActive(iconVisible);
        }
        else
        {
            gooCounterText.text = iconText;
            gooIcon.color = iconColor;
            gooIcon.gameObject.SetActive(iconVisible);
        }

        if (value >= gooAlertEnd && !_lose &&
            Phantom.PhantomManager.Instance is not { UsesDefenseCrystal: true }) HideMainPanel();
    }

    public float GetAlertLevel()
    {
        return _alertLevel;
    }

    internal static DefenseWarning GetDefenseWarning(float health, float maximumHealth, float low, float critical)
    {
        if (!(health > 0f) || !(maximumHealth > 0f)) return DefenseWarning.Hidden;
        var ratio = health / maximumHealth;
        if (ratio > low) return DefenseWarning.Hidden;
        return ratio <= critical ? DefenseWarning.Critical : DefenseWarning.Low;
    }

    internal void SetDefenseHealthWarning(float health, float maximumHealth)
    {
        if (!_useDefenseWarning || gooCounterTextHand == null || gooIconHand == null) return;
        var state = GetDefenseWarning(health, maximumHealth, defenseWarningRatio, defenseCriticalRatio);
        if (state == _defenseWarning) return;
        _defenseWarning = state;

        bool visible = state != DefenseWarning.Hidden;
        gooIconHand.color = state == DefenseWarning.Critical ? Color.red : (Color)new Color32(254, 255, 104, 255);
        gooIconHand.enabled = visible;
        gooCounterTextHand.gameObject.SetActive(visible);
        _nextDefenseBlink = state == DefenseWarning.Critical
            ? Time.unscaledTimeAsDouble + defenseCriticalBlinkInterval : 0d;
    }

    private void OnDisable()
    {
        SetDefenseHealthWarning(0f, 1f);
    }
}
