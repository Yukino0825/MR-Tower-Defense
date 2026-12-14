using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(ParticleSystem))]
internal sealed class ProjectileParticleHits : MonoBehaviour
{
    private readonly List<ParticleCollisionEvent> _hits = new();
    private ParticleSystem _particles;

    private void Awake() => _particles = GetComponent<ParticleSystem>();

    private void OnParticleCollision(GameObject other)
    {
        if (!PolterblastTrigger.TryGetPolterblaster(gameObject, out var weapon)) return;
        // The solid hitbox can be a child of the object that owns health.
        var phanto = other.GetComponentInParent<Phanto.Phanto>();
        var phantom = phanto == null ? other.GetComponentInParent<Phantom.PhantomBehaviour>() : null;
        if (phanto == null && phantom == null) return;

        var count = _particles.GetCollisionEvents(other, _hits);
        if (count == 0) return;

        var damageMultiplier = weapon.ProjectileDamageMultiplier;
        if (phanto != null)
            phanto.ApplyParticleHits(gameObject, _hits, count, damageMultiplier, weapon.LogsProjectileHits);
        else
            phantom.ApplyParticleHits(gameObject, _hits, count, damageMultiplier, weapon.LogsProjectileHits);
    }
}
