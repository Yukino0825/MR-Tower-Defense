// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Meta.XR.MRUtilityKit;
using PhantoUtils;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.Events;

namespace Phantom.Environment.Scripts
{
    /// <summary>
    /// Post processes scene data after scene loading.
    /// </summary>
    [MetaCodeSample("Phanto")]
    public class PhantoScenePostProcessor : MonoBehaviour
    {
        // Items in the room probably large enough for phantoms to hop on
        private static readonly string[] WalkableFurniture =
        {
            MRUKAnchor.SceneLabels.TABLE.ToString(), MRUKAnchor.SceneLabels.COUCH.ToString(),
            MRUKAnchor.SceneLabels.OTHER.ToString(), MRUKAnchor.SceneLabels.STORAGE.ToString(),
            MRUKAnchor.SceneLabels.BED.ToString(),
        };

        // Items in the room that phantoms shouldn't hop on
        private static readonly string[] RangedTargets =
        {
            MRUKAnchor.SceneLabels.SCREEN.ToString(),
            MRUKAnchor.SceneLabels.LAMP.ToString(),
            MRUKAnchor.SceneLabels.PLANT.ToString(),
        };

        // Items in the room that phantoms can spit goo at
        private static readonly string[] WallMountedTargets =
        {
            MRUKAnchor.SceneLabels.WALL_ART.ToString(),
            MRUKAnchor.SceneLabels.WINDOW_FRAME.ToString(),
            MRUKAnchor.SceneLabels.DOOR_FRAME.ToString(),
        };

        [SerializeField] private NavMeshGenerator navMeshGeneratorPrefab;
        [SerializeField] private FurnitureNavMeshGenerator furnitureNavMeshGeneratorPrefab;
        [SerializeField] private RangedFurnitureTarget rangedFurnitureTargetPrefab;

        [SerializeField] private UnityEvent<Transform> SceneDataProcessed = new();

        [Tooltip("Remove scene mesh and replace with SceneMesher generated geometry.")]
        [SerializeField]
        private bool forceSceneMesher = false;

        [SerializeField] private bool hideSceneMesh;
        [SerializeField] private bool generateNavMesh = true;

        private readonly List<MRUKAnchor> _semanticClassifications =
            new List<MRUKAnchor>();

        private bool _sceneReady;
        private bool _processingCancelled;
        private Coroutine _processingRoutine;
        internal bool ProcessingFailed { get; private set; }
        internal bool ProcessingComplete { get; private set; }

        private void OnEnable()
        {
            if (gameObject.scene.name != "GameScene")
                SceneBoundsChecker.WorldAligned += OnWorldAligned;
        }

        private void OnDisable()
        {
            SceneBoundsChecker.WorldAligned -= OnWorldAligned;
            CancelProcessing();
        }

        public void PostProcessScene(Transform sceneRoot)
        {
            if (_processingCancelled || ProcessingFailed || ProcessingComplete || _processingRoutine != null) return;
            _processingRoutine = StartCoroutine(RunPostProcessing(sceneRoot));
        }

        internal void CancelProcessing()
        {
            _processingCancelled = true;
            if (_processingRoutine != null) StopCoroutine(_processingRoutine);
            _processingRoutine = null;
        }

        private IEnumerator RunPostProcessing(Transform sceneRoot)
        {
            // Defer one frame so the routine is registered before publishing success or failure.
            yield return null;
            var work = PostProcessInternal(sceneRoot);
            while (true)
            {
                object instruction;
                try
                {
                    if (!work.MoveNext())
                    {
                        ProcessingComplete = true;
                        Debug.Log("[RoomNavigation] Scene processing complete.", this);
                        break;
                    }
                    instruction = work.Current;
                }
                catch (Exception error)
                {
                    ProcessingFailed = true;
                    Debug.LogError("[RoomNavigation] Scene processing failed.", this);
                    Debug.LogException(error, this);
                    break;
                }
                yield return instruction;
            }
            _processingRoutine = null;
        }

