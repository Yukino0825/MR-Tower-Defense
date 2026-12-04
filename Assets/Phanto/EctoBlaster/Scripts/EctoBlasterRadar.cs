// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System.Collections;
using UnityEngine;
using UnityEngine.Assertions;

namespace Phantom.EctoBlaster.Scripts
{
    /// <summary>
    ///     Handles discovery and targeting of the desired targets
    /// </summary>
    [MetaCodeSample("Phanto")]
    public class EctoBlasterRadar : MonoBehaviour
    {
        [Tooltip("The blaster transform")]
        [SerializeField]
        private Transform baseTransform;

        [SerializeField]
        private Transform pitchTransform;

        [SerializeField]
        private Transform yawTransform;

        [Tooltip("The rotation speed to rotate to the desired target")]
        [SerializeField]
        private float rotationSpeed = 0.5f;

        [Tooltip("Time to perform scan loop for targets")]
        [SerializeField]
        private float scanTime = 1.0f;
        [SerializeField, Range(1f, 90f)] private float verticalTrackingAngle = 90f;

        [SerializeField] private PhantomFleeTarget _fleeTarget;

        private float destroyTime = 8f;

        private PolterblastTrigger _blasterTrigger;

        private Transform _transform;

        public float BlastRadius { get; set; } = 0.5f;
        public bool WaveManaged { get; set; }

        public float DestroyTime
        {
            get => destroyTime;
            set => destroyTime = value;
        }

        private void Awake()
        {
            _transform = transform;

            Assert.IsNotNull(_fleeTarget);
        }

        private void OnEnable()
        {
            _fleeTarget.SetPositionAndDirection(_transform.position, Vector3.zero);
            _fleeTarget.Show();
        }

        private void OnDisable()
        {
            if (_blasterTrigger != null) _blasterTrigger.AutomaticEnabled = false;
            _fleeTarget.Hide();
        }

        private IEnumerator Start()
        {
            if (!WaveManaged) Destroy(gameObject, destroyTime);

            _blasterTrigger = GetComponentInChildren<PolterblastTrigger>(true);
            Assert.IsNotNull(_blasterTrigger);
            Assert.IsNotNull(baseTransform);

            yield return null;

            var muzzle = _blasterTrigger.EctoParticleSystem.transform;
            Transform target = null;
            var nextScan = 0f;
            while (true)
            {
                var manager = PhantomManager.Instance;
                var canAttack = manager != null && (!WaveManaged || manager.DefenseCombatActive);
                if (canAttack && Time.time >= nextScan)
                {
                    target = FindTarget(manager);
                    nextScan = Time.time + scanTime;
                }

                var aimed = false;
                if (canAttack && CanAimAt(target, BlastRadius * BlastRadius, out _))
                {
                    RotateToDirection(target.position, muzzle);
                    var toTarget = target.position - muzzle.position;
                    aimed = Vector3.Angle(muzzle.forward, toTarget) <= 5f &&
                        !Physics.Linecast(muzzle.position, target.position, NavMeshConstants.SceneMeshLayerMask,
                            QueryTriggerInteraction.Ignore);
                }
                _blasterTrigger.AutomaticEnabled = aimed;
                yield return null;
            }
        }

        private Transform FindTarget(PhantomManager manager)
        {
            Transform target = null;
            var closestDistanceSquared = BlastRadius * BlastRadius;
            foreach (var phantom in manager.ActivePhantoms)
                if (phantom != null) Consider(phantom.HeadTarget);
            if (WaveManaged)
            {
                foreach (var phanto in manager.ActivePhantos)
                    if (phanto != null && phanto.CanBeTargeted) Consider(phanto.transform);
            }
            else if (manager.Phanto != null)
            {
                Consider(manager.Phanto.transform);
            }
            return target;

            void Consider(Transform candidate)
            {
                if (!CanAimAt(candidate, closestDistanceSquared, out var distanceSquared)) return;
                closestDistanceSquared = distanceSquared;
                target = candidate;
            }
        }

        private bool CanAimAt(Transform target, float maxDistanceSquared, out float distanceSquared)
        {
            distanceSquared = 0f;
            if (target == null || !target.gameObject.activeInHierarchy) return false;

            distanceSquared = (target.position - baseTransform.position).sqrMagnitude;
            if (distanceSquared > maxDistanceSquared) return false;
            var direction = target.position - pitchTransform.position;
            var elevation = Mathf.Abs(90f - Vector3.Angle(_transform.up, direction));
            return elevation <= verticalTrackingAngle &&
                !Physics.Linecast(pitchTransform.position, target.position, NavMeshConstants.SceneMeshLayerMask,
                    QueryTriggerInteraction.Ignore);
        }

        private void RotateToDirection(Vector3 worldLookPosition, Transform muzzle)
        {
            var baseUp = _transform.up;
            var direction = worldLookPosition - muzzle.position;
            var yawDirection = Vector3.ProjectOnPlane(direction, baseUp);
            var step = (180f / Mathf.Max(0.01f, rotationSpeed)) * Time.deltaTime;
            if (yawDirection.sqrMagnitude > 0.000001f)
                yawTransform.rotation = Quaternion.RotateTowards(yawTransform.rotation,
                    Quaternion.LookRotation(yawDirection, baseUp), step);

            var localDirection = yawTransform.InverseTransformDirection(worldLookPosition - muzzle.position);
            var elevation = Mathf.Atan2(localDirection.y,
                new Vector2(localDirection.x, localDirection.z).magnitude) * Mathf.Rad2Deg;
            var pitch = Quaternion.Euler(Mathf.Clamp(-elevation, -verticalTrackingAngle, verticalTrackingAngle), 0f, 0f);
            pitchTransform.localRotation = Quaternion.RotateTowards(pitchTransform.localRotation, pitch, step);
        }

    }
}
