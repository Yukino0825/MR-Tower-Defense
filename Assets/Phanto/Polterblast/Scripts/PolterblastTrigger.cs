// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
using System.Collections;
using System.Collections.Generic;
using Phanto;
using Phanto.Audio.Scripts;
using Phantom;
using UnityEngine;
using Oculus.Haptics;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

/// <summary>
/// Controls the triggering of a Polterblast.
/// </summary>
[MetaCodeSample("Phanto")]
public class PolterblastTrigger : MonoBehaviour
{
    private const float FireInterval = 0.05f;
    private const float BulletParticleSize = 0.2f;
    private const float BulletParticleLength = 0.4f;

    private static readonly Dictionary<Object, PolterblastTrigger> triggerDictionary =
        new Dictionary<Object, PolterblastTrigger>();

    private static readonly int ActivateID = Animator.StringToHash("ACTIVATE");
    private static int _turretProjectileLayer;
    private static Mesh _bulletMesh;
    private static float _accumulatedDamage = 0.0f;
    private static float _accumulatedSplash = 0.0f;

    [SerializeField] private PhantoPolterblastSfxBehavior hoseSfx;

    [SerializeField] private Animator hoseAnimator;
    [SerializeField] private Animator handleAnimator;

    [SerializeField] private ParticleSystem ectoParticleSystem;
    [SerializeField] private Material bulletMaterial;
    [SerializeField] private bool automaticEnabled;
    [SerializeField, Tooltip("Log each projectile hit batch for damage diagnostics.")]
    private bool logProjectileHits;

    [SerializeField] private OVRInput.RawButton triggerButton;
    [SerializeField, Min(0f)] private float playerDamageMultiplier = 2.00f;
    [SerializeField, Min(0.01f)] private float playerFireRateMultiplier = 0.70f;
    [SerializeField, Min(0f)] private float turretDamageMultiplier = 1.75f;
    [SerializeField, Min(0.01f)] private float turretFireRateMultiplier = 0.90f;

    [SerializeField] private bool playHaptics = true;
    [SerializeField] private bool playAnimations = true;

    [SerializeField] private HapticClip hapticClip;

    [SerializeField] private HapticCollection hapticCollection;

    [SerializeField] private float hapticClipPlayerAmplitude = 1.0f;
    [SerializeField, Range(1, 10)] private float maxPlayerAmplitudeScale = 5.0f;
    [SerializeField, Range(0, 2)] private float splashScale = 0.5f;

    private HapticClipPlayer _hapticClipPlayer;
    private Controller _rightHand = Controller.Right;

    private bool _hapticsActive;
    private bool _triggerPulled;
    private bool _wasTriggerPulled;
    private double _nextShotTime;
    private double _lastShotTime = double.NegativeInfinity;
    private Coroutine _hapticLoopCoroutine;

    private Transform _transform;
    private float _lastFrameDamage = 0;
    private float _lastFrameSplash = 0;

    public bool AutomaticEnabled
    {
        get => automaticEnabled;
        set => automaticEnabled = value;
    }

    public ParticleSystem EctoParticleSystem => ectoParticleSystem;
    public Vector3 Position => transform.position;
    private bool _waitForTriggerRelease;
    private PhantomManager _upgradeMatch;
    private bool _listeningForUpgrades;
    private float _effectiveDamageMultiplier;
    private float _effectiveShotInterval;
    internal delegate bool AutomaticShotResolver(out Vector3 origin, out Vector3 direction);
    internal AutomaticShotResolver ResolveAutomaticShot { get; set; }
    internal double LastShotTime => _lastShotTime;

    internal bool IsTurretWeapon => ectoParticleSystem.gameObject.layer == _turretProjectileLayer;
    internal float ProjectileDamageMultiplier => _effectiveDamageMultiplier;
    internal bool LogsProjectileHits => logProjectileHits;

    internal static void LogProjectileHit(GameObject source, Enemy target, int hitCount, float previousHealth)
    {
        var currentHealth = Mathf.Max(0f, target.Health);
        var damage = Mathf.Max(0f, previousHealth) - currentHealth;
        var weapon = source.layer == _turretProjectileLayer ? "Ecto Blaster" : "Polterblast";
        Debug.Log($"[ProjectileHit] {weapon} -> {target.name}; hits={hitCount}; " +
                  $"damage={damage:F4}; HP={Mathf.Max(0f, previousHealth):F4} -> {currentHealth:F4}", target);
    }

