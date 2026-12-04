// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using Meta.XR.EnvironmentDepth;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PhantoUtils.VR
{
    [MetaCodeSample("Phanto")]
    [SingletonMonoBehaviour.InstantiationSettings(dontDestroyOnLoad = true)]
    // The SDK's OVRManager runs at -100. Reject duplicate rigs before its Awake can run.
    [DefaultExecutionOrder(-110)]
    public sealed class CameraRig : SingletonMonoBehaviour<CameraRig>
    {
        [SerializeField] private OVRCameraRig cameraRig;

        [SerializeField] private InteractionRig interactionRig;

        public OVRCameraRig OVRCameraRig => cameraRig;
        public Transform CenterEyeAnchor => cameraRig.centerEyeAnchor;
        public Transform LeftHandAnchor => cameraRig.leftHandAnchor;
        public Transform RightHandAnchor => cameraRig.rightHandAnchor;
        public Transform LeftControllerAnchor => cameraRig.leftControllerAnchor;
        public Transform RightControllerAnchor => cameraRig.rightControllerAnchor;

        public InteractionRig InteractionRig => interactionRig;

        protected override void Awake()
        {
            base.Awake();
            if (!gameObject.activeSelf) return;
            FindDependencies();

            if (cameraRig == null)
            {
                Debug.LogError($"{nameof(CameraRig)}: could not find a reference to OVRCameraRig.");
                Destroy(this);
                return;
            }

            SceneManager.sceneLoaded += LogSceneRigState;
        }

        protected override void RemoveDuplicate()
        {
            // Prevent the duplicate rig's children from subscribing to XR render and permission events.
            Debug.Log($"[XR Rig] Disabling duplicate rig in {gameObject.scene.name} (id={GetEntityId()}).", this);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        protected override void OnDestroy()
        {
            SceneManager.sceneLoaded -= LogSceneRigState;
            base.OnDestroy();
        }

        private void LogSceneRigState(Scene scene, LoadSceneMode mode)
        {
            var depthManagers = FindObjectsByType<EnvironmentDepthManager>(FindObjectsInactive.Exclude);
            var enabledDepthManagers = 0;
            foreach (var manager in depthManagers)
            {
                if (!manager.isActiveAndEnabled) continue;
                enabledDepthManagers++;
                Debug.Log($"[XR Rig] Depth manager id={manager.GetEntityId()}, owner={manager.gameObject.scene.name}/{manager.name}.", manager);
            }
            var message = $"[XR Rig] scene={scene.name}, rig={GetEntityId()}, " +
                          $"depthActive={enabledDepthManagers}, OVRManager={FindObjectsByType<OVRManager>().Length}, " +
                          $"OVRCameraRig={FindObjectsByType<OVRCameraRig>().Length}, MRUK={FindObjectsByType<MRUK>().Length}.";
            if (enabledDepthManagers > 1) Debug.LogWarning(message, this);
            else Debug.Log(message, this);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            FindDependencies();
        }
#endif

        private void FindDependencies()
        {
            if (cameraRig == null)
            {
                cameraRig = GetComponentInChildren<OVRCameraRig>();
            }

            if (interactionRig == null)
            {
                interactionRig = GetComponent<InteractionRig>();
            }
        }
    }
}
