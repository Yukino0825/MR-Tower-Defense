// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using Phantom.EctoBlaster.Scripts;
using UnityEngine;

/// <summary>
/// This class represents an arc line, to highlight the placement of the blaster
/// </summary>
[MetaCodeSample("Phanto")]
[RequireComponent(typeof(LineRenderer))]
[RequireComponent(typeof(EctoBlasterSpawner))]
public class EctoBlasterTrajectoryLine : MonoBehaviour
{
    [Tooltip("Number of points to represent the arc")]
    [SerializeField]
    private int positionCount = 10;

    [Tooltip("Arc height at center")]
    [SerializeField]
    private float arcHeight = .2f;

    [Tooltip("Animation curve to control the arc width along the line")]
    [SerializeField]
    private AnimationCurve arcCurve;

    // Private members
    private LineRenderer _lineRenderer;
    private EctoBlasterSpawner _blasterSpawner;
    private MaterialPropertyBlock _previewProperties;
    private static readonly int ValidPlacement = Shader.PropertyToID("_ValidPlacement");

    private void Awake()
    {
        _lineRenderer = GetComponent<LineRenderer>();
        _lineRenderer.enabled = false;
        _blasterSpawner = GetComponent<EctoBlasterSpawner>();
        _lineRenderer.positionCount = positionCount;
        _lineRenderer.widthCurve = arcCurve;
        _blasterSpawner.onBlasterPreview.AddListener(OnNewBlasterHit);
    }

    private void OnDestroy()
    {
        _blasterSpawner.onBlasterPreview.RemoveListener(OnNewBlasterHit);
    }

    public void Show(bool visible = true)
    {
        if (_lineRenderer != null && _lineRenderer.enabled != visible)
            _lineRenderer.enabled = visible;
    }

    public void Hide()
    {
        Show(false);
    }

    private void OnNewBlasterHit(RaycastHit hit)
    {
        DrawArc(hit.point, hit.normal, true);
    }

    internal void DrawArc(Vector3 end, Vector3 normal, bool valid)
    {
        var start = transform.position;
        for (var i = 0; i < positionCount; i++)
        {
            var t = (float)i / Mathf.Max(1, positionCount - 1);
            var position = SampleParabola(start, end, arcHeight, t, normal);
            _lineRenderer.SetPosition(i, position);
        }

        _previewProperties ??= new MaterialPropertyBlock();
        _previewProperties.SetFloat(ValidPlacement, valid ? 1f : 0f);
        _lineRenderer.SetPropertyBlock(_previewProperties);
        Show();
    }

    /// <summary>
    /// Sample points along the arc
    /// </summary>
    /// <param name="start">Start position (controller)</param>
    /// <param name="end">End position (blaster)</param>
    /// <param name="height">Arc height</param>
    /// <param name="t">Position along the arc</param>
    /// <param name="outDirection">Up direction</param>
    /// <returns></returns>
    private Vector3 SampleParabola(Vector3 start, Vector3 end, float height, float t, Vector3 outDirection)
    {
        float parabolicT = t * 2 - 1;
        Vector3 travelDirection = end - start;
        Vector3 up = outDirection;
        Vector3 result = start + t * travelDirection;
        result += ((-parabolicT * parabolicT + 1) * height) * up.normalized;
        return result;
    }
}