    private void Awake()
    {
        _turretProjectileLayer = LayerMask.NameToLayer("Blaster");
        _transform = transform;
        ConfigureProjectileVisuals();
        ectoParticleSystem.gameObject.AddComponent<ProjectileParticleHits>();

        if (playHaptics)
        {
            // Initialize haptic clip player with the clip from the inspector
            _hapticClipPlayer = new HapticClipPlayer(hapticClip);
            _hapticClipPlayer.amplitude = hapticClipPlayerAmplitude;
        }
    }

    private void Start()
    {
        if (playAnimations)
        {
            if (hoseAnimator != null) hoseAnimator.SetBool(ActivateID, false);
            handleAnimator.SetBool(ActivateID, false);
        }
    }

    private void OnEnable()
    {
        BindCombatUpgrades(gameObject.scene.name == "GameScene" ? PhantomManager.Instance : null);
        if (!triggerDictionary.TryAdd(ectoParticleSystem.gameObject, this))
        {
            Debug.LogWarning("double registering particle system");
        }
    }

    private void OnDisable()
    {
        BindCombatUpgrades(null);
        StopHapticLoop();
        if (IsTurretWeapon) ResetShotTiming();

        triggerDictionary.Remove(ectoParticleSystem.gameObject);
    }

    private void OnDestroy()
    {
        _hapticClipPlayer?.Dispose();
    }

    internal void BindCombatUpgrades(PhantomManager match)
    {
        if (match != null && (!match.UsesDefenseCrystal || match.gameObject.scene != gameObject.scene))
            match = null;

        if (_upgradeMatch != match || match == null)
        {
            if (_listeningForUpgrades && _upgradeMatch != null)
                _upgradeMatch.FormalUpgradePurchased -= OnFormalUpgradePurchased;
            _listeningForUpgrades = false;
            _upgradeMatch = match;
        }
        if (isActiveAndEnabled && _upgradeMatch != null && !_listeningForUpgrades)
        {
            _upgradeMatch.FormalUpgradePurchased += OnFormalUpgradePurchased;
            _listeningForUpgrades = true;
        }

        RefreshCombatUpgrades();
    }

    private UpgradeShopUI.UpgradeTarget UpgradeTarget =>
        IsTurretWeapon ? UpgradeShopUI.UpgradeTarget.Turret : UpgradeShopUI.UpgradeTarget.Weapon;

    private void OnFormalUpgradePurchased(UpgradeShopUI.UpgradeTarget target, UpgradeShopUI.UpgradeStat stat, int level)
    {
        if (isActiveAndEnabled && _upgradeMatch != null && !_upgradeMatch.IsGameEnded && target == UpgradeTarget)
            RefreshCombatUpgrades();
    }

    private void RefreshCombatUpgrades()
    {
        var target = UpgradeTarget;
        var isTurret = target == UpgradeShopUI.UpgradeTarget.Turret;
        var baseDamage = isTurret ? turretDamageMultiplier : playerDamageMultiplier;
        var baseRate = isTurret ? turretFireRateMultiplier : playerFireRateMultiplier;
        var damageBonus = _upgradeMatch != null
            ? _upgradeMatch.GetCombatUpgradeBonus(target, UpgradeShopUI.UpgradeStat.Damage) : 0f;
        var rateBonus = _upgradeMatch != null
            ? _upgradeMatch.GetCombatUpgradeBonus(target, UpgradeShopUI.UpgradeStat.FireRate) : 0f;

        _effectiveDamageMultiplier = CombatUpgradeMath.DamageMultiplier(baseDamage, damageBonus);
        var interval = CombatUpgradeMath.ShotInterval(FireInterval, baseRate, rateBonus);
        if (_effectiveShotInterval != interval)
        {
            _effectiveShotInterval = interval;
            _nextShotTime = _lastShotTime + interval;
        }

        if (_upgradeMatch != null && _upgradeMatch.Score != null && _upgradeMatch.LogCombatUpgrades)
        {
            var damageLevel = _upgradeMatch.GetUpgradeLevel(target, UpgradeShopUI.UpgradeStat.Damage);
            var rateLevel = _upgradeMatch.GetUpgradeLevel(target, UpgradeShopUI.UpgradeStat.FireRate);
            var baseShotsPerSecond = 1f / CombatUpgradeMath.ShotInterval(FireInterval, baseRate, 0f);
            Debug.Log($"[Upgrade] {target} Damage Lv.{damageLevel} FireRate Lv.{rateLevel}; " +
                      $"BaseDamageMultiplier={baseDamage:F4} EffectiveDamageMultiplier={_effectiveDamageMultiplier:F4}; " +
                      $"BaseFireRate={baseShotsPerSecond:F4} EffectiveFireRate={1f / interval:F4} (nominal shots/s).", this);
        }
    }

