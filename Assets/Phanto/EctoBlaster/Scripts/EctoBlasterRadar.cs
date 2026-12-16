// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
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

        [SerializeField, Min(0.02f), Tooltip("Seconds between scans when no target is locked.")]
        private float scanTime = 0.2f;
        [SerializeField, Range(1f, 90f)] private float verticalTrackingAngle = 90f;
        [SerializeField, Range(1f, 20f), Tooltip("Maximum angle between the barrel and a verified shot path.")]
        private float fireAngleTolerance = 10f;
        [SerializeField, Tooltip("Log a rate-limited sample of turret target and fire decisions.")]
        private bool logTurretDiagnostics;

        [SerializeField] private PhantomFleeTarget _fleeTarget;

        private float destroyTime = 8f;

        private PolterblastTrigger _blasterTrigger;

        private Transform _transform;
        private AimTarget _target;
        private Transform _muzzle;
        private float _shortShotReach;
        private float _nextDiagnosticTime;
        private const double TargetFailureGrace = 1.0;
        private const double TargetRetryDelay = 1.0;
        private const double RangeReleaseGrace = 0.2;
        private const double ReplacementScanThrottle = 0.08;
        private const double AimProgressGrace = 0.25;
        private RadarState _state;
        private double _nextScan;
        private double _lastScan = double.NegativeInfinity;
        private double _lastObservedShot;
        private double? _cannotFireSince;
        private double? _outsideRangeSince;
        private double _lastAimProgress;
        private float _bestAimAngle;
        private bool _pathFailed;
        private ShotStatus? _shotRejection;
        private string _lastReleaseReason = "-";
        private string _lastReleasedTarget = "-";
        private string _transitionReason = "initializing";
        private int _scanInRange;
        private int _scanCandidates;
        private int _scanExcluded;
        private ShotStatus? _lastPathStatus;
        private float _lastAimAngle;
        private Collider _lastBlocker;
        private readonly List<(AimTarget Target, double Until)> _excluded = new(4);

        private enum RadarState { Inactive, Searching, Tracking, Firing, Blocked, Reacquiring }
        private enum ShotStatus { Ready, Turning, Invulnerable, Blocked, NoClearDirection, PitchLimit, OutOfRange, LostLife }

        private readonly struct AimPlan
        {
            internal readonly Vector3 Point;
            internal readonly bool ShortShot;

            internal AimPlan(Vector3 point, bool shortShot)
            {
                Point = point;
                ShortShot = shortShot;
            }
        }

        private readonly struct AimTarget
        {
            internal readonly Transform Point;
            private readonly global::Phanto.Enemy _enemy;
            private readonly uint _lifeVersion;

            internal AimTarget(Transform point, global::Phanto.Enemy enemy)
            {
                Point = point;
                _enemy = enemy;
                _lifeVersion = enemy != null ? enemy.LifeVersion : 0;
            }

            internal bool HasTarget => !ReferenceEquals(Point, null);
            internal bool IsSameLivingTarget => Point != null && Point.gameObject.activeInHierarchy &&
                _enemy != null && _enemy.isActiveAndEnabled && _enemy.Health > 0f && _enemy.LifeVersion == _lifeVersion;
            internal bool CanBeHit => !_enemy.invulnerable;
            internal Collider Hitbox => _enemy.CombatHitbox;
            internal bool MatchesLife(AimTarget other) => _enemy == other._enemy && _lifeVersion == other._lifeVersion;
            internal string DiagnosticTarget => _enemy == null ? "none" : $"{_enemy.name} life={_lifeVersion}";
        }

        public float BlastRadius { get; set; } = 0.5f;
        internal EctoBlasterSpawner WaveRangeSource { private get; set; }
        public bool WaveManaged { get; set; }

        public float DestroyTime
        {
            get => destroyTime;
            set => destroyTime = value;
        }

        private void Awake()
        {
            _transform = transform;
            _blasterTrigger = GetComponentInChildren<PolterblastTrigger>(true);
            Assert.IsNotNull(_fleeTarget);
            Assert.IsNotNull(_blasterTrigger);
            Assert.IsNotNull(baseTransform);
            _muzzle = _blasterTrigger.EctoParticleSystem.transform;
        }

        private void OnEnable()
        {
            ResetRadar("enabled; waiting for combat");
            _shortShotReach = Vector3.Distance(yawTransform.position, pitchTransform.position) +
                Vector3.Distance(pitchTransform.position, _muzzle.position);
            _blasterTrigger.ResolveAutomaticShot = TryResolveShot;
            _fleeTarget.SetPositionAndDirection(_transform.position, Vector3.zero);
            _fleeTarget.Show();
        }

        private void OnDisable()
        {
            ResetRadar("disabled");
            if (_blasterTrigger != null) _blasterTrigger.ResolveAutomaticShot = null;
            _fleeTarget.Hide();
        }

        private void Start()
        {
            if (!WaveManaged) Destroy(gameObject, destroyTime);
        }

        private void Update()
        {
            var manager = PhantomManager.Instance;
            var now = Time.timeAsDouble;
            if (manager == null || !manager.CanFireAutomaticTurret || !_blasterTrigger.isActiveAndEnabled)
            {
                if (_state != RadarState.Inactive)
                    ResetRadar(_blasterTrigger.isActiveAndEnabled ? "combat gate closed" : "weapon disabled");
                ReportDecision(now);
                return;
            }

            if (_state == RadarState.Inactive)
            {
                _nextScan = now;
                SetState(RadarState.Searching, "combat gate opened");
            }

            if (_target.HasTarget)
                TrackTarget(now);

            if (!_target.HasTarget && now >= _nextScan)
            {
                _lastScan = now;
                _nextScan = now + Mathf.Max(0.02f, scanTime);
                _target = FindTarget(manager, now);
                if (_target.HasTarget)
                {
                    ResetTracking(now);
                    SetState(RadarState.Tracking, "candidate acquired");
                    TrackTarget(now);
                }
                else
                {
                    SetState(RadarState.Searching, "scan found no eligible target");
                }
            }

            _blasterTrigger.AutomaticEnabled = _state == RadarState.Firing;
            ReportDecision(now);
        }

        private void ResetRadar(string reason)
        {
            _target = default;
            _excluded.Clear();
            _nextScan = 0;
            _lastScan = double.NegativeInfinity;
            _scanInRange = _scanCandidates = _scanExcluded = 0;
            _lastReleaseReason = "-";
            _lastReleasedTarget = "-";
            _transitionReason = reason;
            _state = RadarState.Inactive;
            _nextDiagnosticTime = 0f;
            ResetTracking(Time.timeAsDouble);
            if (_blasterTrigger != null) _blasterTrigger.AutomaticEnabled = false;
        }

        private void ResetTracking(double now)
        {
            _cannotFireSince = null;
            _outsideRangeSince = null;
            _lastAimProgress = now;
            _bestAimAngle = float.PositiveInfinity;
            _pathFailed = false;
            _shotRejection = null;
            _lastObservedShot = _blasterTrigger != null ? _blasterTrigger.LastShotTime : double.NegativeInfinity;
            _lastPathStatus = null;
            _lastAimAngle = -1f;
            _lastBlocker = null;
        }

        private void SetState(RadarState state, string reason)
        {
            if (_state == state) return;
            _state = state;
            _transitionReason = reason;
        }

        private void ReleaseTarget(double now, ShotStatus status, bool exclude)
        {
            if (exclude) _excluded.Add((_target, now + TargetRetryDelay));
            _lastReleaseReason = status == ShotStatus.Ready ? "no particle emitted" : status.ToString();
            if (logTurretDiagnostics) _lastReleasedTarget = _target.DiagnosticTarget;
            _target = default;
            ResetTracking(now);
            _nextScan = System.Math.Max(now, _lastScan + ReplacementScanThrottle);
            SetState(RadarState.Reacquiring, exclude ? "locked life temporarily excluded" : "locked target lost");
        }

        private void TrackTarget(double now)
        {
            if (!_target.IsSameLivingTarget)
            {
                ReleaseTarget(now, ShotStatus.LostLife, false);
                return;
            }

            // Only an actual particle emission restarts the no-fire timer. Finding
            // a path or changing from blocked to turning is not a successful shot.
            var shotTime = _blasterTrigger.LastShotTime;
            if (shotTime > _lastObservedShot)
            {
                _lastObservedShot = shotTime;
                _cannotFireSince = shotTime;
                _pathFailed = false;
                _shotRejection = null;
                _bestAimAngle = float.PositiveInfinity;
                _lastAimProgress = now;
            }
            _cannotFireSince ??= now;

            if (!IsInRange(_target.Point.position))
            {
                _outsideRangeSince ??= now;
                _lastPathStatus = ShotStatus.OutOfRange;
                SetState(RadarState.Blocked, "outside firing range; range grace");
                if (now >= _outsideRangeSince.Value + RangeReleaseGrace)
                    ReleaseTarget(now, ShotStatus.OutOfRange, false);
                return;
            }
            _outsideRangeSince = null;

            var status = EvaluateShot(_target, rotate: true, out _, out _, out var angle, out var blocker);
            _lastPathStatus = status;
            _lastAimAngle = angle;
            _lastBlocker = blocker;
            var failure = status == ShotStatus.Ready ? _shotRejection ?? status : status;
            if (failure is ShotStatus.Blocked or ShotStatus.NoClearDirection or ShotStatus.PitchLimit)
                _pathFailed = true;
            if (status == ShotStatus.Turning && angle <= _bestAimAngle - 1f)
            {
                _bestAimAngle = angle;
                _lastAimProgress = now;
            }

            // Permit a slower normal turn while the angular error makes progress,
            // with a finite budget even when a fast target keeps changing bearing.
            var completingTurn = status == ShotStatus.Turning ||
                (failure == ShotStatus.Ready && _state == RadarState.Tracking);
            var turningNormally = completingTurn && !_pathFailed &&
                now - _lastAimProgress <= AimProgressGrace &&
                now < _cannotFireSince.Value + Mathf.Max((float)TargetFailureGrace, rotationSpeed * 2f + 0.2f);
            if (now >= _cannotFireSince.Value + TargetFailureGrace && !turningNormally)
            {
                ReleaseTarget(now, failure, true);
                return;
            }

            switch (status)
            {
                case ShotStatus.Ready:
                    SetState(RadarState.Firing, "legal trajectory; weapon cooldown applies");
                    break;
                case ShotStatus.Turning:
                    SetState(RadarState.Tracking, "turning toward candidate trajectory");
                    break;
                default:
                    SetState(RadarState.Blocked, "waiting for a legal shot");
                    break;
            }
        }

        private ShotStatus EvaluateShot(AimTarget target, bool rotate, out Vector3 origin, out Vector3 direction,
            out float angle, out Collider blocker)
        {
            origin = direction = default;
            angle = -1f;
            var status = PlanAim(target, out var plan, out blocker);
            if (status != ShotStatus.Ready) return status;
            if (rotate) RotateToDirection(plan.Point, plan.ShortShot);
            if (!target.CanBeHit) return ShotStatus.Invulnerable;
            return CheckShot(target, plan, out origin, out direction, out angle, out blocker);
        }

        // Weapon Update may run before the radar. Validate the current life and
        // path, and report a veto back to the watchdog without resetting it.
        private bool TryResolveShot(out Vector3 origin, out Vector3 direction)
        {
            origin = direction = default;
            if (!isActiveAndEnabled || _state != RadarState.Firing) return false;
            if (!_target.IsSameLivingTarget)
            {
                _shotRejection = ShotStatus.LostLife;
                return false;
            }
            if (!IsInRange(_target.Point.position))
            {
                _shotRejection = ShotStatus.OutOfRange;
                return false;
            }

            var status = EvaluateShot(_target, rotate: false, out origin, out direction, out _, out _);
            if (status == ShotStatus.Ready) return true;
            _shotRejection = status;
            return false;
        }

        private ShotStatus PlanAim(AimTarget target, out AimPlan plan, out Collider blocker)
        {
            plan = default;
            blocker = null;
            var hitbox = target.Hitbox;
            if (hitbox == null || !hitbox.enabled || !hitbox.gameObject.activeInHierarchy)
                return ShotStatus.NoClearDirection;

            var bounds = hitbox.bounds;
            var center = bounds.center;
            var offset = Vector3.up * (bounds.extents.y * 0.5f);
            var nearDistance = _shortShotReach + bounds.extents.magnitude;
            var nearDistanceSquared = nearDistance * nearDistance;
            var centerStatus = PlanPoint(hitbox, center, nearDistanceSquared, out plan, out blocker);
            if (centerStatus == ShotStatus.Ready) return centerStatus;
            var upperStatus = PlanPoint(hitbox, center + offset, nearDistanceSquared, out var upperPlan, out var upperBlocker);
            if (upperStatus == ShotStatus.Ready)
            {
                plan = upperPlan;
                return upperStatus;
            }
            var lowerStatus = PlanPoint(hitbox, center - offset, nearDistanceSquared, out var lowerPlan, out var lowerBlocker);
            if (lowerStatus == ShotStatus.Ready)
            {
                plan = lowerPlan;
                return lowerStatus;
            }
            if (upperStatus == ShotStatus.Blocked)
            {
                plan = upperPlan;
                blocker = upperBlocker;
            }
            else if (lowerStatus == ShotStatus.Blocked)
            {
                plan = lowerPlan;
                blocker = lowerBlocker;
            }
            // An aimable but obstructed sample takes precedence over a pitch or hitbox failure.
            return blocker != null ? ShotStatus.Blocked : centerStatus;
        }

        private ShotStatus PlanPoint(Collider hitbox, Vector3 point, float nearDistanceSquared,
            out AimPlan plan, out Collider blocker)
        {
            var yawOrigin = yawTransform.position;
            var fromYaw = point - yawOrigin;
            // For a hit surface in front of the yaw pivot but within barrel reach,
            // the muzzle may already be inside or beyond the hitbox.
            RaycastHit hit = default;
            var shortShot = fromYaw.sqrMagnitude <= nearDistanceSquared &&
                TryHitSurface(hitbox, yawOrigin, point, out hit) && hit.distance <= _shortShotReach;
            plan = new AimPlan(point, shortShot);
            blocker = null;
            var origin = shortShot ? yawOrigin : pitchTransform.position;
            if (!IsWithinPitchLimit(point - origin)) return ShotStatus.PitchLimit;
            if (!shortShot && !TryHitSurface(hitbox, origin, point, out hit)) return ShotStatus.NoClearDirection;
            return IsSightBlocked(origin, hit.point, out blocker) ? ShotStatus.Blocked : ShotStatus.Ready;
        }

        private ShotStatus CheckShot(AimTarget target, AimPlan plan, out Vector3 origin, out Vector3 direction,
            out float angle, out Collider blocker)
        {
            var aimOrigin = plan.ShortShot ? yawTransform.position : _muzzle.position;
            origin = aimOrigin;
            direction = (plan.Point - origin).normalized;
            var trackingOrigin = plan.ShortShot ? aimOrigin : pitchTransform.position;
            angle = Vector3.Angle(_muzzle.forward, plan.Point - trackingOrigin);
            blocker = null;
            if (angle > fireAngleTolerance) return ShotStatus.Turning;

            // Prefer the visible muzzle whenever it can still fire forward into the hitbox.
            var muzzleDirection = (plan.Point - _muzzle.position).normalized;
            var muzzleAngle = Vector3.Angle(_muzzle.forward, muzzleDirection);
            if (muzzleAngle <= fireAngleTolerance &&
                TryHitSurface(target.Hitbox, _muzzle.position, plan.Point, out var muzzleHit))
            {
                if (!IsSightBlocked(pitchTransform.position, _muzzle.position, out blocker) &&
                    !IsSightBlocked(_muzzle.position, muzzleHit.point, out blocker))
                {
                    origin = _muzzle.position;
                    direction = muzzleDirection;
                    angle = muzzleAngle;
                    return ShotStatus.Ready;
                }
                if (!plan.ShortShot) return ShotStatus.Blocked;
            }

            if (!plan.ShortShot || !TryHitSurface(target.Hitbox, aimOrigin, plan.Point, out var shortHit) ||
                shortHit.distance > _shortShotReach)
                return ShotStatus.NoClearDirection;

            // This still emits exactly one ordinary particle. A collider intercept
            // and an unobstructed segment are required before moving the launch back.
            return IsSightBlocked(origin, shortHit.point, out blocker) ? ShotStatus.Blocked : ShotStatus.Ready;
        }

        private static bool TryHitSurface(Collider hitbox, Vector3 origin, Vector3 point, out RaycastHit hit)
        {
            var displacement = point - origin;
            var distance = displacement.magnitude;
            // Collider.Raycast rejects an origin that is already inside the target.
            hit = default;
            return distance > 0.001f &&
                hitbox.Raycast(new Ray(origin, displacement / distance), out hit, distance + 0.001f);
        }

        private AimTarget FindTarget(PhantomManager manager, double now)
        {
            for (var i = _excluded.Count - 1; i >= 0; i--)
                if (_excluded[i].Until <= now || !_excluded[i].Target.IsSameLivingTarget)
                    _excluded.RemoveAt(i);

            AimTarget target = default;
            var bestPriority = int.MaxValue;
            var closestDistanceSquared = float.PositiveInfinity;
            var defense = manager.DefenseTarget;
            var defensePosition = defense != null ? defense.Position : baseTransform.position;
            _scanInRange = _scanCandidates = _scanExcluded = 0;
            foreach (var phantom in manager.ActivePhantoms)
            {
                if (phantom == null) continue;
                var candidate = new AimTarget(phantom.HeadTarget, phantom.CombatEnemy);
                if (!IsEligibleCandidate(candidate)) continue;
                var priority = defense != null && phantom.IsAttackingDefense(defense) ? 0 : 1;
                Consider(candidate, priority, (candidate.Point.position - defensePosition).sqrMagnitude);
            }

            if (!target.HasTarget || logTurretDiagnostics)
            {
                if (WaveManaged)
                {
                    foreach (var phanto in manager.ActivePhantos)
                        if (phanto != null) ConsiderFlying(phanto.transform, phanto.CombatEnemy);
                }
                else if (manager.Phanto != null)
                {
                    ConsiderFlying(manager.Phanto.transform, manager.Phanto.CombatEnemy);
                }
            }

            return target;

            void ConsiderFlying(Transform point, global::Phanto.Enemy enemy)
            {
                var candidate = new AimTarget(point, enemy);
                if (IsEligibleCandidate(candidate))
                    Consider(candidate, 2, (point.position - baseTransform.position).sqrMagnitude);
            }

            void Consider(AimTarget candidate, int priority, float distanceSquared)
            {
                var improves = priority < bestPriority ||
                    (priority == bestPriority && distanceSquared < closestDistanceSquared);
                if ((!improves && !logTurretDiagnostics) || PlanAim(candidate, out _, out _) != ShotStatus.Ready)
                    return;
                if (logTurretDiagnostics) _scanCandidates++;
                if (!improves) return;
                bestPriority = priority;
                closestDistanceSquared = distanceSquared;
                target = candidate;
            }
        }

        private bool IsEligibleCandidate(AimTarget candidate)
        {
            if (!candidate.IsSameLivingTarget || !IsInRange(candidate.Point.position))
                return false;
            if (logTurretDiagnostics) _scanInRange++;
            foreach (var exclusion in _excluded)
                if (candidate.MatchesLife(exclusion.Target))
                {
                    if (logTurretDiagnostics) _scanExcluded++;
                    return false;
                }
            return candidate.CanBeHit;
        }

        private bool IsInRange(Vector3 point)
        {
            var radius = WaveRangeSource != null ? WaveRangeSource.WaveAttackRadius : BlastRadius;
            return (point - baseTransform.position).sqrMagnitude <= radius * radius;
        }

        private bool IsWithinPitchLimit(Vector3 direction) =>
            Mathf.Abs(90f - Vector3.Angle(_transform.up, direction)) <= verticalTrackingAngle;

        private static bool IsSightBlocked(Vector3 from, Vector3 to, out Collider blocker)
        {
            var blocked = Physics.Linecast(from, to, out var hit, NavMeshConstants.SceneMeshLayerMask,
                QueryTriggerInteraction.Ignore);
            blocker = hit.collider;
            return blocked;
        }

        private void ReportDecision(double now)
        {
            if (!logTurretDiagnostics || Time.unscaledTime < _nextDiagnosticTime) return;
            _nextDiagnosticTime = Time.unscaledTime + 1f;
            var hasTarget = _target.Point != null;
            var centerDistance = hasTarget ? Vector3.Distance(baseTransform.position, _target.Point.position) : -1f;
            var muzzleDistance = hasTarget ? Vector3.Distance(_muzzle.position, _target.Point.position) : -1f;
            var obstacle = _lastBlocker != null
                ? $"{_lastBlocker.name} ({LayerMask.LayerToName(_lastBlocker.gameObject.layer)})" : "-";
            var activeExclusions = 0;
            foreach (var exclusion in _excluded)
                if (exclusion.Until > now && exclusion.Target.IsSameLivingTarget) activeExclusions++;
            Debug.Log($"[TurretRadar] id={GetEntityId()} state={_state} target={_target.DiagnosticTarget}; " +
                $"center={centerDistance:F2}m muzzle={muzzleDistance:F2}m angle={_lastAimAngle:F1}deg; " +
                $"inRange={_scanInRange} candidates={_scanCandidates} excluded={_scanExcluded} " +
                $"activeExclusions={activeExclusions}; scanAt={_lastScan:F2} nextScan={_nextScan:F2}; " +
                $"noFireFor={now - (_cannotFireSince ?? now):F2}s lastShot={_blasterTrigger.LastShotTime:F2}; " +
                $"path={_lastPathStatus} emissionVeto={_shotRejection} blocker={obstacle}; " +
                $"lastRelease={_lastReleaseReason} releasedTarget={_lastReleasedTarget}; transition={_transitionReason}", this);
        }

        private void RotateToDirection(Vector3 worldLookPosition, bool shortShot)
        {
            var baseUp = _transform.up;
            var direction = worldLookPosition - yawTransform.position;
            var yawDirection = Vector3.ProjectOnPlane(direction, baseUp);
            var step = (180f / Mathf.Max(0.01f, rotationSpeed)) * Time.deltaTime;
            if (yawDirection.sqrMagnitude > 0.000001f)
                yawTransform.rotation = Quaternion.RotateTowards(yawTransform.rotation,
                    Quaternion.LookRotation(yawDirection, baseUp), step);

            var pitchOrigin = shortShot ? yawTransform.position : pitchTransform.position;
            var localDirection = yawTransform.InverseTransformDirection(worldLookPosition - pitchOrigin);
            var elevation = Mathf.Atan2(localDirection.y,
                new Vector2(localDirection.x, localDirection.z).magnitude) * Mathf.Rad2Deg;
            var pitch = Quaternion.Euler(Mathf.Clamp(-elevation, -verticalTrackingAngle, verticalTrackingAngle), 0f, 0f);
            pitchTransform.localRotation = Quaternion.RotateTowards(pitchTransform.localRotation, pitch, step);
        }

    }
}
