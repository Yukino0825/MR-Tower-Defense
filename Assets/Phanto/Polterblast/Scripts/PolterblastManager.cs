// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using Phantom;
using UnityEngine;

/// <summary>
/// This script manages the Polterblast game object visibility based on app input focus status
/// </summary>
[MetaCodeSample("Phanto")]
public class PolterblastManager : MonoBehaviour
{
    [SerializeField] private GameObject Polterblast;
    private bool _isVisible;
    private bool _hasInputFocus = true;
    private PhantomManager _defenseMatch;
    private GameplaySettingsManager _waveSettings;
    private PolterblastTrigger _playerTrigger;

    private void Awake()
    {
        _hasInputFocus = OVRManager.instance == null || OVRManager.hasInputFocus;
        OVRManager.InputFocusAcquired += OnFocusAcquired;
        OVRManager.InputFocusLost += OnFocusLost;
    }

    private void Start()
    {
        if (PhantomManager.Instance is TutorialPhantomManager)
        {
            _isVisible = true; // Show Polterblast when not in the game context
            OnFocusAcquired();
        }
        else if (GameplaySettingsManager.Instance is { WavesAvailable: true } settings)
        {
            // Keep Polterblast equipped on the right hand throughout every wave.
            _isVisible = true;
            UpdatePolterblastVisibility();
            _waveSettings = settings;
            _waveSettings.OnNewWave.AddListener(OnNewWave);
        }
    }

    private void OnNewWave(GameplaySettings.WaveSettings newWaveSettings)
    {
        _isVisible = true;
        UpdatePolterblastVisibility();
    }

    internal void BindDefenseMatch(PhantomManager match)
    {
        _defenseMatch = match;
        _playerTrigger = Polterblast.GetComponentInChildren<PolterblastTrigger>(true);
        if (_playerTrigger != null) _playerTrigger.BindCombatUpgrades(match);
    }

    internal void OnShopStateChanged()
    {
        if (_playerTrigger != null)
            _playerTrigger.RequireTriggerRelease(stopFire: false);
        RefreshVisibility();
    }

    private void OnDestroy()
    {
        OVRManager.InputFocusAcquired -= OnFocusAcquired;
        OVRManager.InputFocusLost -= OnFocusLost;
        if (_waveSettings != null) _waveSettings.OnNewWave.RemoveListener(OnNewWave);
    }

    private void OnFocusLost()
    {
        _hasInputFocus = false;
        RefreshVisibility();
    }

    private void OnFocusAcquired()
    {
        _hasInputFocus = true;
        UpdatePolterblastVisibility();
    }

    private void UpdatePolterblastVisibility() => RefreshVisibility();

    internal void RefreshVisibility()
    {
        var visible = _defenseMatch != null ? _defenseMatch.ShowDefenseEquipment : _isVisible;
        var shouldShow = visible && _hasInputFocus;
        if (Polterblast.activeSelf == shouldShow) return;
        if (!shouldShow && _defenseMatch != null && _playerTrigger != null)
            _playerTrigger.RequireTriggerRelease(stopFire: true);
        Polterblast.SetActive(shouldShow);
    }
}
