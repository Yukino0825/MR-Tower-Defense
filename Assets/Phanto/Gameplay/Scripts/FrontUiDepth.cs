using UnityEngine;

/// <summary>Shared horizontal depth for player-facing panels.</summary>
internal static class FrontUiDepth
{
    internal const float Metres = 1.5f;

    // A view-aligned plane at D intersects the horizontal viewing ray at D / cos(pitch).
    // Limit the correction when the headset is nearly vertical to keep the plane usable.
    private static float HorizontalViewFactor(float verticalForward) =>
        Mathf.Sqrt(Mathf.Max(0.0625f, 1f - verticalForward * verticalForward));

    internal static float CameraPlaneDistance(float verticalForward) =>
        Metres * HorizontalViewFactor(verticalForward);

    internal static float UprightCardDistance(float verticalForward) =>
        Metres / HorizontalViewFactor(verticalForward);

    internal static void PlaceHeadChild(Transform panel, float originalDepth, float originalScale,
        float originalHeight = 0f)
    {
        var head = panel.parent;
        var depth = CameraPlaneDistance(head != null ? head.forward.y : 0f);
        var scale = depth / originalDepth;
        var position = new Vector3(0f, originalHeight * scale, depth);
        var localScale = Vector3.one * (originalScale * scale);
        if (!panel.localPosition.Equals(position)) panel.localPosition = position;
        if (!panel.localScale.Equals(localScale)) panel.localScale = localScale;
    }
}
