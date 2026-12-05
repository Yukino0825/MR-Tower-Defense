// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Meta.XR.MRUtilityKit;
using OVRSimpleJSON;
using PhantoUtils;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace Phantom.Environment.Scripts
{
    // This class loads scene data from either Scene API or a JSON file.
    [MetaCodeSample("Phanto")]
    public class SceneDataLoader : MonoBehaviour
    {
        public enum SceneDataSource
        {
            SceneApi,
            StaticMeshDataPrefab,
            StaticMeshDataJson
        }

        // A reference to the MRUK prefab.
        [SerializeField] private MRUK MRUKPrefab;

        // The root transform of the MRUK.
        [SerializeField] private Transform sceneRoot;

        [SerializeField] private AnchorPrefabSpawner anchorPrefavSpawner;

        [SerializeField] private SceneDataLoaderSettings settings;

        [SerializeField] private bool loadAllRooms = false;

        // UnityEvent fired when scene data is loaded.
        public UnityEvent<Transform> SceneDataLoaded = new();

        // UnityEvent fired when scene data is not available.
        public UnityEvent NoSceneModelAvailable = new();

        // UnityEvent fired when a new scene model is available.
        public UnityEvent NewSceneModelAvailable = new();

        private MRUK _mruk;
        private Transform _staticMesh;
        private bool _loading;
        private bool _roomDataPublished;
        private bool _spaceSetupInProgress;
        private bool _applicationPaused;
        private static int _spaceSetupRequestCount;

        public bool TryGetLoadedSceneRoot(out Transform root)
        {
            root = sceneRoot;
            return root != null && _roomDataPublished && _mruk != null &&
                   _mruk.Rooms.Any(HasUsableRoom);
        }

        internal static bool HasUsableRoom(MRUKRoom room) =>
            room != null && room.CeilingAnchors.Count > 0 && room.FloorAnchors.Count > 0 &&
            room.WallAnchors.Count >= 3 && room.FloorAnchors[0].PlaneBoundary2D is { Count: >= 3 };

        private void Awake()
        {
            Assert.IsNotNull(MRUKPrefab, $"{nameof(MRUKPrefab)} cannot be null.");
            Assert.IsNotNull(sceneRoot, $"{nameof(sceneRoot)} cannot be null.");
        }

        private IEnumerator Start()
        {
            yield return null;
            LoadMeshes();
        }

        private void OnDestroy()
        {
            if (_mruk != null)
            {
                _mruk.SceneLoadedEvent.RemoveListener(OnSceneAPIDataLoaded);
                _mruk.RoomCreatedEvent.RemoveListener(OnRoomCreated);
            }

            if (anchorPrefavSpawner != null)
                anchorPrefavSpawner.onPrefabSpawned.RemoveListener(OnRoomPrefabSpawned);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (sceneRoot == null) sceneRoot = transform;
        }
#endif
        /// <summary>
        /// Loads the scene model from the headset or the provided JSON data.
        public void LoadMeshes()
        {
            if (settings.LoadSceneOnStart && !_loading && !_roomDataPublished && !_spaceSetupInProgress)
            {
                _loading = true;
                Debug.Log($"{Application.productName}: Loading scene.");
                StartCoroutine(LoadSceneAPIData());
            }
        }

        /// <summary>
        /// Load the scene model from the headset
        /// </summary>
        private IEnumerator LoadSceneAPIData()
        {
            Debug.Log($"{Application.productName}: Loading scene model.");

            if (_mruk == null)
            {
                // Scene Manager from previous scene.
                var existingManager = FindFirstObjectByType<MRUK>();

                if (existingManager != null) DestroyImmediate(existingManager.gameObject);

                _mruk = Instantiate(MRUKPrefab, transform);
                anchorPrefavSpawner = _mruk.GetComponent<AnchorPrefabSpawner>();
                Assert.IsNotNull(anchorPrefavSpawner, $"{nameof(anchorPrefavSpawner)} cannot be null.");
                anchorPrefavSpawner.SpawnOnStart =
                    loadAllRooms ? MRUK.RoomFilter.AllRooms : MRUK.RoomFilter.CurrentRoomOnly;
            }

            anchorPrefavSpawner.onPrefabSpawned.RemoveListener(OnRoomPrefabSpawned);
            anchorPrefavSpawner.onPrefabSpawned.AddListener(OnRoomPrefabSpawned);
            _mruk.RoomCreatedEvent.RemoveListener(OnRoomCreated);
            _mruk.RoomCreatedEvent.AddListener(OnRoomCreated);
            _mruk.SceneLoadedEvent.RemoveListener(OnSceneAPIDataLoaded);
            _mruk.SceneLoadedEvent.AddListener(OnSceneAPIDataLoaded);
            Debug.Log($"[SceneDataLoader] {gameObject.scene.name}: subscribed to MRUK.SceneLoadedEvent.", this);
            System.Threading.Tasks.Task<MRUK.LoadDeviceResult> roomLoad;
            switch (settings.SceneDataSource)
            {
                // Scene API data.
                case SceneDataSource.SceneApi:
                    _mruk.SceneSettings.DataSource = MRUK.SceneDataSource.DeviceWithJsonFallback;
                    _mruk.SceneSettings.LoadSceneOnStartup = false;
                    roomLoad = _mruk.LoadSceneFromDevice(requestSceneCaptureIfNoDataFound: false);
                    break;
                // Static mesh data.
                case SceneDataSource.StaticMeshDataPrefab:
                    _mruk.SceneSettings.DataSource = MRUK.SceneDataSource.Prefab;
                    roomLoad = _mruk.LoadSceneFromPrefab(_mruk.SceneSettings.RoomPrefabs[0]);
                    // LoadStaticMesh(settings.SceneJson);
                    break;
                case SceneDataSource.StaticMeshDataJson:
                    _mruk.SceneSettings.DataSource = MRUK.SceneDataSource.Json;
                    roomLoad = _mruk.LoadSceneFromJsonString(_mruk.SceneSettings.SceneJsons[0].ToString());
                    // LoadStaticMesh(settings.SceneJson);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            yield return new WaitUntil(() => roomLoad.IsCompleted);
            _loading = false;
            if (roomLoad.IsFaulted) Debug.LogException(roomLoad.Exception, this);
            var status = roomLoad.IsCanceled ? "cancelled" : roomLoad.IsFaulted ? "faulted" : roomLoad.Result.ToString();
            Debug.Log($"[RoomSetup] {gameObject.scene.name}: MRUK load={status}; rooms={_mruk.Rooms.Count}.", this);
            if (!roomLoad.IsCanceled && !roomLoad.IsFaulted &&
                roomLoad.Result == MRUK.LoadDeviceResult.Success && _mruk.Rooms.Any(HasUsableRoom))
            {
                OnSceneAPIDataLoaded();
            }
            else if (!_roomDataPublished)
            {
                Debug.LogWarning($"[SceneDataLoader] {gameObject.scene.name}: room load did not produce a room.", this);
                NoSceneModelAvailable?.Invoke();
            }
        }

        private void OnRoomCreated(MRUKRoom room)
        {
            room.transform.SetParent(sceneRoot, true);
        }

        private void OnRoomPrefabSpawned()
        {
            StartCoroutine(WaitForPrefabSpawned());
        }

        public IEnumerator WaitForPrefabSpawned()
        {
            this.gameObject.SetLayerRecursively(LayerMask.NameToLayer("GlobalMesh"));
            this.gameObject.SetTagRecursively("GlobalMesh");
            yield return null;
        }



        /// <summary>
        /// Rescan the scene to update the list of available meshes.
        /// </summary>
        public void Rescan()
        {
            _ = RequestRoomScan(nameof(Rescan));
        }

        public async Task<bool> RequestRoomScan(string source)
        {
            if (_loading || _spaceSetupInProgress)
            {
                Debug.LogWarning($"[RoomSetup] {source}: request ignored; loading={_loading}, capture={_spaceSetupInProgress}.", this);
                return false;
            }

            _spaceSetupInProgress = true;
            var request = ++_spaceSetupRequestCount;
            var loadedRooms = _mruk != null
                ? new HashSet<Guid>(_mruk.Rooms.Select(room => room.Anchor.Uuid))
                : new HashSet<Guid>();
            var savedRooms = new List<OVRAnchor>();
            Debug.Log($"[RoomSetup] #{request} source={source}; requested at {Time.realtimeSinceStartup:F2}s.", this);
            try
            {
                var completed = await OVRScene.RequestSpaceSetup();
                if (this == null) return false;
                Debug.Log($"[RoomSetup] #{request}: SDK completed={completed}. Its bool does not distinguish save from cancellation.", this);
                if (!completed) return false;

                while (this != null && _applicationPaused) await Task.Yield();
                if (this == null) return false;
                var result = await OVRAnchor.FetchAnchorsAsync(savedRooms, new OVRAnchor.FetchOptions
                {
                    SingleComponentType = typeof(OVRRoomLayout)
                });
                if (this == null) return false;
                var usableLayouts = savedRooms.Where(room => room.TryGetComponent<OVRRoomLayout>(out var layout) &&
                    layout.TryGetRoomLayout(out var ceiling, out var floor, out var walls) &&
                    ceiling != Guid.Empty && floor != Guid.Empty && walls is { Length: >= 3 })
                    .Select(room => room.Uuid).ToArray();
                var differentRoomIds = result.Success && !loadedRooms.SetEquals(usableLayouts);
                Debug.Log($"[RoomSetup] #{request}: saved layout lookup={result.Status}; " +
                          $"count={savedRooms.Count}, usable={usableLayouts.Length}; " +
                          $"roomIdsChanged={differentRoomIds}; ids={string.Join(", ", usableLayouts)}.", this);
                return result.Success && usableLayouts.Length > 0;
            }
            catch (Exception error)
            {
                Debug.LogError($"[RoomSetup] #{request}: capture or saved layout lookup failed.", this);
                Debug.LogException(error, this);
                return false;
            }
            finally
            {
                foreach (var savedRoom in savedRooms) savedRoom.Dispose();
                _spaceSetupInProgress = false;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            _applicationPaused = paused;
            if (_spaceSetupInProgress)
                Debug.Log($"[RoomSetup] application {(paused ? "paused" : "resumed")} during Space Setup.", this);
        }

        /// <summary>
        ///     Shift static mesh so it's centered around the origin and floors match.
        /// </summary>
        /// <param name="root"></param>
        private void AlignStaticMesh(Transform root)
        {
            // FIXME: find the room the user is closest to and center that room around user.

            var meshFilters = root.GetComponentsInChildren<MeshFilter>();

            MeshFilter globalMesh = null;

            if (meshFilters.Length == 1)
                globalMesh = meshFilters[0];
            else
                foreach (var mf in meshFilters)
                {
                    if (mf.TryGetComponent<MRUKAnchor>(out var semanticClassification)
                        && semanticClassification.Contains(MRUKAnchor.SceneLabels.GLOBAL_MESH.ToString()))
                    {
                        globalMesh = mf;
                        break;
                    }
                }

            if (globalMesh == null)
            {
                return;
            }

            var bounds = globalMesh.mesh.bounds;
            var meshTransform = globalMesh.transform;

            var worldMin = meshTransform.TransformPoint(bounds.min);
            var worldCenter = meshTransform.TransformPoint(bounds.center);
            worldCenter.y = worldMin.y;

            root.position -= worldCenter;
        }

        private void OnSceneAPIDataLoaded()
        {
            if (_roomDataPublished || !_mruk.Rooms.Any(HasUsableRoom)) return;
            _roomDataPublished = true;
            Debug.Log($"[RoomSetup] {gameObject.scene.name}: floor and boundaries ready for " +
                      $"{string.Join(", ", _mruk.Rooms.Where(HasUsableRoom).Select(room => room.Anchor.Uuid))}.", this);
            Debug.Log($"[SceneDataLoader] {gameObject.scene.name}: publishing SceneDataLoaded, rooms={_mruk.Rooms.Count}.", this);
            SceneDataLoaded?.Invoke(sceneRoot);
            NewSceneModelAvailable?.Invoke();
        }

        /// <summary>
        ///     Brittle method for finding the global mesh in a prefab that contains multiple static meshes.
        /// </summary>
        /// <param name="root"></param>
        /// <returns></returns>
        private static MeshFilter FindGlobalMeshFilter(Transform root)
        {
            var meshFilters = root.GetComponentsInChildren<MeshFilter>();

            if (meshFilters.Length == 1) return meshFilters[0];

            foreach (var mf in meshFilters)
            {
                var tf = mf.transform;
                while (tf != root)
                {
                    if (tf.name.Contains("GlobalMesh", StringComparison.InvariantCultureIgnoreCase)) return mf;
                    tf = tf.parent;
                }
            }

            return null;
        }

        public static void AddAnchorReferenceCount(MRUKAnchor anchor)
        {
            var anchorReferenceCountDictionary = typeof(MRUKAnchor).GetField("AnchorReferenceCountDictionary",
                BindingFlags.NonPublic | BindingFlags.Static);

            if (anchorReferenceCountDictionary != null)
            {
                var refCountStaticField = anchorReferenceCountDictionary.GetValue(null);

                if (refCountStaticField is Dictionary<OVRSpace, int> refCountDictionary)
                {
                    // refCountDictionary[anchor.Space] = 1;

                    anchorReferenceCountDictionary.SetValue(null, refCountDictionary);
                }
            }
        }

        // Get Scene Mesh prefab override from AnchorPrefavSpawner
        public GameObject GetSceneMeshPrefab()
        {
            var meshes = anchorPrefavSpawner.PrefabsToSpawn.Select((group => group))
                .Where(group => group.Labels == MRUKAnchor.SceneLabels.GLOBAL_MESH).ToList();
            if (meshes.Count == 0)
                return null;

            return meshes.First().Prefabs.FirstOrDefault();
        }
    }
}
