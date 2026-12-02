// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using Oculus.Haptics;
using TMPro;
using UnityEngine;

[MetaCodeSample("Phanto")]
public class HapticsDemoController : MonoBehaviour
{
    private const string Instructions1 = "握緊手把握把以啟動觸覺回饋。";
    private const string Instructions2 = "* 扣下扳機可增強震動。\n* 左右移動搖桿可調整頻率。\n\n震幅：{0:F2}\n頻率：{1:F2}";

    [SerializeField] private HapticClip loopingClip;

    [SerializeField] private OVRInput.Controller inputController = OVRInput.Controller.RTouch;

    [SerializeField] private Controller hapticController = Controller.Right;

    [SerializeField, Range(0, 5)] private float amplitudeShiftScale = 5.0f;

    [SerializeField] private TextMeshProUGUI text;

    private Transform _transform;

    private HapticClipPlayer _loopingPlayer;

    private bool _isPlaying;

    private void Awake()
    {
        _transform = transform;
        _loopingPlayer = new HapticClipPlayer(loopingClip);
        _loopingPlayer.isLooping = true;
    }

    private void OnEnable()
    {
        text.text = Instructions1;
    }

    private void OnDestroy()
    {
        _loopingPlayer?.Dispose();
    }

    private void Update()
    {
        var trigger = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, inputController);
        var grip = OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, inputController);
        var thumbstick = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, inputController);

        var shouldPlay = grip > 0.01f;

        if (!_isPlaying && shouldPlay)
        {
            _loopingPlayer.Play(hapticController);
            _isPlaying = true;
        }
        else if (_isPlaying && !shouldPlay)
        {
            _loopingPlayer.Stop();
            _isPlaying = false;

            text.text = Instructions1;
        }

        if (!_isPlaying)
        {
            return;
        }

        var amplitude = MathUtils.Remap(0, 1, 1, amplitudeShiftScale, trigger);
        _loopingPlayer.amplitude = amplitude;

        var freqShift = Mathf.Clamp(thumbstick.x, -1, 1);
        _loopingPlayer.frequencyShift = freqShift;

        text.text = string.Format(Instructions2, amplitude, freqShift);
    }
}
