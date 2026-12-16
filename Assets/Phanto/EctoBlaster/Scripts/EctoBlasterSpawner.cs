// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System.Collections;
using Oculus.Haptics;
using Phanto.Audio.Scripts;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;

namespace Phantom.EctoBlaster.Scripts
{
    /// <summary>
    /// Spawns blaster on click
    /// </summary>
    [MetaCodeSample("Phanto")]
    public class EctoBlasterSpawner : MonoBehaviour
    {
        [Tooltip("A reference to the blaster prefab")]
        [SerializeField]
        private GameObject blasterPrefab;

        [Tooltip("A reference to the blaster preview prefab")]
        [SerializeField]
        private GameObject blasterPreviewPrefab;

        [Tooltip("A reference to the blaster range indicator prefab")]
        [SerializeField]
        private GameObject blasterRangeIndicatorPrefab;

        [Tooltip("The layer mask used to detect which objects can the blaster be spawned on")]
        [SerializeField]
        private LayerMask meshLayerMask;

        [Tooltip("The layer mask used to detect which objects will be targeted by the blaster")]
        [SerializeField]
        private LayerMask blasterLayerMask;

        [Tooltip("The button used to spawn the blaster")]
        [SerializeField]
        private OVRInput.RawButton spawnButton;

        [Tooltip("The radius to start blasting the target")]
        [SerializeField]
        private float blastRadius = 0.5f;

        [SerializeField, Min(0.1f), Tooltip("Attack and placement preview radius in meters for GameScene turrets.")]
        private float waveAttackRadius = 3f;

        internal float WaveAttackRadius => Mathf.Max(0.1f, waveAttackRadius);

        [Tooltip("The effective size of the blaster radius")]
        [SerializeField]
        private float visualBlastRadius = 2.0f;

        [Tooltip("The sound effects played when the blaster is spawned")]
        [SerializeField]
        private PhantoRandomOneShotSfxBehavior placeDownSFX;

        [Tooltip("The sound effects played when the blaster is picked up")]
        [SerializeField]
        private PhantoRandomOneShotSfxBehavior pickUpSFX;

        [Tooltip("Blaster Respawn Time")]
        [SerializeField]
        private float respawnTime = 5f;

        [Tooltip("Blaster destroy Time")]
        [SerializeField]
        private float blasterDestroyTime = 8f;


        [SerializeField] private HapticClip placeDownHaptic;
        [SerializeField] private HapticClip pickUpHaptic;

        [SerializeField] private Controller placementController = Controller.Left;

        [SerializeField, Range(0.1f, 10.0f)] private float hapticClipPlayerAmplitude = 1.0f;

        [SerializeField]
        private EctoBlasterTrajectoryLine trajectoryLine;

        // Public fields
        public UnityEvent<RaycastHit> onBlasterPreview;
        public UnityEvent<RaycastHit> onBlasterPlaced;

        // Private fields
        private GameObject _blaster;
        private GameObject _blasterPreview;
        private GameObject _blasterRangeIndicator;
        private bool _hasSpawned; // Flag to check if the object has been spawned already
        private EctoBlasterRangeIndicator _rangeIndicator; // Range indicator

        private HapticClipPlayer _placeDownHapticPlayer;
        private HapticClipPlayer _pickUpHapticPlayer;
        private bool _isVisible;
        private bool _previewSuppressed;
        private bool _wavePreviewShown;
        private float _displayedWaveAttackRadius;
        private bool _previewValid;
        private float _previewValidSince = -1f;
        private float _lastSurfaceTime = float.NegativeInfinity;
        private Vector3 _previewSurfacePoint;
        private Vector3 _previewSurfaceNormal;
        private Vector3 _previewPoint;
        private Vector3 _previewNormal;
        private const float PreviewSettleSeconds = 0.12f;
        private const float PreviewAimDistance = 1.5f;
        private bool UsesWavePlacement => gameObject.scene.name == "GameScene";

