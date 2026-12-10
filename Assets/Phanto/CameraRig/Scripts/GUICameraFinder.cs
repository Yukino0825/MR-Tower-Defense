// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using UnityEngine;

/// <summary>
/// Finds the camera rig from the scene
/// </summary>
[MetaCodeSample("Phanto")]
[RequireComponent(typeof(Canvas))]
public class GUICameraFinder : MonoBehaviour
{
    private Canvas _canvas;

    private void Start()
    {
        var cameraRig = FindFirstObjectByType<OVRCameraRig>();
        if (cameraRig)
        {
            _canvas = GetComponent<Canvas>();
            _canvas.worldCamera = cameraRig.centerEyeAnchor.GetComponent<Camera>();
            if (gameObject.scene.name != "GameScene")
            {
                _canvas.planeDistance = 0.5f;
                enabled = false;
                return;
            }
            UpdateGamePlane();
        }
        else
        {
            Debug.LogError("No OVRCameraRig found in your scene.");
        }
    }

    private void LateUpdate() => UpdateGamePlane();

    private void UpdateGamePlane()
    {
        if (_canvas != null && _canvas.renderMode == RenderMode.ScreenSpaceCamera && _canvas.worldCamera != null)
            _canvas.planeDistance = FrontUiDepth.CameraPlaneDistance(_canvas.worldCamera.transform.forward.y);
    }
}