        private IEnumerator PostProcessInternal(Transform sceneRoot)
        {
            Bounds GetMeshBounds(Transform meshFilterTransform, List<Vector3> vertices)
            {
                Bounds sceneMeshBounds = default;

                for (var i = 0; i < vertices.Count; i++)
                {
                    var worldPos = meshFilterTransform.TransformPoint(vertices[i]);

                    if (i == 0)
                    {
                        sceneMeshBounds = new Bounds(worldPos, Vector3.zero);
                        continue;
                    }

                    sceneMeshBounds.Encapsulate(worldPos);
                }

                return sceneMeshBounds;
            }

            // A persistent XR rig can replay its previous WorldAligned event
            // while the new scene enables. Require this load's actual room root.
            var forGameScene = gameObject.scene.name == "GameScene";
            do
            {
                yield return null;
            } while (forGameScene ? !SceneBoundsChecker.IsWorldAlignedFor(sceneRoot) : !_sceneReady);

            if (forGameScene) GameSceneLoading.Mark(gameObject.scene, "MRWorldAligned");
            var rooms = sceneRoot.GetComponentsInChildren<MRUKRoom>(true)
                .Where(SceneDataLoader.HasUsableRoom).ToArray();

            if (rooms.Length == 0)
                throw new InvalidOperationException("No usable MRUK room to post-process.");

            var vertices = new List<Vector3>();
            // Process each room, generate navmesh, modify scene mesh etc.
            foreach (var room in rooms)
            {
                var meshStarted = Time.realtimeSinceStartupAsDouble;
                Debug.Log($"Post-processing scene: {room.name}");

                List<MRUKAnchor> sceneMeshes = new();
                List<MRUKAnchor> walkableFurniture = new();
                List<MRUKAnchor> targetableFurniture = new();

                Bounds sceneMeshBounds = default;

                room.GetComponentsInChildren(true, _semanticClassifications);

                var sceneMeshAnchor = room.GlobalMeshAnchor;
                if (sceneMeshAnchor != null)
                {
                    var mesh = sceneMeshAnchor.GlobalMesh;
                    var meshFilter = sceneMeshAnchor.GetComponentInChildren<MeshFilter>();
                    var meshCollider = sceneMeshAnchor.GetComponentInChildren<MeshCollider>();
                    if (mesh != null && mesh.vertexCount > 0 && meshFilter != null && meshCollider != null)
                    {
                        if (meshFilter.sharedMesh != mesh) meshFilter.sharedMesh = mesh;
                        meshCollider.sharedMesh = mesh;
                        mesh.GetVertices(vertices);
                        sceneMeshBounds = GetMeshBounds(meshCollider.transform, vertices);
                        sceneMeshes.Add(sceneMeshAnchor);
                        Debug.Log($"[RoomSetup] {room.Anchor.Uuid}: GlobalMesh collider updated, vertices={mesh.vertexCount}.", room);
                    }
                    else
                    {
                        if (meshCollider != null) meshCollider.enabled = false;
                        Debug.LogWarning($"[RoomNavigation] Room {room.name} has no usable GlobalMesh. Building the room mesh from anchors.", room);
                    }
                }

                // Wait a frame to scene mesh to process
                yield return null;

                // All the scene objects we care about should have a semantic classification, regardless of type
                foreach (var semanticObject in _semanticClassifications)
                {
                    if (semanticObject.Label.ContainsAny(WalkableFurniture))
                    {
                        // Need to make sure floor is set up before furniture is set up.
                        walkableFurniture.Add(semanticObject);
                    }
                    else if (semanticObject.ContainsAny(RangedTargets) ||
                             semanticObject.ContainsAny(WallMountedTargets))
                    {
                        targetableFurniture.Add(semanticObject);
                    }
                }

                if (forceSceneMesher)
                {
                    // Destroy the instantiated scene meshes so we can replace them with SceneMesher objects.
                    for (var i = 0; i < sceneMeshes.Count; i++)
                    {
                        sceneMeshes[i].gameObject.SetActive(false);
                        Destroy(sceneMeshes[i].gameObject);
                    }

                    sceneMeshes.Clear();
                }

                if (sceneMeshes.Count == 0)
                {
                    // have to wait until the floor's boundary is loaded for meshing to work.
                    while (room.FloorAnchor.PlaneBoundary2D.Count == 0)
                    {
                        yield return null;
                    }

                    var semanticClassification = CreateFallbackSceneMesh(room);
                    if (semanticClassification != null)
                    {
                        sceneMeshes.Add(semanticClassification);

                        if (semanticClassification.TryGetComponent<MeshFilter>(out var meshFilter))
                        {
                            meshFilter.sharedMesh.GetVertices(vertices);

                            sceneMeshBounds = GetMeshBounds(meshFilter.transform, vertices);
                        }
                    }

                    // give the new mesh colliders time to bake
                    yield return new WaitForFixedUpdate();
                }

                if (hideSceneMesh && sceneMeshes.Count > 0)
                {
                    Debug.Log("Disabling scene mesh.");
                    foreach (var sceneMesh in sceneMeshes) sceneMesh.gameObject.SetActive(false);
                }

                if (generateNavMesh)
                {
                    Transform meshTransform;
                    var furnitureInScene = false;
                    if (sceneMeshes.Count == 0)
                    {
                        Debug.LogWarning("No scene mesh found in scene.");
                        meshTransform = room.FloorAnchor.transform;
                    }
                    else
                    {
                        furnitureInScene = walkableFurniture.Count > 0;
                        meshTransform = sceneMeshes[0].transform;
                    }

                    Physics.SyncTransforms();
                    if (forGameScene)
                        GameSceneLoading.Mark(gameObject.scene, $"GlobalMeshReady[{room.GetEntityId()}]", meshStarted);
                    var navStarted = Time.realtimeSinceStartupAsDouble;
                    PrepareNavmesh(meshTransform, room, sceneMeshBounds, furnitureInScene);

                    foreach (var furniture in walkableFurniture)
                    {
                        Debug.Log($"Preparing furniture for: {string.Join(",", furniture.Label)}");
                        if (!PrepareFurniture(furniture))
                        {
                            // no navmesh was generated for this piece of furniture.
                            // mark it as targetable instead of walkable.
                            // Debug.Log("Marked as targetable");
                            targetableFurniture.Add(furniture);
                        }
                        else
                        {
                            // Debug.Log("Marked as walkable");
                        }
                    }

                    foreach (var furniture in targetableFurniture)
                    {
                        PrepareTargetableFurniture(furniture, room);
                    }
                    if (forGameScene)
                        GameSceneLoading.Mark(gameObject.scene, $"NavMeshBuilt[{room.GetEntityId()}]", navStarted);
                }
            }

            // At this point all furniture is set up and we can validate reachability.
            // Step this enumerator here so validation failures are reported by RunPostProcessing.
            var validationStarted = Time.realtimeSinceStartupAsDouble;
            var validation = NavMeshBookKeeper.ValidateRooms(rooms);
            while (validation.MoveNext()) yield return validation.Current;
            if (forGameScene) GameSceneLoading.Mark(gameObject.scene, "NavMeshValidated", validationStarted);

            SceneDataProcessed?.Invoke(sceneRoot);
        }

