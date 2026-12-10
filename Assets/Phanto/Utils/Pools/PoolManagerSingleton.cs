// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using PhantoUtils;
using UnityEngine;
using UnityEngine.Assertions;

namespace Phanto
{
    [MetaCodeSample("Phanto")]
    [RequireComponent(typeof(PoolManagerComponent))]
    [SingletonMonoBehaviour.InstantiationSettings(dontDestroyOnLoad = false)]
    public class PoolManagerSingleton : SingletonMonoBehaviour<PoolManagerSingleton>
    {
        [Tooltip("The list of possible goo  prefabs.")]
        [SerializeField] private GameObject[] gooPrefabs;

        [SerializeField, Tooltip("Allow legacy surface goo deposits in the formal GameScene.")]
        private bool enableSceneGooInDefense;

        public bool SceneGooEnabled => gameObject.scene.name != "GameScene" || enableSceneGooInDefense;

        private PoolManagerComponent poolManagerComponent;
        public PoolManager<GameObject, Pool<GameObject>> poolManager => poolManagerComponent.poolManager;

        protected override void Awake()
        {
            poolManagerComponent = GetComponent<PoolManagerComponent>();

            Assert.IsNotNull(poolManagerComponent);

            base.Awake();
        }

        /*
         * Create is a drop-in replacement for Instantiate that uses a pool if available.
         * Note that it is not named Instantiate so that it is easy to find & replace Instantiate
         *  calls with Create calls when switching to using Pools.
         */
        public GameObject Create(GameObject primitive,
            Vector3 position,
            Quaternion rotation,
            Transform parent = null)
        {
            return poolManagerComponent.Create(primitive,
                position,
                rotation,
                parent);
        }

        public GameObject Create(GameObject primitive,
            Transform parent = null,
            bool instantiateInWorldSpace = false)
        {
            return poolManagerComponent.Create(primitive,
                parent,
                instantiateInWorldSpace);
        }

        public T Create<T>(T primitive,
            Vector3 position,
            Quaternion rotation,
            Transform parent = null) where T : Component
        {
            return poolManagerComponent.Create(primitive,
                position,
                rotation,
                parent);
        }

        public T Create<T>(T primitive,
            Transform parent = null,
            bool instantiateInWorldSpace = false) where T : Component
        {
            return poolManagerComponent.Create(primitive,
                parent,
                instantiateInWorldSpace);
        }

        /*
         * Discard is a drop-in replacement for Destroy that releases into a pool if available.
         * Note that it is not named Destroy so that it is easy to find & replace Destroy
         *  calls with Discard calls when switching to using Pools.
         */
        public void Discard(GameObject go)
        {
            poolManagerComponent.Discard(go);
        }

        public GameObject StartGoo(Vector3 pos, Quaternion rot)
        {
            if (!SceneGooEnabled) return null;
            var index = Random.Range(0, gooPrefabs.Length);
            return Create(gooPrefabs[index], pos, rot);
        }

        public void StartGoo(GameObject prefab, Vector3 pos, Quaternion rot)
        {
            if (SceneGooEnabled) Create(prefab, pos, rot);
        }
    }
}
