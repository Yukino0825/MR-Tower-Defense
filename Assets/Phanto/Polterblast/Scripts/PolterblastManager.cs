// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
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
    private bool _shopIsOpen;
    private bool _wasVisibleBeforeShop;

    private void Awake()
    {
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
        else if (GameplaySettingsManager.Instance.WavesAvailable)
        {
            // Keep Polterblast equipped on the right hand throughout every wave.
            _isVisible = true;
            UpdatePolterblastVisibility();
            GameplaySettingsManager.Instance.OnNewWave.AddListener(OnNewWave);
        }
    }

    private void OnNewWave(GameplaySettings.WaveSettings newWaveSettings)
    {
        _isVisible = true;
        UpdatePolterblastVisibility();
    }

    public void SetShopOpen(bool isOpen)
    {
        if (_shopIsOpen == isOpen) return;

        if (isOpen)
        {
            _wasVisibleBeforeShop = Polterblast.activeSelf;
            _shopIsOpen = true;
            Polterblast.SetActive(false);
            return;
        }

        _shopIsOpen = false;
        Polterblast.SetActive(_wasVisibleBeforeShop && _hasInputFocus);
    }

    private void OnDestroy()
    {
        OVRManager.InputFocusAcquired -= OnFocusAcquired;
        OVRManager.InputFocusLost -= OnFocusLost;
    }

    private void OnFocusLost()
    {
        _hasInputFocus = false;
        Polterblast.SetActive(false);
    }

    private void OnFocusAcquired()
    {
        _hasInputFocus = true;
        UpdatePolterblastVisibility();
    }

    private void UpdatePolterblastVisibility()
    {
        if (_shopIsOpen)
        {
            _wasVisibleBeforeShop = _isVisible && _hasInputFocus;
            Polterblast.SetActive(false);
            return;
        }

        Polterblast.SetActive(_isVisible && _hasInputFocus);
    }
}
