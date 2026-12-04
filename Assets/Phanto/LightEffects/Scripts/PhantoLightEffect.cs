// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Phantom.LightEffects.Scripts
{
    /// <summary>
    ///     LightEffect is a simple script that applies a crossfade
    ///     effect to a mesh renderer on tracking. This is used to apply
    ///     lighting effects on Phanto.
    /// </summary>
    [MetaCodeSample("Phanto")]
    public class PhantoLightEffect : MonoBehaviour
    {
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int TextureRotationId = Shader.PropertyToID("_TextureRotation");
        private static readonly int SourcePosId = Shader.PropertyToID("_SourcePos");

        [SerializeField] private float rotateSpeed;
        private float _prevBlend;

        private readonly List<Transform> _trackedPhantos = new();

        private void Start()
        {
            var t = Timebase(rotateSpeed);
            _prevBlend = CrossFadePerlin(t);
        }

        private void Update()
        {
            var t = Timebase(rotateSpeed);

            var blend = CrossFadePerlin(t);

            Shader.SetGlobalFloat(BlendId, blend);

            // change second texture on the downstroke of the blend function
            if (blend > _prevBlend)
            {
                var rot = Quaternion.Euler(Random.Range(-180.0f, 180.0f), 0, Random.Range(-180.0f, 180.0f));
                var m = Matrix4x4.TRS(Vector3.zero, rot, Vector3.one);
                Shader.SetGlobalMatrix(TextureRotationId, m);
            }

            _prevBlend = blend;

            Vector4 pos = default;
            // The projection shader has a single source. Keep the first active Phanto as its owner.
            foreach (var tracking in _trackedPhantos)
            {
                if (tracking == null || !tracking.gameObject.activeInHierarchy) continue;
                pos = tracking.position;
                pos.w = 1f;
                break;
            }

            Shader.SetGlobalVector(SourcePosId, pos);
        }

        public void Register(Transform tracking)
        {
            if (tracking != null && !_trackedPhantos.Contains(tracking)) _trackedPhantos.Add(tracking);
        }

        public void Unregister(Transform tracking)
        {
            _trackedPhantos.Remove(tracking);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float CrossFadeSin(float t)
        {
            return 0.5f * (Mathf.Sin(t) + 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float CrossFadePerlin(float t)
        {
            return Mathf.PerlinNoise(0.5f, t);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float Timebase(float s)
        {
            return Time.time * s;
        }
    }
}