    private void Update()
    {
        var manager = Phantom.PhantomManager.Instance;
        if (IsTurretWeapon)
        {
            _triggerPulled = automaticEnabled && manager is not { CanFireAutomaticTurret: false };
        }
        else
        {
            var held = OVRInput.Get(triggerButton);
            _triggerPulled = !_waitForTriggerRelease && held && manager is not { GameplayInputBlocked: true };
            if (!held) _waitForTriggerRelease = false;
        }

        var interval = _effectiveShotInterval;
        if (_triggerPulled)
        {
            var now = Time.timeAsDouble;
            var muzzle = ectoParticleSystem.transform;
            var origin = muzzle.position;
            var direction = muzzle.forward;
            if (now >= _nextShotTime &&
                (!IsTurretWeapon || ResolveAutomaticShot == null || ResolveAutomaticShot(out origin, out direction)))
            {
                Play();
                ectoParticleSystem.Emit(new ParticleSystem.EmitParams
                {
                    position = origin,
                    velocity = direction * ectoParticleSystem.main.startSpeed.constant
                }, 1);
                _lastShotTime = now;
                // Carry frame rounding forward during sustained fire without emitting catch-up bursts.
                var scheduledNextShot = _nextShotTime + interval;
                _nextShotTime = _wasTriggerPulled && scheduledNextShot > now ? scheduledNextShot : now + interval;
            }
        }

        else
        {
            // A new press or target reacquisition must respect the time of the last actual shot.
            if (_wasTriggerPulled) _nextShotTime = _lastShotTime + interval;

            if (_hapticsActive && automaticEnabled == false)
            {
                _hapticsActive = false;
                StopHapticLoop();
            }

            StopHose();

            if (hoseSfx.isOn) hoseSfx.StopSfx();
        }

        _wasTriggerPulled = _triggerPulled;

        if (_hapticsActive)
        {
            ProcessHapticFrequency(_hapticClipPlayer);
            ProcessHapticAmplitude(_hapticClipPlayer);
        }

        var delta = Time.deltaTime;
        _lastFrameDamage = Mathf.Lerp(_lastFrameDamage, 0, delta);
        _lastFrameSplash = Mathf.Lerp(_lastFrameSplash, 0, delta);
    }

    private void ConfigureProjectileVisuals()
    {
        if (ectoParticleSystem == null)
            throw new InvalidOperationException("The Polterblast projectile particle system is not assigned.");

        if (bulletMaterial == null)
            throw new InvalidOperationException("The Polterblast bullet material is not assigned.");

        var bulletRenderer = ectoParticleSystem.GetComponent<ParticleSystemRenderer>();
        if (bulletRenderer == null)
            throw new InvalidOperationException("The Polterblast projectile particle renderer is missing.");

        foreach (var particleSystem in ectoParticleSystem.GetComponentsInChildren<ParticleSystem>(true))
        {
            var emission = particleSystem.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;

            if (particleSystem == ectoParticleSystem)
                continue;

            var renderer = particleSystem.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
                renderer.enabled = false;
        }

        var main = ectoParticleSystem.main;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSize3D = true;
        main.startSizeX = BulletParticleSize;
        main.startSizeY = BulletParticleLength;
        main.startSizeZ = BulletParticleSize;
        main.startColor = Color.white;
        main.startRotation3D = true;
        main.startRotationX = Mathf.PI * 0.5f;
        main.startRotationY = 0f;
        main.startRotationZ = 0f;

        var shape = ectoParticleSystem.shape;
        shape.enabled = false;

        var collision = ectoParticleSystem.collision;
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.sendCollisionMessages = true;
        collision.bounce = 0f;
        collision.lifetimeLoss = 1f;

        var velocityOverLifetime = ectoParticleSystem.velocityOverLifetime;
        velocityOverLifetime.enabled = false;

        bulletRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        bulletRenderer.alignment = ParticleSystemRenderSpace.Velocity;
        bulletRenderer.mesh = GetBulletMesh();
        bulletRenderer.sharedMaterial = bulletMaterial;
    }

    private static Mesh GetBulletMesh()
    {
        if (_bulletMesh != null)
            return _bulletMesh;

        var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _bulletMesh = cylinder.GetComponent<MeshFilter>().sharedMesh;
        cylinder.SetActive(false);
        Destroy(cylinder);

        if (_bulletMesh == null)
            throw new InvalidOperationException("The built-in cylinder mesh could not be loaded.");

        return _bulletMesh;
    }

    private void ProcessHapticFrequency(HapticClipPlayer player)
    {
        // Slightly modulate frequency during playback
        // TODO IDEA: modulate the frequency when the right hand is moved?
        player.frequencyShift = Random.Range(-0.25f, 0.25f);
    }