        IEnumerator Start()
        {
            if (UsesWavePlacement && placementController != Controller.Left) yield break;

            _blasterPreview = Instantiate(blasterPreviewPrefab, transform);
            _blasterPreview.SetActive(false);
            _blasterRangeIndicator = Instantiate(blasterRangeIndicatorPrefab, transform);
            _blasterRangeIndicator.SetActive(false);
            _rangeIndicator = _blasterRangeIndicator.GetComponentInChildren<EctoBlasterRangeIndicator>();

            _placeDownHapticPlayer = new HapticClipPlayer(placeDownHaptic);
            _placeDownHapticPlayer.amplitude = hapticClipPlayerAmplitude;

            _pickUpHapticPlayer = new HapticClipPlayer(pickUpHaptic);
            _pickUpHapticPlayer.amplitude = hapticClipPlayerAmplitude;

            if (UsesWavePlacement)
            {
                foreach (var previewCollider in _blasterPreview.GetComponentsInChildren<Collider>(true))
                    previewCollider.enabled = false;
                // The sphere's local diameter is one. Keep its scale in world meters
                // even when the controller or spawner hierarchy is scaled.
                _blasterRangeIndicator.transform.SetParent(null, false);
                yield break;
            }

            if (GameplaySettingsManager.Instance.WavesAvailable)
            {
                // Keep the configured hand's blaster available throughout every wave.
                GameplaySettingsManager.Instance.OnNewWave.AddListener(OnNewWave);
                ToggleVisibility(GetCorrectHand());
            }
            else
            {
                ToggleVisibility(true); // Show blaster when not in the game
            }

            while (true)
            {
                yield return new WaitUntil(() => _hasSpawned);
                yield return new WaitForSeconds(respawnTime);

                var ray = new Ray(transform.position, transform.forward);

                if (!Physics.Raycast(ray, out var hit, Mathf.Infinity, meshLayerMask | blasterLayerMask))
                    yield return null;

                if (_hasSpawned && _isVisible)
                {
                    DetachBlaster(hit);
                }
            }
        }

        private void OnNewWave(GameplaySettings.WaveSettings newWaveSettings)
        {
            ToggleVisibility(GetCorrectHand());
        }

        /// <summary>
        /// Ask whether the current wave settings apply for the current hand
        /// </summary>
        /// <returns></returns>
        private bool GetCorrectHand()
        {
            if (TryGetComponent<SoftParent>(out var parent))
            {
                if (GameplaySettingsManager.Instance.gameplaySettings.CurrentPhantomSetting.blasterHands ==
                    GameplaySettings.PhantomSetting.BlasterHands.Both)
                {
                    return true;
                }

                switch (parent.ParentTarget)
                {
                    case SoftParent.ParentTargetType.LeftController:
                    case SoftParent.ParentTargetType.LeftHand:
                    {
                        return GameplaySettingsManager.Instance.gameplaySettings.CurrentPhantomSetting.blasterHands ==
                               GameplaySettings.PhantomSetting.BlasterHands.LeftHand;
                    }
                    case SoftParent.ParentTargetType.RightController:
                    case SoftParent.ParentTargetType.RightHand:
                    {
                        return GameplaySettingsManager.Instance.gameplaySettings.CurrentPhantomSetting.blasterHands ==
                               GameplaySettings.PhantomSetting.BlasterHands.RightHand;
                    }
                    default:
                        return true;
                }
            }

            // If we don't have a soft parent component, we ignore this condition
            return true;
        }

        private void OnDestroy()
        {
            if (GameplaySettingsManager.Instance != null)
                GameplaySettingsManager.Instance.OnNewWave.RemoveListener(OnNewWave);
            if (_blasterRangeIndicator != null && _blasterRangeIndicator.transform.parent == null)
                Destroy(_blasterRangeIndicator);
            _placeDownHapticPlayer?.Dispose();
            _pickUpHapticPlayer?.Dispose();
        }