        private MRUKAnchor CreateFallbackSceneMesh(MRUKRoom MRUKRoom)
        {
            var sceneDataLoader = GetComponent<SceneDataLoader>();

            // get the SceneMesh prefab from the MRUK;
            var sceneMeshPrefab = sceneDataLoader.GetSceneMeshPrefab();

            if (sceneMeshPrefab == null)
            {
                Debug.LogError("No global mesh prefab override found");
                return null;
            }

            var fallbackInstance = Instantiate(sceneMeshPrefab);
            var go = SceneMesher.CreateMesh(MRUKRoom, fallbackInstance, 0.01f, true);

            if (go.TryGetComponent<MRUKAnchor>(out var anchor))
            {
                // set the anchor handle id.
                JsonSceneBuilder.SetUuid(anchor, Guid.NewGuid(), JsonSceneBuilder.NextHandle);

                SceneDataLoader.AddAnchorReferenceCount(anchor);
            }

            go.transform.SetParent(MRUKRoom.transform);

            return go.GetComponent<MRUKAnchor>();
        }

        private void PrepareTargetableFurniture(MRUKAnchor classification, MRUKRoom room)
        {
            PhantomTarget targetable;

            if (!classification.TryGetComponent(out targetable))
            {
                targetable = Instantiate(rangedFurnitureTargetPrefab, classification.transform);
            }

            targetable.Initialize(classification, room);
        }

        private bool PrepareFurniture(MRUKAnchor classification)
        {
            var furnitureNavmesh = Instantiate(furnitureNavMeshGeneratorPrefab, classification.transform);
            if (!furnitureNavmesh.Initialize(classification))
            {
                furnitureNavmesh.Destruct();
                return false;
            }

            return true;
        }

        private void PrepareNavmesh(Transform meshTransform, MRUKRoom room, Bounds meshBounds,
            bool furnitureInScene)
        {
            var navmeshGenerator = Instantiate(navMeshGeneratorPrefab, meshTransform);
            navmeshGenerator.Initialize(room, meshBounds, furnitureInScene);
        }

        private void OnWorldAligned()
        {
            _sceneReady = true;
        }


    }
}