    private void ProcessHapticAmplitude(HapticClipPlayer player)
    {
        // Increase the amplitude based on how much damage done this frame.
        _lastFrameSplash = Mathf.Clamp(_lastFrameSplash + _accumulatedSplash * splashScale, 0, 5);
        _accumulatedSplash = 0;

        _lastFrameDamage = Mathf.Clamp(_lastFrameDamage + _accumulatedDamage, 0, 5);
        _accumulatedDamage = 0;

        var scale = MathUtils.Remap(0, 5, 1, maxPlayerAmplitudeScale, Mathf.Max(_lastFrameDamage, _lastFrameSplash));

        // scale the haptic player's amplitude by how much damage we dealt.
        player.amplitude = hapticClipPlayerAmplitude * scale;

        // XRGizmos.DrawString($"{_lastFrameDamage:F1}\n{_lastFrameSplash:F1}", _transform.position, _transform.rotation, Color.green, 0.05f);
    }

    private void StartHapticLoop()
    {
        if (!playHaptics) return;

        if (_hapticLoopCoroutine != null)
        {
            StopCoroutine(_hapticLoopCoroutine);
        }

        _hapticLoopCoroutine = StartCoroutine(HapticLoopCoroutine());
    }

    private IEnumerator HapticLoopCoroutine()
    {
        // pick a random start effect.
        var startEffect = hapticCollection.GetRandomPlayer();
        startEffect.Play(_rightHand);

        // wait until effect is done.
        yield return new WaitForSeconds(startEffect.clipDuration);

        // Set looping to true
        _hapticClipPlayer.isLooping = true;

        // Play the looping clip
        _hapticClipPlayer.Play(_rightHand);
    }

    private void StopHapticLoop()
    {
        if (_hapticLoopCoroutine != null)
        {
            StopCoroutine(_hapticLoopCoroutine);
            _hapticLoopCoroutine = null;
        }

        if (_hapticClipPlayer == null)
        {
            return;
        }

        _hapticClipPlayer.isLooping = false;
        _hapticClipPlayer.Stop();
    }

    private void StartHose()
    {
        if (ectoParticleSystem.isPlaying == false) ectoParticleSystem.Play(true);

        if (playAnimations)
        {
            if (hoseAnimator != null) hoseAnimator.SetBool(ActivateID, true);
            handleAnimator.SetBool(ActivateID, true);
        }
    }

    private void StopHose()
    {
        ectoParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        if (playAnimations)
        {
            if (hoseAnimator != null) hoseAnimator.SetBool(ActivateID, false);
            handleAnimator.SetBool(ActivateID, false);
        }
    }

    internal void RequireTriggerRelease(bool stopFire)
    {
        _waitForTriggerRelease = true;
        if (stopFire && isActiveAndEnabled) StopFireEffects();
    }

    internal void ClearWaveFire()
    {
        StopFireEffects();
        if (IsTurretWeapon) ResetShotTiming();
    }

    private void StopFireEffects()
    {
        automaticEnabled = false;
        _triggerPulled = false;
        _hapticsActive = false;
        StopHapticLoop();
        StopHose();
        ectoParticleSystem.Clear(true);
        hoseSfx.isOn = false;
        hoseSfx.StopAllCoroutines();
        hoseSfx.ForceStop();
        if (hoseSfx.stopSrc != null) hoseSfx.stopSrc.Stop();
    }

    private void ResetShotTiming()
    {
        _nextShotTime = 0d;
        _lastShotTime = double.NegativeInfinity;
        _wasTriggerPulled = false;
    }

    private void Play()
    {
        StartHose();

        if (playHaptics && !_hapticsActive)
        {
            _hapticsActive = true;
            StartHapticLoop();
        }

        if (!hoseSfx.loopSrc.isPlaying) hoseSfx.StartSfx();
    }

    public void GrabHandle()
    {
        StartHose();
    }

    public void ReleaseHandle()
    {
        StopHose();
    }
    /// <summary>
    /// Used to provide haptic feedback when you damage an enemy
    /// </summary>
    public static void DamageNotification(float damage, Vector3 position, Vector3 normal)
    {
        _accumulatedDamage += damage;
    }

    /// <summary>
    /// Used to provide haptic feedback when you spray goo
    /// </summary>
    public static void SplashHitNotification()
    {
        _accumulatedSplash++;
    }

    public static bool TryGetPolterblaster(Object other, out PolterblastTrigger trigger)
    {
        return triggerDictionary.TryGetValue(other, out trigger);
    }
}
