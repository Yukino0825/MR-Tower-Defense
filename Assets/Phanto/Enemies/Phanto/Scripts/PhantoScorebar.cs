// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using PhantoUtils.VR;
using TMPro;
using UnityEngine;

namespace Phanto
{
    /// <summary>
    ///     Scorebar for enemies
    /// </summary>
    [MetaCodeSample("Phanto")]
    [RequireComponent(typeof(TextMeshPro))]
    public class PhantoScorebar : MonoBehaviour
    {
        private static Transform _cameraTransform;
        private static int _lastCameraLookupFrame = -1;
        private const int GroundSegments = 5;
        private Enemy _enemy;
        private TextMeshPro _textMesh;
        private Renderer[] _barRenderers;
        private bool _proportional;
        private bool _barVisible = true;
        private int _shownDashes = -1;

        private void Awake() => _textMesh = GetComponent<TextMeshPro>();

        private void Start()
        {
            if (!_proportional) _enemy = GetComponentInParent<Enemy>();
        }

        internal void InitializeProportional(Enemy enemy, float height, float scale)
        {
            if (_proportional || enemy == null) return;
            if (_textMesh == null) _textMesh = GetComponent<TextMeshPro>();
            _enemy = enemy;
            _proportional = true;
            _barRenderers = GetComponentsInChildren<Renderer>(true);
            transform.localScale = Vector3.one * scale;
            transform.localPosition = Vector3.up * height;
            _textMesh.raycastTarget = false;
            _textMesh.text = "-----";
            if (isActiveAndEnabled) SubscribeToHealth();
        }

        private void OnEnable()
        {
            if (_proportional) SubscribeToHealth();
        }

        private void SubscribeToHealth()
        {
            if (_enemy == null) return;
            _enemy.HealthChanged += UpdateGroundSegments;
            UpdateGroundSegments();
        }

        private void OnDisable()
        {
            if (!_proportional) return;
            if (_enemy != null) _enemy.HealthChanged -= UpdateGroundSegments;
            SetBarVisible(false);
        }

        internal static int GetGroundSegments(float health, float maxHealth)
        {
            if (!(health > 0f) || !(maxHealth > 0f)) return 0;
            var fraction = Mathf.Clamp01(health / maxHealth);
            // Treat float-rounding noise at exact segment boundaries as the boundary itself.
            return Mathf.Clamp(Mathf.CeilToInt(fraction * GroundSegments - 0.000001f), 1, GroundSegments);
        }

        private void UpdateGroundSegments()
        {
            var segments = GetGroundSegments(_enemy.Health, _enemy.MaxHealth);
            if (segments != _shownDashes)
            {
                _shownDashes = segments;
                // Full text keeps the same layout, so dashes disappear from the right edge.
                _textMesh.maxVisibleCharacters = segments;
            }
            SetBarVisible(segments > 0);
        }

        private void SetBarVisible(bool visible)
        {
            if (visible == _barVisible) return;
            _barVisible = visible;
            foreach (var barRenderer in _barRenderers)
                if (barRenderer != null) barRenderer.enabled = visible;
        }

        private void LateUpdate()
        {
            if (_enemy == null || !_barVisible) return;
            if (!_proportional)
            {
                // Preserve Phanto's original ten-HP dashes.
                var dashes = Mathf.Max(0, (int)(_enemy.Health / 10));
                if (dashes != _shownDashes)
                {
                    _shownDashes = dashes;
                    _textMesh.text = new string('-', dashes);
                }
            }

            if (_cameraTransform == null && _lastCameraLookupFrame != Time.frameCount)
            {
                _lastCameraLookupFrame = Time.frameCount;
                var rig = CameraRig.Instance;
                _cameraTransform = rig != null && rig.OVRCameraRig != null ? rig.CenterEyeAnchor : null;
                if (_cameraTransform == null && Camera.main is Camera mainCamera)
                    _cameraTransform = mainCamera.transform;
            }

            if (_cameraTransform == null) return;
            var awayFromCamera = transform.position - _cameraTransform.position;
            if (Vector3.Cross(awayFromCamera, Vector3.up).sqrMagnitude > 0.000001f)
                transform.rotation = Quaternion.LookRotation(awayFromCamera, Vector3.up);
        }
    }
}
