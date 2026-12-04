// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PhantoUtils.VR
{
    [MetaCodeSample("Phanto")]
    public static class ApplicationUtils
    {
        public static bool IsDesktop()
        {
            return Application.isEditor && !IsOculusLink();
        }

        public static bool IsOculusLink()
        {
            return Application.platform == RuntimePlatform.WindowsEditor && OVRManager.isHmdPresent;
        }

        public static bool IsVR()
        {
            return Application.platform == RuntimePlatform.Android;
        }

        public static bool ReadKeyboardShortcut(KeyCode keyCode, bool down = true)
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;

            var key = keyCode switch
            {
                KeyCode.Alpha0 => Key.Digit0,
                KeyCode.Alpha1 => Key.Digit1,
                KeyCode.Alpha2 => Key.Digit2,
                KeyCode.Escape => Key.Escape,
                KeyCode.Space => Key.Space,
                KeyCode.R => Key.R,
                KeyCode.T => Key.T,
                KeyCode.F1 => Key.F1,
                KeyCode.F2 => Key.F2,
                KeyCode.F3 => Key.F3,
                KeyCode.F4 => Key.F4,
                _ => Key.None
            };
            return key != Key.None && (down ? keyboard[key].wasPressedThisFrame : keyboard[key].isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return down ? Input.GetKeyDown(keyCode) : Input.GetKey(keyCode);
#else
            return false;
#endif
        }
    }
}