        private void Update()
        {
            if (UsesWavePlacement) return;

            if (PhantomManager.Instance is { GameplayInputBlocked: true })
            {
                HidePlacementPreview();
                _previewSuppressed = true;
                return;
            }

            if (_previewSuppressed)
            {
                _previewSuppressed = false;
                ToggleVisibility(_isVisible);
            }

            if (_isVisible)
            {
                // Perform the raycast from the controller
                var ray = new Ray(transform.position, transform.forward);

                if (!Physics.Raycast(ray, out var hit, Mathf.Infinity, meshLayerMask | blasterLayerMask))
                    return;

                if (Physics.Raycast(ray, out hit, Mathf.Infinity, meshLayerMask))
                {
                    // Check if the hit object is the one you want to spawn
                    if (!_hasSpawned && OVRInput.GetDown(spawnButton))
                    {
                        AttachBlaster(hit);
                    }
                    else
                    {
                        ShowRangeIndicator(hit);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (!UsesWavePlacement || _rangeIndicator == null) return;

            var manager = PhantomManager.Instance;
            if (manager == null || (OVRManager.instance != null && !OVRManager.hasInputFocus))
            {
                HidePlacementPreview();
                return;
            }

            const OVRInput.Controller hand = OVRInput.Controller.LTouch;
            // Leave the debug Start + X + Y occlusion chord available.
            var toggle = OVRInput.GetDown(OVRInput.RawButton.X, hand) &&
                         !(OVRInput.Get(OVRInput.Button.Start, OVRInput.Controller.All) &&
                           OVRInput.Get(OVRInput.RawButton.Y, hand));
            if (toggle) manager.ToggleWaveTurretPlacement();
            if (!manager.CanPlaceWaveTurret)
            {
                HidePlacementPreview();
                return;
            }

            var confirm = !toggle && OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger, hand);
            var ray = new Ray(transform.position, transform.forward);
            var hasHit = Physics.Raycast(ray, out var hit, Mathf.Infinity, meshLayerMask | blasterLayerMask,
                QueryTriggerInteraction.Ignore);
            // Use the hit from this frame for confirmation. The smoothed pose is only for rendering.
            var valid = hasHit && (meshLayerMask.value & (1 << hit.collider.gameObject.layer)) != 0 &&
                        !Physics.CheckSphere(hit.point + hit.normal * 0.1f, 0.1f, blasterLayerMask,
                            QueryTriggerInteraction.Ignore);
            UpdateWavePreview(ray, hasHit, hit, valid);
            if (confirm && valid)
                PlaceWaveTurret(manager, hit);
        }

        private void UpdateWavePreview(Ray ray, bool hasHit, RaycastHit hit, bool valid)
        {
            var now = Time.unscaledTime;
            if (hasHit)
            {
                _lastSurfaceTime = now;
                _previewSurfacePoint = hit.point;
                _previewSurfaceNormal = hit.normal;
            }
            else if (now - _lastSurfaceTime >= PreviewSettleSeconds)
            {
                _previewSurfacePoint = ray.GetPoint(PreviewAimDistance);
                _previewSurfaceNormal = Vector3.up;
            }

            var blend = _wavePreviewShown ? 1f - Mathf.Exp(-24f * Time.unscaledDeltaTime) : 1f;
            _previewPoint = Vector3.Lerp(_previewPoint, _previewSurfacePoint, blend);
            _previewNormal = Vector3.Slerp(_wavePreviewShown ? _previewNormal : _previewSurfaceNormal,
                _previewSurfaceNormal, blend);
            var rotation = Quaternion.FromToRotation(Vector3.up, _previewNormal);
            _blasterPreview.transform.SetPositionAndRotation(_previewPoint + _previewNormal * 0.015f, rotation);
            _blasterRangeIndicator.transform.SetPositionAndRotation(_previewPoint, rotation);

            var radius = WaveAttackRadius;
            if (radius != _displayedWaveAttackRadius)
            {
                _rangeIndicator.SetBlasterRangeIndicator(Vector3.one * (radius * 2f));
                _displayedWaveAttackRadius = radius;
            }

            if (!valid)
            {
                _previewValidSince = -1f;
                _previewValid = false;
            }
            else
            {
                if (_previewValidSince < 0f) _previewValidSince = now;
                if (!_wavePreviewShown || now - _previewValidSince >= PreviewSettleSeconds) _previewValid = true;
            }

            if (!_wavePreviewShown)
            {
                _blasterPreview.SetActive(true);
                _blasterRangeIndicator.SetActive(true);
                _wavePreviewShown = true;
            }
            _rangeIndicator.SetPlacementValidity(_previewValid);
            trajectoryLine.DrawArc(_previewPoint, _previewNormal, _previewValid);
        }

        private void PlaceWaveTurret(PhantomManager manager, RaycastHit hit)
        {
            if (blasterPrefab == null || !blasterPrefab.TryGetComponent<EctoBlasterRadar>(out _))
            {
                Debug.LogError("[DefenseWave] Turret prefab has no EctoBlasterRadar.", this);
                return;
            }

            var instance = Instantiate(blasterPrefab, hit.point, Quaternion.FromToRotation(Vector3.up, hit.normal));
            var radar = instance.GetComponent<EctoBlasterRadar>();
            radar.BlastRadius = WaveAttackRadius;
            radar.WaveRangeSource = this;
            radar.WaveManaged = true;
            instance.SetActive(true);
            if (!manager.TryRegisterWaveTurret(radar))
            {
                instance.SetActive(false);
                Destroy(instance);
                return;
            }

            onBlasterPlaced?.Invoke(hit);
            if (!manager.CanPlaceWaveTurret) HidePlacementPreview();
            placeDownSFX.PlaySfxAtPosition(hit.point);
            _placeDownHapticPlayer.Play(placementController);
        }

        private void ShowRangeIndicator(RaycastHit hit)
        {
            if (!_hasSpawned)
                onBlasterPreview?.Invoke(hit);

            // Place the range indicator
            _rangeIndicator.SetBlasterRangeIndicator(Vector3.one * (blastRadius * visualBlastRadius));
            _blasterRangeIndicator.transform.position = hit.point;
            _blasterRangeIndicator.transform.up = hit.normal;
            if (_blasterPreview != null)
            {
                _blasterPreview.transform.position = hit.point;
                _blasterPreview.transform.up = hit.normal;
            }
        }

        private void AttachBlaster(RaycastHit hit)
        {
            onBlasterPlaced?.Invoke(hit);
            trajectoryLine.Hide();
            Destroy(_blasterPreview);
            // Spawn the game object
            _blaster = Instantiate(blasterPrefab, hit.point, Quaternion.identity);
            _blaster.SetActive(true);
            _blaster.transform.up = hit.normal;
            var blasterRadar = _blaster.GetComponent<EctoBlasterRadar>();
            blasterRadar.BlastRadius = blastRadius;
            blasterRadar.DestroyTime = blasterDestroyTime;

            _blasterPreview.SetActive(false);
            _blasterRangeIndicator.SetActive(false);
            _hasSpawned = true;


            placeDownSFX.PlaySfxAtPosition(hit.point);
            _placeDownHapticPlayer.Play(placementController);
        }


        private void DetachBlaster(RaycastHit hit)
        {
            if (_blasterPreview == null)
            {
                _blasterPreview = Instantiate(blasterPreviewPrefab, transform);
                _blaster.SetActive(true);
            }

            _blasterPreview.SetActive(true);
            _blasterRangeIndicator.SetActive(true);
            _hasSpawned = false;

            pickUpSFX.PlaySfxAtPosition(hit.point);
            _pickUpHapticPlayer.Play(placementController);
        }

        private void ToggleVisibility(bool visible)
        {
            _isVisible = visible;
            if (!_isVisible || PhantomManager.Instance is { GameplayInputBlocked: true })
            {
                if (_blaster != null)
                    _blaster.SetActive(false);
                HidePlacementPreview();
            }
            else
            {
                if (_blasterPreview == null)
                {
                    _blasterPreview = Instantiate(blasterPreviewPrefab, transform);
                }

                _blasterPreview.SetActive(true);
                _blasterRangeIndicator.SetActive(true);
            }
        }

        private void HidePlacementPreview()
        {
            _wavePreviewShown = false;
            _previewValid = false;
            _previewValidSince = -1f;
            _lastSurfaceTime = float.NegativeInfinity;
            if (_blasterPreview != null && _blasterPreview.activeSelf) _blasterPreview.SetActive(false);
            if (_blasterRangeIndicator != null && _blasterRangeIndicator.activeSelf) _blasterRangeIndicator.SetActive(false);
            if (trajectoryLine != null) trajectoryLine.Hide();
        }

        private void OnDisable()
        {
            if (UsesWavePlacement) HidePlacementPreview();
        }

        internal void ClearWavePreview()
        {
            HidePlacementPreview();
            _placeDownHapticPlayer?.Stop();
            placeDownSFX?.StopPlayback();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (trajectoryLine == null)
            {
                trajectoryLine = GetComponent<EctoBlasterTrajectoryLine>();
            }

            if (!EditorApplication.isPlaying)
            {
                return;
            }

            if (_placeDownHapticPlayer != null)
            {
                _placeDownHapticPlayer.amplitude = hapticClipPlayerAmplitude;
            }

            if (_pickUpHapticPlayer != null)
            {
                _pickUpHapticPlayer.amplitude = hapticClipPlayerAmplitude;
            }
        }
#endif
    }
}
