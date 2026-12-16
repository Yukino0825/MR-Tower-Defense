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
        private const float DefaultDisplayScale = 1.25f;
        private Enemy _enemy;
        private PhantoBehaviour _phantoBehaviour;
        private TextMeshPro _textMesh;
        private Renderer[] _barRenderers;
        private bool _proportional;
        [SerializeField, Min(0.01f)] private float displayScale = DefaultDisplayScale;
        private bool _barVisible = true;
        private int _shownDashes = -1;

        private void Awake()
        {
            _textMesh = GetComponent<TextMeshPro>();
            _barRenderers = GetComponentsInChildren<Renderer>(true);
            if (!_proportional) transform.localScale *= displayScale;
        }

        private void Start()
        {
            if (!_proportional && _enemy == null) _enemy = GetComponentInParent<Enemy>();
            if (_enemy != null) _phantoBehaviour = _enemy.GetComponent<PhantoBehaviour>();
            if (isActiveAndEnabled) SubscribeToHealth();
        }

        internal void InitializeProportional(Enemy enemy, float height, float scale)
        {
            if (_proportional || enemy == null) return;
            if (_textMesh == null) _textMesh = GetComponent<TextMeshPro>();
            _enemy = enemy;
            _phantoBehaviour = enemy.GetComponent<PhantoBehaviour>();
            _proportional = true;
            transform.localScale = Vector3.one * (scale * displayScale);
            transform.localPosition = Vector3.up * height;
            _textMesh.raycastTarget = false;
            _textMesh.text = "-----";
            if (isActiveAndEnabled) SubscribeToHealth();
        }

        private void OnEnable()
        {
            if (_enemy != null) SubscribeToHealth();
        }

        private void SubscribeToHealth()
        {
            if (_enemy == null) return;
            _enemy.LifeStarted -= OnLifeStarted;
            _enemy.LifeStarted += OnLifeStarted;
            if (CanShowHealthBar())
            {
                _enemy.HealthChanged -= UpdateHealthBar;
                _enemy.HealthChanged += UpdateHealthBar;
            }
            else _enemy.HealthChanged -= UpdateHealthBar;
            UpdateHealthBar();
        }

        private void OnLifeStarted()
        {
            if (_enemy == null || !isActiveAndEnabled) return;
            if (!CanShowHealthBar())
            {
                _enemy.HealthChanged -= UpdateHealthBar;
                SetBarVisible(false);
                return;
            }
            _enemy.HealthChanged -= UpdateHealthBar;
            _enemy.HealthChanged += UpdateHealthBar;
            UpdateHealthBar();
        }

        private void OnDisable()
        {
            if (_enemy != null)
            {
                _enemy.HealthChanged -= UpdateHealthBar;
                _enemy.LifeStarted -= OnLifeStarted;
            }
            SetBarVisible(false);
        }

        internal static int GetGroundSegments(float health, float maxHealth)
        {
            if (!(health > 0f) || !(maxHealth > 0f)) return 0;
            var fraction = Mathf.Clamp01(health / maxHealth);
            // Treat float-rounding noise at exact segment boundaries as the boundary itself.
            return Mathf.Clamp(Mathf.CeilToInt(fraction * GroundSegments - 0.000001f), 1, GroundSegments);
        }

        private void UpdateHealthBar()
        {
            if (_enemy == null) return;
            if (!CanShowHealthBar())
            {
                SetBarVisible(false);
                _enemy.HealthChanged -= UpdateHealthBar;
                return;
            }

            var segments = _proportional
                ? GetGroundSegments(_enemy.Health, _enemy.MaxHealth)
                : Mathf.Max(0, (int)(_enemy.Health / 10f));
            if (segments != _shownDashes)
            {
                _shownDashes = segments;
                if (_proportional)
                {
                    // Full text keeps the same layout, so dashes disappear from the right edge.
                    _textMesh.maxVisibleCharacters = segments;
                }
                else
                {
                    _textMesh.text = new string('-', segments);
                }
            }
            SetBarVisible(segments > 0);
            if (_enemy.Health <= 0f)
            {
                _enemy.HealthChanged -= UpdateHealthBar;
            }
        }

        private void SetBarVisible(bool visible)
        {
            if (visible == _barVisible) return;
            _barVisible = visible;
            foreach (var barRenderer in _barRenderers)
                if (barRenderer != null) barRenderer.enabled = visible;
        }

        private bool CanShowHealthBar() => _enemy != null && _enemy.isActiveAndEnabled &&
                                            _enemy.Health > 0f &&
                                            (_phantoBehaviour == null || _phantoBehaviour.CanShowHealthBar);

        private void LateUpdate()
        {
            if (_enemy == null || !_barVisible) return;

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
