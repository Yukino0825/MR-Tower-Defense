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
        [SerializeField, Tooltip("Log a rate-limited sample of turret target and fire decisions.")]
        private bool logTurretDiagnostics;

        [SerializeField] private PhantomFleeTarget _fleeTarget;

        private float destroyTime = 8f;

        private PolterblastTrigger _blasterTrigger;

        private Transform _transform;
        private AimTarget _target;
        private float _muzzleReach;
        private float _nextDiagnosticTime;

        private readonly struct AimTarget
        {
            internal readonly Transform Point;
            private readonly global::Phanto.Enemy _enemy;

            internal AimTarget(Transform point, global::Phanto.Enemy enemy)
            {
                Point = point;
                _enemy = enemy;
            }

            internal bool IsAlive => Point != null && Point.gameObject.activeInHierarchy &&
                _enemy != null && _enemy.isActiveAndEnabled && _enemy.Health > 0f && !_enemy.invulnerable;
            internal string DiagnosticTarget => _enemy == null ? "none" :
                $"{_enemy.name} ({(_enemy.GetComponentInParent<global::Phanto.Phanto>() != null ? "Phanto" : "Phantom")}); " +
                $"HP={_enemy.Health:F2}, active={_enemy.isActiveAndEnabled}, invulnerable={_enemy.invulnerable}";
        }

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
            _target = default;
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
            // The muzzle sits forward of the pitch pivot along the barrel. A point inside
            // that reach cannot be hit by a forward shot even with the barrel fully aligned.
            _muzzleReach = Mathf.Max(0f, Vector3.Dot(muzzle.position - pitchTransform.position, muzzle.forward));
            _blasterTrigger.AutomaticTargetValid = () =>
                CanAimAt(_target, BlastRadius * BlastRadius, out _) && IsMuzzleAimed(muzzle);
            var nextScan = 0f;
            var nextReplacementScan = 0f;
            while (true)
            {
                var manager = PhantomManager.Instance;
                var canAttack = manager != null && manager.CanFireAutomaticTurret;
                var canAim = false;
                if (canAttack)
                {
                    var now = Time.time;
                    if (!ReferenceEquals(_target.Point, null) &&
                        !CanAimAt(_target, BlastRadius * BlastRadius, out _))
                    {
                        _target = default;
                        // Reacquire immediately after the first loss, but bound rapid losses at occlusion edges.
                        nextScan = Mathf.Min(nextScan, Mathf.Max(now, nextReplacementScan));
                        nextReplacementScan = nextScan + 0.08f;
                    }

                    if (now >= nextScan)
                    {
                        _target = FindTarget(manager);
                        nextScan = now + Mathf.Max(0.02f, scanTime);
                    }
                    canAim = _target.IsAlive;
                }

                var aimed = false;
                if (canAim)
                {
                    var point = _target.Point.position;
                    RotateToDirection(point);
                    aimed = IsMuzzleAimed(muzzle);
                }
                else
                    ReportDecision("TurretTarget", _target, canAttack ? "no eligible target" : "combat gate closed");
                _blasterTrigger.AutomaticEnabled = aimed;
                yield return null;
            }
        }

        private bool IsMuzzleAimed(Transform muzzle)
        {
            var point = _target.Point.position;
            var direction = point - muzzle.position;
            var angle = Vector3.Angle(muzzle.forward, direction);
            if (angle > 5f)
            {
                ReportDecision("TurretAim", _target, "muzzle not aligned", direction.sqrMagnitude, angle);
                return false;
            }
            if (Physics.Linecast(muzzle.position, point, out var hit, NavMeshConstants.SceneMeshLayerMask,
                    QueryTriggerInteraction.Ignore))
            {
                ReportDecision("TurretLineOfSight", _target, "muzzle blocked", direction.sqrMagnitude, angle, hit.collider);
                return false;
            }
            ReportDecision("TurretFire", _target, "aim and sight allow fire", direction.sqrMagnitude, angle);
            return true;
        }

        private AimTarget FindTarget(PhantomManager manager)
        {
            AimTarget target = default;
            var closestDistanceSquared = BlastRadius * BlastRadius;
            foreach (var phantom in manager.ActivePhantoms)
                if (phantom != null) Consider(phantom.HeadTarget, phantom.CombatEnemy);
            if (WaveManaged)
            {
                foreach (var phanto in manager.ActivePhantos)
                    if (phanto != null) Consider(phanto.transform, phanto.CombatEnemy);
            }
            else if (manager.Phanto != null)
            {
                Consider(manager.Phanto.transform, manager.Phanto.CombatEnemy);
            }
            return target;

            void Consider(Transform point, global::Phanto.Enemy enemy)
            {
                var candidate = new AimTarget(point, enemy);
                if (!CanAimAt(candidate, closestDistanceSquared, out var distanceSquared)) return;
                closestDistanceSquared = distanceSquared;
                target = candidate;
            }
        }

        private bool CanAimAt(AimTarget candidate, float maxDistanceSquared, out float distanceSquared)
        {
            distanceSquared = 0f;
            if (!candidate.IsAlive)
            {
                ReportDecision("TurretTarget", candidate, "inactive, defeated or invulnerable");
                return false;
            }

            var target = candidate.Point;
            distanceSquared = (target.position - baseTransform.position).sqrMagnitude;
            if (distanceSquared > maxDistanceSquared)
            {
                if (distanceSquared > BlastRadius * BlastRadius)
                    ReportDecision("TurretTarget", candidate, "outside range", distanceSquared);
                return false;
            }
            var direction = target.position - pitchTransform.position;
            if (direction.sqrMagnitude <= _muzzleReach * _muzzleReach)
            {
                ReportDecision("TurretAim", candidate, "inside muzzle reach", direction.sqrMagnitude);
                return false;
            }
            var elevation = Mathf.Abs(90f - Vector3.Angle(_transform.up, direction));
            if (elevation > verticalTrackingAngle)
            {
                ReportDecision("TurretAim", candidate, "outside pitch limit", distanceSquared, elevation);
                return false;
            }
            if (Physics.Linecast(pitchTransform.position, target.position, out var hit,
                    NavMeshConstants.SceneMeshLayerMask, QueryTriggerInteraction.Ignore))
            {
                ReportDecision("TurretLineOfSight", candidate, "pivot blocked", distanceSquared, elevation, hit.collider);
                return false;
            }
            return true;
        }

        private void ReportDecision(string stage, AimTarget target, string reason,
            float distanceSquared = -1f, float angle = -1f, Collider blocker = null)
        {
            if (!logTurretDiagnostics || Time.unscaledTime < _nextDiagnosticTime) return;
            _nextDiagnosticTime = Time.unscaledTime + 1f;
            var distance = distanceSquared >= 0f ? $"{Mathf.Sqrt(distanceSquared):F2} m" : "-";
            var degrees = angle >= 0f ? $"{angle:F1}°" : "-";
            var obstacle = blocker != null ? $"{blocker.name} ({LayerMask.LayerToName(blocker.gameObject.layer)})" : "-";
            var locked = target.Point != null && target.Point == _target.Point;
            Debug.Log($"[{stage}] {name} -> {target.DiagnosticTarget}; {reason}; " +
                $"distance={distance}, angle={degrees}, blocker={obstacle}, locked={locked}", this);
        }

        private void RotateToDirection(Vector3 worldLookPosition)
        {
            var baseUp = _transform.up;
            var direction = worldLookPosition - yawTransform.position;
            var yawDirection = Vector3.ProjectOnPlane(direction, baseUp);
            var step = (180f / Mathf.Max(0.01f, rotationSpeed)) * Time.deltaTime;
            if (yawDirection.sqrMagnitude > 0.000001f)
                yawTransform.rotation = Quaternion.RotateTowards(yawTransform.rotation,
                    Quaternion.LookRotation(yawDirection, baseUp), step);

            var localDirection = yawTransform.InverseTransformDirection(worldLookPosition - pitchTransform.position);
            var elevation = Mathf.Atan2(localDirection.y,
                new Vector2(localDirection.x, localDirection.z).magnitude) * Mathf.Rad2Deg;
            var pitch = Quaternion.Euler(Mathf.Clamp(-elevation, -verticalTrackingAngle, verticalTrackingAngle), 0f, 0f);
            pitchTransform.localRotation = Quaternion.RotateTowards(pitchTransform.localRotation, pitch, step);
        }

    }
}
