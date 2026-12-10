// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
using System.Collections.Generic;
using Phantom;
using Phantom.Environment.Scripts;
using PhantoUtils;
using UnityEngine;
using UnityEngine.Assertions;
using Object = UnityEngine.Object;

namespace Phanto
{
    /// <summary>
    ///     This class implements a "goo-ball" that bounces around a virtual environment and spreads goo.
    /// </summary>
    [MetaCodeSample("Phanto")]
    public class PhantoGooBall : MonoBehaviour
    {
        private static readonly Dictionary<Object, PhantoGooBall> _gooBalls = new Dictionary<Object, PhantoGooBall>();

        [SerializeField] private float maxbounces = 3;
        [SerializeField] private new Rigidbody rigidbody;
        [SerializeField] private float maxlifeTime = 10;

        private int _numBounces;
        private float _startTime;
        private float _lifeTime;

        private Collider _collider;

        private readonly List<ContactPoint> _contactPoints = new(256);

        private GameplaySettings.WinCondition _winCondition = GameplaySettings.WinCondition.DefeatPhanto;

        private PhantomBehaviour _launcher;
        private CrystalChaseTarget _defenseTarget;
        private LayerMask _originalExcludedLayers;
        private bool _hitDefense;

        private PoolManagerSingleton _poolManager;

        private void Awake()
        {
            _collider = GetComponent<Collider>();
            Assert.IsNotNull(_collider);

            if (rigidbody == null)
            {
                rigidbody = GetComponent<Rigidbody>();
            }

            Assert.IsNotNull(rigidbody);
            _originalExcludedLayers = rigidbody.excludeLayers;

            _gooBalls[_collider] = this;
            _gooBalls[transform] = this;
            _gooBalls[gameObject] = this;
        }

        private void Start()
        {
            _poolManager = PoolManagerSingleton.Instance;

            Assert.IsNotNull(_poolManager);
        }

        private void OnEnable()
        {
            _startTime = Time.time;
            _lifeTime = 0f;
            _hitDefense = false;
            _defenseTarget = null;
            _winCondition = GameplaySettings.WinCondition.DefeatPhanto;
        }

        private void OnDisable()
        {
            _launcher = null;
            _defenseTarget = null;
            rigidbody.excludeLayers = _originalExcludedLayers;
            _numBounces = 0;
        }

        private void OnDestroy()
        {
            _gooBalls.Remove(_collider);
            _gooBalls.Remove(transform);
            _gooBalls.Remove(gameObject);
        }

        private void FixedUpdate()
        {
            _lifeTime += Time.deltaTime;

            if (Time.time - _startTime < 2.0f) return;

#if UNITY_6000_0_OR_NEWER
            var sqrMagnitude = rigidbody.linearVelocity.sqrMagnitude;
#else
            var sqrMagnitude = rigidbody.velocity.sqrMagnitude;
#endif
            if (_lifeTime > maxlifeTime || sqrMagnitude <= Vector3.kEpsilon * Vector3.kEpsilon)
            {
                PoolManagerSingleton.Instance.Discard(gameObject);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!isActiveAndEnabled || _hitDefense) return;

            if (_defenseTarget != null)
            {
                var hitCollider = collision.collider;
                Debug.Log($"[PhantoGooBall] Collision: {hitCollider.name} " +
                    $"({LayerMask.LayerToName(hitCollider.gameObject.layer)}).", this);
                if (hitCollider.GetComponentInParent<TableCrystal>() is TableCrystal crystal &&
                    crystal.CrystalChaseTarget == _defenseTarget)
                {
                    _hitDefense = true;
                    var target = _defenseTarget;
                    PoolManagerSingleton.Instance.Discard(gameObject);
                    PhantomManager.Instance?.DamageDefenseCrystal(target, true);
                    return;
                }
            }

            if (!PhantoSceneMesh.IsSceneMesh(collision.gameObject))
            {
                return;
            }

            var pool = _poolManager != null ? _poolManager : PoolManagerSingleton.Instance;
            GameObject gooObject = null;
            if (pool != null && pool.SceneGooEnabled && collision.GetContacts(_contactPoints) > 0)
            {
                var contact = _contactPoints[0];
                // Raise the deposit slightly above the surface to avoid z-fighting.
                var offsetPoint = contact.point + contact.normal * 0.002f;
                gooObject = pool.StartGoo(offsetPoint, Quaternion.LookRotation(contact.normal));
            }

            if (_winCondition == GameplaySettings.WinCondition.DefeatAllPhantoms && pool != null)
            {
                if (!pool.SceneGooEnabled)
                {
                    pool.Discard(gameObject);
                    return;
                }
                if (gooObject != null && gooObject.TryGetComponent<PhantoGoo>(out var goo))
                {
                    goo.Extinguish();
                    pool.Discard(gameObject);
                    return;
                }
            }

            _numBounces++;
            if (_numBounces >= maxbounces)
            {
                if (pool != null) pool.Discard(gameObject);
                else Destroy(gameObject);
            }
        }

        public void NotifyLauncher()
        {
            // if projectile hit a target notify the mob that launched the projectile
            // so they know they're in a good position.
            if (_launcher != null)
            {
                _launcher.SuccessfulLaunch();
            }
        }

        public void LaunchProjectile(Vector3 launchPoint, Vector3 launchVector,
            GameplaySettings.WinCondition winCondition, PhantomBehaviour launcher)
        {
            _launcher = launcher;
            _winCondition = winCondition;

            rigidbody.LaunchProjectile(launchPoint, launchVector);
        }

        public void LaunchAtDefense(Vector3 launchPoint, Vector3 launchVector, CrystalChaseTarget target)
        {
            _defenseTarget = target;
            // The formal crystal opts into Projectile collisions; remove the ball's explicit veto.
            rigidbody.excludeLayers = _originalExcludedLayers.value & ~(1 << target.gameObject.layer);
            rigidbody.LaunchProjectile(launchPoint, launchVector);
        }

        public static bool TryGetGooBall(Object other, out PhantoGooBall result)
        {
            return _gooBalls.TryGetValue(other, out result);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (rigidbody == null) rigidbody = GetComponent<Rigidbody>();
        }
#endif
    }
}
