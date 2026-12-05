// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using UnityEngine;

namespace Phantom.EctoBlaster.Scripts
{
    /// <summary>
    ///     This script controls the blaster range indicator size and his visibility based on app input focus status
    /// </summary>
    [MetaCodeSample("Phanto")]
    public class EctoBlasterRangeIndicator : MonoBehaviour
    {
        public void SetBlasterRangeIndicator(Vector3 size)
        {
            transform.localScale = size;
        }

        [SerializeField] private GameObject visualModel;
        private Renderer _visualRenderer;
        private MaterialPropertyBlock _previewProperties;
        private static readonly int ValidPlacement = Shader.PropertyToID("_ValidPlacement");

        private void Awake()
        {
            _visualRenderer = visualModel.GetComponent<Renderer>();
            OVRManager.InputFocusAcquired += OnFocusAcquired;
            OVRManager.InputFocusLost += OnFocusLost;
        }

        internal void SetPlacementValidity(bool valid)
        {
            if (_visualRenderer == null) return;
            _previewProperties ??= new MaterialPropertyBlock();
            _previewProperties.SetFloat(ValidPlacement, valid ? 1f : 0f);
            _visualRenderer.SetPropertyBlock(_previewProperties);
        }

        private void OnDestroy()
        {
            OVRManager.InputFocusAcquired -= OnFocusAcquired;
            OVRManager.InputFocusLost -= OnFocusLost;
        }

        private void OnFocusLost()
        {
            visualModel.SetActive(false);
        }

        private void OnFocusAcquired()
        {
            visualModel.SetActive(true);
        }
    }



}
