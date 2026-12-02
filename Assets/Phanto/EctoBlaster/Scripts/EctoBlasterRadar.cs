// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System.Collections;
using System.Collections.Generic;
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

        [SerializeField] private PhantomFleeTarget _fleeTarget;

        private float destroyTime = 8f;

        private PolterblastTrigger _blasterTrigger;

        private IReadOnlyCollection<PhantomController> _targets;

        private Transform _transform;

        public float BlastRadius { get; set; } = 0.5f;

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
            _fleeTarget.Hide();
        }

        private IEnumerator Start()
        {
            Destroy(gameObject, destroyTime);

            _blasterTrigger = GetComponentInChildren<PolterblastTrigger>(true);
            Assert.IsNotNull(_blasterTrigger);
            Assert.IsNotNull(baseTransform);

            yield return null;

            while (true)
            {
                // Track both enemy types: Phantoms and Phanto.
                var targetFound = TryFindTarget(PhantomManager.Instance, out var targetPosition) &&
                                  Vector3.Distance(baseTransform.position, targetPosition) < BlastRadius;

                // Activate the Ecto stream when any enemy is inside its range.
                _blasterTrigger.AutomaticEnabled = targetFound;
                if (targetFound)
                    yield return StartCoroutine(RotateToDirection(targetPosition, rotationSpeed));

                yield return new WaitForSeconds(scanTime);
            }
        }

        private bool TryFindTarget(PhantomManager manager, out Vector3 targetPosition)
        {
            targetPosition = default;
            if (manager == null) return false;

            var foundTarget = false;
            var closestDistanceSquared = float.MaxValue;
            var origin = baseTransform.position;

            _targets = manager.ActivePhantoms;
            foreach (var phantom in _targets)
            {
                if (phantom == null || !phantom.isActiveAndEnabled) continue;
                ConsiderTarget(phantom.HeadPosition, origin, ref foundTarget, ref closestDistanceSquared,
                    ref targetPosition);
            }

            var phanto = manager.Phanto;
            if (phanto != null && phanto.isActiveAndEnabled)
            {
                ConsiderTarget(phanto.transform.position, origin, ref foundTarget, ref closestDistanceSquared,
                    ref targetPosition);
            }

            return foundTarget;
        }

        private static void ConsiderTarget(Vector3 candidate, Vector3 origin, ref bool foundTarget,
            ref float closestDistanceSquared, ref Vector3 targetPosition)
        {
            var distanceSquared = (candidate - origin).sqrMagnitude;
            if (distanceSquared >= closestDistanceSquared) return;

            foundTarget = true;
            closestDistanceSquared = distanceSquared;
            targetPosition = candidate;
        }

        /// <summary>
        ///     Rotates the turret to the desired target
        /// </summary>
        /// <param name="worldLookPosition">Target position to look at</param>
        /// <param name="timeToRotate">Desired movement time</param>
        /// <returns></returns>
        private IEnumerator RotateToDirection(Vector3 worldLookPosition,
            float timeToRotate)
        {
            var baseUp = _transform.up;
            var direction = worldLookPosition - pitchTransform.position;

            var yawRotation = yawTransform.rotation;
            var yawDirection = Vector3.ProjectOnPlane(direction, baseUp).normalized;
            var finalYawRotation = Quaternion.LookRotation(yawDirection, baseUp);

            var startRotation = pitchTransform.localRotation;
            // where will the barrel be pointing after the turret has rotated
            var pitchDirection = Quaternion.Inverse(finalYawRotation) * direction;
            var finalRotation = Quaternion.LookRotation(pitchDirection, Vector3.up);

            var time = 0f;
            while (time <= 1f)
            {
                time += Time.deltaTime / timeToRotate;

                yawTransform.rotation = Quaternion.Lerp(yawRotation, finalYawRotation, time);
                pitchTransform.localRotation = Quaternion.Lerp(startRotation, finalRotation, time);

                yield return null;
            }

            pitchTransform.localRotation = finalRotation;
            yawTransform.rotation = finalYawRotation;
        }

    }
}
