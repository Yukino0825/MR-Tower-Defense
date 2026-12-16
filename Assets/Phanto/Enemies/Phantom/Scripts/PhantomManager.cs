// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Meta.XR.MRUtilityKit;
using Phanto.Audio.Scripts;
using Phantom.EctoBlaster.Scripts;
using Phantom.Environment.Scripts;
using PhantoUtils;
using PhantoUtils.VR;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Assertions;
using UnityEngine.Serialization;
using TMPro;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;
using Random = UnityEngine.Random;
using static NavMeshConstants;

namespace Phantom
{
    /// <summary>
    ///     Spawns and keeps track of a flock of phantoms.
    /// </summary>
    [MetaCodeSample("Phanto")]
    public class PhantomManager : SingletonMonoBehaviour<PhantomManager>, IPhantomManager
    {
        internal const float RightHandUiPanelOpacity = 0.78f;

        // Objects that should be appropriate for placing a crystal on.
        public static readonly string[] CrystalSurfaces = new[]
            {
                MRUKAnchor.SceneLabels.TABLE.ToString(),
                MRUKAnchor.SceneLabels.COUCH.ToString(),
                MRUKAnchor.SceneLabels.BED.ToString(),
                MRUKAnchor.SceneLabels.STORAGE.ToString(),
                MRUKAnchor.SceneLabels.OTHER.ToString()
            };

        [Tooltip("The prefab to spawn.")]
        [SerializeField]
        private PhantomController phantomPrefab;

        [Tooltip("The PhantomFleeTarget prefab to spawn.")]
        [SerializeField]
        protected PhantomFleeTarget fleaTargetPrefab;

        [Tooltip("The PhantomChaseTarget prefab to spawn.")]
        [SerializeField]
        private PhantomChaseTarget chaseTargetPrefabPrefab;

        [Tooltip("The number of PhantomChaseTarget to spawn.")]
        [SerializeField]
        private int chaseInstances = 3;

        [Tooltip("The PhantomFleeTarget prefab to spawn.")]
        [SerializeField]
        protected int fleeInstances = 8;

        [Tooltip("The maximum distance a phantom can move from the floor.")]
        [SerializeField]
        [Range(0.01f, 10.0f)]
        private float targetRefreshRate = 2.0f;

        [Tooltip("Reference to Phanto")]
        [SerializeField]
        protected Phanto.Phanto phanto;

        [Tooltip("The UIWaveChangeManager to handle pahntoms in waves.")]
        [SerializeField]
        private UIWaveChangeManager _waveChangeManager;

        [SerializeField] private TableCrystal tableCrystalPrefab;

        [SerializeField] private OriginCrystal originCrystalPrefab;

        [SerializeField] protected GameplaySettingsManager settingsManager;

        [Header("Timed defense waves")]
        internal const float FormalCombatSeconds = 90f;
        internal const float DefaultPreparationSeconds = 30f;
        [SerializeField, Min(1f)] private float combatSeconds = FormalCombatSeconds;
        [SerializeField, Min(0f)] private float preparationSeconds = DefaultPreparationSeconds;
        [SerializeField, Min(0)] private int initialTurretLimit = 3;
        [SerializeField, Min(0)] private int turretsPerWave = 1;
        [SerializeField, Min(1)] private int initialRedCrystalCount = 1;
        [SerializeField, Min(0)] private int redCrystalsPerWave = 1;
        [SerializeField, Min(1)] private int maxRedCrystals = 4;
        [SerializeField, Range(1, 4)] private int maxPhantos = 4;
        [SerializeField, Min(0.01f)] private float phantoHealthMultiplier = 0.5f;
        [SerializeField, Min(0.02f)] private float fallbackPhantomSpawnInterval = 2f;
        [SerializeField, Min(1)] private int fallbackPhantomMaxAlive = 4;
        [SerializeField, Min(1), Tooltip("Minimum preallocated Phantom pool size in GameScene.")]
        private int defensePhantomPoolCapacity = 60;
        [SerializeField, Min(0.1f)] private float minRedCrystalDefenseDistance = 0.65f;
        [SerializeField, Min(0.1f)] private float minRedCrystalSpacing = 0.6f;
        [SerializeField, Min(0f), Tooltip("Preferred horizontal separation from the defense crystal, in metres.")]
        private float minEnemyCrystalDistance = 2f;
        [SerializeField] private bool logEnemyCrystalPlacement;

        [Header("Match score")]
        [SerializeField, Min(0)] private int groundKillReward = 10;
        [SerializeField, Min(0)] private int flyingKillReward = 50;
        [SerializeField, Min(0)] private int[] waveSurvivalRewards = { 100, 150, 200, 250, 300 };
        [SerializeField] private bool logScoreChanges;

        [Header("Match results")]
        [SerializeField] private bool logMatchResults;
        [SerializeField, Tooltip("Keep this debug match out of the local score leaderboard.")]
        private bool excludeMatchFromLeaderboard;
        private System.Guid _matchId;
        private string _scoreRuleset;
        private bool _canRankMatch;
        public MatchResult Result { get; private set; }
        internal ScoreLeaderboard.Standing ResultStanding { get; private set; }

        [Header("Score HUD")]
        [SerializeField] private Vector2 handPointsPosition = new(0f, -264f);
        [SerializeField] private Vector2 killRewardPosition = new(0f, -362f);
        [SerializeField, Min(0f)] private float waveRewardGap = 28f;
        [SerializeField, Min(0.05f)] private float killRewardSeconds = 1f;
        [SerializeField, Min(0.05f)] private float waveRewardSeconds = 2f;

        [Header("Defense crystal")]
        [SerializeField] private TMP_FontAsset defenseFont;
        private const float OriginalPlacementPromptDepth = 2f;
        [SerializeField, Min(0.0001f)] private float placementPromptScale = 0.00135f;
        [FormerlySerializedAs("defensePromptScaleMultiplier")]
        [SerializeField, Min(0.1f)] private float roomSetupErrorScaleMultiplier = 1f;
        [SerializeField, Min(0f)] private float placementPreviewHeightOffset = 0f;
        [SerializeField, Range(0.01f, 0.30f)] private float placementNavMeshSampleDistance = 0.30f;
        [SerializeField, Min(0.01f)] private float placementFloorTolerance = 0.06f;
        [SerializeField, Min(0.01f)] private float placementNavMeshHeightTolerance = 0.15f;
        [SerializeField, Min(0.01f)] private float placementCrystalRadius = 0.10f;
        [SerializeField, Min(0.01f)] private float placementCrystalHeight = 0.31f;
        [SerializeField, Min(0f)] private float placementObstacleClearance = 0.03f;
        private const float OriginalFrontHudDepth = 2f;
        [FormerlySerializedAs("defenseHealthHudScale")]
        [SerializeField, Min(0.0001f)] private float frontHudScale = 0.0012f;
        [SerializeField] private float frontHudVerticalOffset = 0.2667f;
        [SerializeField] private Vector3 rightHandHudOffset = new(0.14f, 0.11f, 0.12f);
        [SerializeField] private Vector3 rightHandHudRotation;
        [SerializeField, Min(0.0001f)] private float rightHandHudScale = 0.00038f;
        [SerializeField, Min(1f)] private float maximumHealth = 1000f;
        [SerializeField, Min(0f)] private float phantomDamage = 10f;
        [SerializeField, Min(0.01f)] private float phantomAttackInterval = 2f;
        [SerializeField, Min(0f)] private float phantoDamage = 30f;
        [SerializeField, Min(0.01f)] private float phantoAttackInterval = 5f;

        [Header("Defense Healing")]
        [SerializeField] private bool enableDefenseHealing = true;
        [SerializeField, Min(1)] private int defenseHealingCost = 100;
        [SerializeField, Min(0.01f)] private float defenseHealingAmount = 100f;
        internal DefenseHealingSettings DefenseHealing { get; private set; }
        internal DefenseHealingSettings ConfiguredDefenseHealing =>
            new(enableDefenseHealing && !simulateShopUpgrades, defenseHealingCost, defenseHealingAmount);
        internal int ConfiguredGroundKillReward => Mathf.Max(0, groundKillReward);
        internal int ConfiguredFlyingKillReward => Mathf.Max(0, flyingKillReward);
        internal float DefenseHealth => _defenseHealth;
        internal float DefenseMaximumHealth => maximumHealth;

        [Header("Upgrade shop")]
        [SerializeField, Tooltip("Show match-only test levels in the shop without applying combat upgrades.")]
        private bool simulateShopUpgrades;
        [SerializeField] private int[] weaponDamagePrices = ShopUpgradeTransactions.CreateDefaultPrices();
        [SerializeField] private int[] weaponFireRatePrices = ShopUpgradeTransactions.CreateDefaultPrices();
        [SerializeField] private int[] turretDamagePrices = ShopUpgradeTransactions.CreateDefaultPrices();
        [SerializeField] private int[] turretFireRatePrices = ShopUpgradeTransactions.CreateDefaultPrices();
        internal const float DefaultShopVerticalOffset = -0.27f;
        [SerializeField] private float shopVerticalOffset = DefaultShopVerticalOffset;
        internal float ConfiguredShopVerticalOffset => shopVerticalOffset;
        [SerializeField, Min(0.0001f)] private float shopCanvasScale = 0.00085f;
        internal float FrontPanelScale => shopCanvasScale;

        internal bool TryGetFrontPanelPose(out Pose pose)
        {
            var rig = CameraRig.Instance;
            var head = rig != null ? rig.CenterEyeAnchor : null;
            if (head == null || !head.gameObject.activeInHierarchy)
                head = Camera.main?.transform;
            return UpgradeShopUI.TryGetPanelPose(head, FrontUiDepth.Metres, shopVerticalOffset, out pose);
        }

        [Header("Combat upgrade effects")]
        [SerializeField, Min(0f)] private float damageBonusPerLevel = 0.15f;
        [SerializeField, Min(0f)] private float fireRateBonusPerLevel = 0.10f;
        [SerializeField] private bool logCombatUpgrades;

        public bool UsesDefenseCrystal => gameObject.scene.name == "GameScene";
        private ScoreManager.MatchWriter _scoreWriter;
        public ScoreManager Score => _scoreWriter?.Score;
        internal int ScoreWaveNumber => settingsManager.Wave + 1;
        internal bool IsGameEnded => _gameEnded;
        internal float CombatSeconds => combatSeconds;
        internal float PreparationSeconds => preparationSeconds;
        public bool DefenseCombatActive => _started && !_gameEnded &&
            (!UsesDefenseCrystal || (_defenseWavePhase == DefenseWavePhase.Combat && Time.timeAsDouble < _waveDeadline));
        public UpgradeShopUI UpgradeShop => _upgradeShop;
        internal bool SimulatesShopUpgrades { get; private set; }
        internal bool CanFireAutomaticTurret => gameObject.scene.name != "TutorialScene" &&
            (!UsesDefenseCrystal || DefenseCombatActive);
        private bool PreparationOpen => _defenseWavePhase == DefenseWavePhase.Preparing &&
            Time.timeAsDouble < _waveDeadline;
        internal bool CanOpenUpgradeShop => GetUpgradeShopGate(requireOpen: false) == UpgradePurchaseStatus.Ready;
        internal bool ShowDefenseEquipment => UsesDefenseCrystal && isActiveAndEnabled && _started &&
            !_gameEnded && (_upgradeShop == null || !_upgradeShop.IsOpen);
        private static bool HasControllerFocus => OVRManager.instance == null || OVRManager.hasInputFocus;
        public bool GameplayInputBlocked => gameObject.scene.name == "TutorialScene" ||
            (_upgradeShop != null && _upgradeShop.IsOpen) ||
            (UsesDefenseCrystal && !DefenseCombatActive);
        internal bool AcceptsDefenseDamage => _started && !_gameEnded &&
            _defenseWavePhase == DefenseWavePhase.Combat &&
            (_combatDeadlineFrame < 0 || _combatDeadlineFrame == Time.frameCount);
        private bool CanToggleWaveTurretPlacement => UsesDefenseCrystal && _started && !_gameEnded &&
            (_upgradeShop == null || !_upgradeShop.IsOpen) && _shopInputFrame != Time.frameCount &&
            _remainingTurrets > 0 && (PreparationOpen || DefenseCombatActive);
        public bool CanPlaceWaveTurret => _waveTurretPlacementEnabled && CanToggleWaveTurretPlacement;
        public CrystalChaseTarget DefenseTarget =>
            UsesDefenseCrystal && _tableCrystalInstance != null ? _tableCrystalInstance.CrystalChaseTarget : null;
        internal Vector3 CrystalNavigationTarget { get; private set; }
        private Vector3? _defenseVerifiedSpawnPoint;
        public float PhantomAttackInterval => phantomAttackInterval;
        public float PhantoAttackInterval => phantoAttackInterval;

        private float _defenseHealth;
        private bool _gameEnded;
        private GameplayManager _gameplayManager;
        private TextMeshProUGUI _frontHudText;
        private GameObject _defenseCanvas;
        private readonly Collider[] _defensePlacementOverlaps = new Collider[1];
        private TextMeshProUGUI _rightHandHudText;
        private Canvas _rightHandHud;
        private readonly ScoreBalanceBinding _handPointsBinding = new();
        private TextMeshProUGUI _handPointsText;
        private TextMeshProUGUI _killRewardText;
        private TextMeshProUGUI _waveRewardText;
        private ScoreManager _rewardScore;
        private int _displayedKillReward;
        private double _killRewardUntil;
        private double _waveRewardUntil;
        private UIStatisticsManager _defenseWarningUI;
        private UpgradeShopUI _upgradeShop;
        private global::PolterblastManager _playerWeapon;
        private int _shopInputFrame = -1;
        public const int MaxUpgradeLevel = ShopUpgradeTransactions.MaxLevel;
        private ShopUpgradeTransactions _formalUpgrades;
        private readonly int[,] _simulatedUpgradeLevels = new int[2, 2];
        private int _lastUpgradeFrame = -1;
        public event System.Action<UpgradeShopUI.UpgradeTarget, UpgradeShopUI.UpgradeStat, int> FormalUpgradePurchased;

        [SerializeField, Min(5f)] private float roomSetupTimeoutSeconds = 45f;
        private SceneDataLoader _roomLoader;
        private PhantoScenePostProcessor _roomProcessor;
        private bool _roomSetupAbandoned;
        private bool _roomSetupReady;
        private GameObject _roomSetupErrorCanvas;
        private enum DefenseWavePhase { Waiting, Preparing, Combat, Ending }
        private DefenseWavePhase _defenseWavePhase;
        private bool _waveTurretPlacementEnabled;
        private double _waveDeadline;
        private int _combatDeadlineFrame = -1;
        private bool _allDefenseWavesCompleted;
        private int _wavePhantomSpawns;
        private Coroutine _defenseWaveRoutine;
        private int _lastAutoOpenedPreparationWave = -1;
        private readonly List<EctoBlasterRadar> _waveTurrets = new();
        private readonly List<Phanto.Phanto> _defensePhantoPool = new();
        private readonly List<Phanto.Phanto> _activePhantos = new();
        private int _turretLimit;
        private int _remainingTurrets;
        private int _displayedWaveSeconds = -1;

        protected readonly HashSet<PhantomController> _activePhantoms = new();

        protected readonly Queue<PhantomFleeTarget> _ouchPool = new();
        private readonly Queue<PhantomController> _phantomPool = new();
        private readonly List<PhantomController> _phantoms = new();
        private const int DefensePoolBatchSize = 4;
        private const double DefensePoolFrameBudget = 0.002;
        private bool _defensePoolReady;
        private bool _defensePoolFailed;
        private readonly List<Vector3> _spawnLocations = new();
        private readonly Queue<PhantomChaseTarget> _yumPool = new();
        protected readonly HashSet<PhantomTarget> _allPhantomTargets = new();

        private NavMeshGenerator _navMeshGenerator;
        protected Coroutine _phantomSpawnerCoroutine;
        protected int _spawnCount = 4;

        private bool _started;
        private bool _sceneReady;

        private Coroutine _extinguishGooCoroutine;
        private Coroutine _targetSpawnerCoroutine;
        protected MRUKRoom _sceneRoom = null;

        private int _phantomsDestroyedCount;
        protected int _phantomWaveCount = 0;
        protected TableCrystal _tableCrystalInstance;
        protected WaitForSeconds _spawnWait = new WaitForSeconds(1);

        protected readonly Queue<OriginCrystal> _originCrystals = new Queue<OriginCrystal>();

        public IReadOnlyCollection<PhantomController> ActivePhantoms => _activePhantoms;
        public Phanto.Phanto Phanto => phanto;
        public IReadOnlyList<Phanto.Phanto> ActivePhantos => _activePhantos;
        public int MaxPhantoms => _spawnCount;

        public GameplaySettings.WinCondition WinCondition { get; protected set; } =
            GameplaySettings.WinCondition.DefeatPhanto;

        protected override void Awake()
        {
            base.Awake();

            Assert.IsNotNull(settingsManager);
        }

        protected virtual void Init()
        {
            if (_spawnCount > 0)
            {
                var perWaveMax = GameplaySettingsManager.Instance.gameplaySettings.PhantomSettingsList.Select(
                    (phantomsSetting) => phantomsSetting.Quantity
                ).ToList().Max();
                _spawnCount = Mathf.Max(perWaveMax, _spawnCount);
                if (UsesDefenseCrystal) _spawnCount = Mathf.Max(defensePhantomPoolCapacity, _spawnCount);
            }
            else
            {
                _spawnCount = 0;
            }

            var parent = transform;

            for (var i = 0; i < chaseInstances; i++)
            {
                var yum = Instantiate(chaseTargetPrefabPrefab, parent);
                _allPhantomTargets.Add(yum);
                yum.gameObject.SetSuffix($"{i:00}");
                ReturnToPool(yum);
            }

            for (var i = 0; i < fleeInstances; i++)
            {
                var ouch = Instantiate(fleaTargetPrefab, parent);
                _allPhantomTargets.Add(ouch);
                ouch.gameObject.SetSuffix($"{i:00}");
                ouch.Hide();
                _ouchPool.Enqueue(ouch);
            }
        }

        private IEnumerator Start()
        {
            // A fresh GameScene runs this once, regardless of which flow loaded it.
            var isFormalGame = UsesDefenseCrystal;
            if (!isFormalGame)
                yield return new WaitUntil(() => GameplaySettingsManager.Instance != null);
            if (!isFormalGame)
            {
                Init();
            }

            if (phanto != null)
            {
                phanto.gameObject.SetActive(false);
            }

            if (!isFormalGame)
            {
                while (_navMeshGenerator == null)
                {
                    yield return null;
                    _navMeshGenerator = FindFirstObjectByType<NavMeshGenerator>();
                }
                InitializePhantomPool();
            }

            if (!isFormalGame)
                while (!_sceneReady || _sceneRoom == null) yield return null;

            if (isFormalGame)
            {
                _matchId = System.Guid.NewGuid();
                SimulatesShopUpgrades = simulateShopUpgrades;
                DefenseHealing = ConfiguredDefenseHealing;
                _canRankMatch = !SimulatesShopUpgrades && !excludeMatchFromLeaderboard;
                _scoreWriter = new ScoreManager.MatchWriter(groundKillReward, flyingKillReward, waveSurvivalRewards,
                    logScoreChanges ? message => Debug.Log(message, this) : null,
                    initialPoints: settingsManager.gameplaySettings.InitialDefensePoints);
                _formalUpgrades = new ShopUpgradeTransactions(_scoreWriter, weaponDamagePrices, weaponFireRatePrices,
                    turretDamagePrices, turretFireRatePrices);
                ClearSceneGoo();
                _defenseWarningUI = FindObjectsByType<UIStatisticsManager>()
                    .FirstOrDefault(ui => ui.gameObject.scene == gameObject.scene);
                _playerWeapon = FindObjectsByType<global::PolterblastManager>()
                    .FirstOrDefault(weapon => weapon.gameObject.scene == gameObject.scene);
                if (_playerWeapon != null)
                {
                    _playerWeapon.BindDefenseMatch(this);
                    _playerWeapon.RefreshVisibility();
                }
                else
                {
                    Debug.LogError("[UpgradeShop] The hand-held weapon manager is missing from GameScene.", this);
                }

                yield return WaitForDefenseRoom();
                if (!_roomSetupReady) yield break;

                var approachStarted = Time.realtimeSinceStartupAsDouble;
                var navigationReady = NavMeshGenerator.TryGetNavMeshGenerator(_sceneRoom, out _navMeshGenerator) &&
                                      _navMeshGenerator.HasFloorNavigation;
                var approachPoints = navigationReady ? GetDefenseApproachPoints(_sceneRoom.FloorAnchors[0]) : null;
                GameSceneLoading.Mark(gameObject.scene, "DefenseApproachCandidatesChecked", approachStarted);
                if (approachPoints == null || approachPoints.Count == 0)
                {
                    Debug.LogError($"[RoomSetup] {_sceneRoom.Anchor.Uuid}: placement blocked; " +
                                   $"floorNavMeshReady={navigationReady}, redCrystalCandidates={approachPoints?.Count ?? 0}.", this);
                    yield return ShowRoomSetupFailure(navigationReady
                        ? "找不到有效的敵方水晶位置"
                        : "無法建立房間導航");
                    yield break;
                }

                Debug.Log($"[RoomSetup] {_sceneRoom.Anchor.Uuid}: floor NavMesh ready; " +
                          $"redCrystalCandidates={approachPoints.Count}; enabling crystal placement.", this);
                _gameplayManager = FindAnyObjectByType<GameplayManager>();
                StartCoroutine(WarmDefensePools());
                yield return PlaceDefenseCrystal(approachPoints);
                if (!_defensePoolReady && !_defensePoolFailed)
                    _frontHudText.text = "遊戲載入中，請稍候...";
                while (!_defensePoolReady && !_defensePoolFailed) yield return null;
                if (_defensePoolFailed)
                {
                    if (_defenseCanvas != null) _defenseCanvas.SetActive(false);
                    yield return ShowRoomSetupFailure("無法準備敵人資源");
                    yield break;
                }
                _scoreRuleset = ScoreLeaderboard.CreateRuleset(preparationSeconds, combatSeconds,
                    settingsManager.gameplaySettings.MaxWaves, groundKillReward, flyingKillReward, waveSurvivalRewards,
                    DefenseHealing.IsAvailable ? DefenseHealing.Cost : 0, DefenseHealing.Amount);
                _lastAutoOpenedPreparationWave = -1;
                _started = true;
                RefreshDefenseEquipment();
                Debug.Log($"[GameEnd] fresh run: ended={_gameEnded}, wave=1, HP={_defenseHealth:F0}, " +
                          $"firstWaveTurretLimit={initialTurretLimit}, placement={_waveTurretPlacementEnabled}.", this);
                _defenseWaveRoutine = StartCoroutine(RunDefenseWaves(approachPoints));
                yield break;
            }

            _started = true;
            Debug.Log("[PhantomManager] Combat and wave system started.");
            OnWaveAdvance();
        }

        private IEnumerator WaitForDefenseRoom()
        {
            _roomLoader = FindObjectsByType<SceneDataLoader>()
                .FirstOrDefault(loader => loader.gameObject.scene == gameObject.scene);
            _roomProcessor = FindObjectsByType<PhantoScenePostProcessor>()
                .FirstOrDefault(processor => processor.gameObject.scene == gameObject.scene);
            var deadline = Time.realtimeSinceStartupAsDouble + roomSetupTimeoutSeconds;
            var lastStage = string.Empty;
            while (true)
            {
                Transform roomRoot = null;
                var roomPublished = _roomLoader != null && _roomLoader.TryGetLoadedSceneRoot(out roomRoot);
                var rig = CameraRig.Instance;
                var rigReady = rig != null && rig.isActiveAndEnabled && rig.OVRCameraRig != null &&
                    rig.CenterEyeAnchor != null && rig.RightControllerAnchor != null;
                var roomAligned = roomPublished && rigReady && SceneBoundsChecker.IsWorldAlignedFor(roomRoot);
                var stage = roomPublished
                    ? (roomAligned ? "場景處理與房間導航" : "房間空間對齊")
                    : "載入 MR 房間";
                if (stage != lastStage)
                {
                    lastStage = stage;
                    Debug.Log($"[RoomSetup] GameScene: {stage}，共用逾時 {roomSetupTimeoutSeconds:F0} 秒。", this);
                }

                string failure = null;
                if (_roomLoader == null || _roomProcessor == null)
                    failure = "找不到房間初始化元件";
                else if (_roomLoader.RoomLoadFailed)
                    failure = "無法載入有效的 MR 房間";
                else if (_roomProcessor.ProcessingFailed)
                    failure = "無法處理 MR 房間場景";
                else if (roomAligned && SceneDataLoader.HasUsableRoom(_sceneRoom) &&
                         _sceneRoom.transform.IsChildOf(roomRoot) && _roomProcessor.ProcessingComplete &&
                         GameplaySettingsManager.Instance != null && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    _roomSetupReady = true;
                    yield break;
                }
                else if (Time.realtimeSinceStartupAsDouble >= deadline)
                    failure = $"{stage}逾時";

                if (failure != null)
                {
                    yield return ShowRoomSetupFailure(failure);
                    yield break;
                }
                yield return null;
            }
        }

        private IEnumerator ShowRoomSetupFailure(string reason)
        {
            AbandonRoomSetup();
            Debug.LogError($"[RoomSetup] GameScene initialization failed: {reason}.", this);
            var rig = CameraRig.Instance;
            var head = rig != null ? rig.CenterEyeAnchor : Camera.main?.transform;
            var prompt = CreateDefenseText("RoomInitializationFailed", head, new Vector2(1600f, 320f),
                48f, 88f, out _roomSetupErrorCanvas);
            FrontUiDepth.PlaceHeadChild(_roomSetupErrorCanvas.transform, OriginalPlacementPromptDepth,
                placementPromptScale * roomSetupErrorScaleMultiplier);
            prompt.text = $"{reason}\n按 A 重試，或按左扳機返回大廳";
            var diagnostics = GameSceneLoading.HandOffToRoomError(gameObject.scene);

            // A scene reload starts a new initialization with fresh MRUK, colliders and navigation.
            yield return null;
            while (true)
            {
                if (OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger, OVRInput.Controller.LTouch))
                {
                    Debug.Log("[RoomSetup] Returning to LobbyScene after room initialization failure.", this);
                    _roomSetupErrorCanvas.SetActive(false);
                    LobbyManager.ReloadLobby();
                    yield break;
                }
                if (OVRInput.GetDown(OVRInput.RawButton.A, OVRInput.Controller.RTouch) &&
                    GameSceneLoading.TryBegin(defenseFont, diagnostics,
                        "RoomRetryInputAccepted"))
                {
                    Debug.Log("[RoomSetup] Retrying room initialization in a fresh GameScene.", this);
                    _roomSetupErrorCanvas.SetActive(false);
                    yield break;
                }
                yield return null;
            }
        }

        private void AbandonRoomSetup()
        {
            _roomSetupAbandoned = true;
            _roomSetupReady = false;
            if (_roomProcessor != null) _roomProcessor.CancelProcessing();
            if (_roomLoader != null) _roomLoader.CancelRoomLoad();
        }

        private IEnumerator RunDefenseWaves(List<Vector3> approachPoints)
        {
            var totalWaves = settingsManager.gameplaySettings.MaxWaves;
            _waveChangeManager?.StartWaveMusic();
            for (var waveIndex = 0; waveIndex < totalWaves; waveIndex++)
            {
                if (!CanContinueDefenseWave("next wave")) yield break;
                settingsManager.SetWave(waveIndex);
                _wavePhantomSpawns = 0;
                // Keep the existing crystal-spawn ground AI behavior. Victory uses the timer.
                WinCondition = GameplaySettings.WinCondition.DefeatAllPhantoms;
                var redCrystalTarget = Mathf.Min(initialRedCrystalCount + waveIndex * redCrystalsPerWave, maxRedCrystals);
                var crystalSearchStarted = Time.realtimeSinceStartupAsDouble;
                while (!TryPlaceWaveCrystals(redCrystalTarget, approachPoints))
                {
                    _defenseWavePhase = DefenseWavePhase.Waiting;
                    LogWaveState("wait", "red-crystal placement", _originCrystals.Count);
                    _frontHudText.text = "找不到有效的敵方水晶位置\n按 A 重試，或按左扳機返回大廳重掃";
                    yield return null;
                    if (!CanContinueDefenseWave("red crystal retry")) yield break;
                    while (!OVRInput.GetDown(OVRInput.RawButton.A, OVRInput.Controller.RTouch))
                    {
                        if (OVRInput.GetDown(OVRInput.RawButton.LIndexTrigger, OVRInput.Controller.LTouch))
                        {
                            LobbyManager.ReloadLobby();
                            yield break;
                        }
                        yield return null;
                        if (!CanContinueDefenseWave("red crystal retry input")) yield break;
                    }
                }
                if (waveIndex == 0) GameSceneLoading.Mark(gameObject.scene, "FirstEnemyCrystalsReady", crystalSearchStarted);

                if (!CanContinueDefenseWave("enter preparation")) yield break;
                _defenseWavePhase = DefenseWavePhase.Preparing;
                _turretLimit = initialTurretLimit + waveIndex * turretsPerWave;
                _remainingTurrets = _turretLimit;
                _waveTurretPlacementEnabled = false;
                UpdateRightHandHud();
                _waveDeadline = Time.timeAsDouble + preparationSeconds;
                if (waveIndex == 0) GameSceneLoading.PreparationReady(gameObject.scene);
                LogWaveState("begin", "timed wave", _originCrystals.Count);
                _waveChangeManager?.ShowTimedPreparation(waveIndex + 1, preparationSeconds);
                if (_upgradeShop != null && _lastAutoOpenedPreparationWave != waveIndex)
                {
                    _lastAutoOpenedPreparationWave = waveIndex;
                    _upgradeShop.SetOpen(true);
                }
                yield return ShowWaveCountdown();
                if (!CanContinueDefenseWave("enter combat")) yield break;
                LogWaveState("end", "preparation timer elapsed", _originCrystals.Count);

                if (_upgradeShop != null) _upgradeShop.SetOpen(false);
                _defenseWavePhase = DefenseWavePhase.Combat;
                _combatDeadlineFrame = -1;
                _waveDeadline = Time.timeAsDouble + combatSeconds;
                SpawnDefensePhantos();
                _phantomSpawnerCoroutine = StartCoroutine(SpawnTimedPhantoms());
                LogWaveState("begin", "preparation timer elapsed", _originCrystals.Count);
                yield return ShowWaveCountdown();
                if (!CanContinueDefenseWave("combat timer elapsed")) yield break;
                LogWaveState("end", "combat timer elapsed", _originCrystals.Count);

                // Keep already-issued hits eligible through this frame. The timer still gates new spawns and shots.
                yield return null;
                if (!CanContinueDefenseWave("resolve combat deadline")) yield break;

                _defenseWavePhase = DefenseWavePhase.Ending;
                _waveTurretPlacementEnabled = false;
                _scoreWriter.AwardCompletedWave(waveIndex + 1);
                if (waveIndex + 1 < totalWaves) ClearDefenseWave();
            }

            _defenseWaveRoutine = null;
            _allDefenseWavesCompleted = true;
            EndDefenseGame(true, "last combat timer elapsed");
        }

        private bool CanContinueDefenseWave(string transition)
        {
            if (_started && !_gameEnded && _defenseHealth <= 0f)
                EndDefenseGame(false, $"defense HP depleted before {transition}");
            if (_started && !_gameEnded) return true;

            if (_gameEnded)
                Debug.Log($"[GameEnd] blocked {transition}; wave={settingsManager.Wave + 1}, ended=true.", this);
            return false;
        }

        private void LogWaveState(string action, string source, int redCrystals)
        {
            var remaining = _defenseWavePhase is DefenseWavePhase.Preparing or DefenseWavePhase.Combat
                ? System.Math.Max(0d, _waveDeadline - Time.timeAsDouble)
                : 0d;
            Debug.Log($"[WaveState] {action}: index={settingsManager.Wave}, " +
                      $"wave={settingsManager.Wave + 1}/{settingsManager.gameplaySettings.MaxWaves}, " +
                      $"phase={_defenseWavePhase}, t={Time.timeAsDouble:F2}s, remaining={remaining:F2}s, " +
                      $"HP={_defenseHealth:F0}, redCrystals={redCrystals}, PhantoActive={_activePhantos.Count}, " +
                      $"PhantomSpawned={_wavePhantomSpawns}, turretLimit={_turretLimit}, source={source}.", this);
        }

        private IEnumerator ShowWaveCountdown()
        {
            if (!_started || _gameEnded) yield break;
            UpdateDefenseHud(force: true);
            while (Time.timeAsDouble < _waveDeadline)
            {
                yield return null;
                if (!_started || _gameEnded) yield break;
                UpdateDefenseHud();
            }
            if (_defenseWavePhase == DefenseWavePhase.Combat) _combatDeadlineFrame = Time.frameCount;
        }

        private bool TryPlaceWaveCrystals(int targetCount, List<Vector3> approachPoints)
        {
            const int sampleBudget = 96;
            var floor = _sceneRoom.FloorAnchor;
            var ceiling = _sceneRoom.CeilingAnchor.transform;
            var ceilingPlane = new Plane(ceiling.forward, ceiling.position);
            var destination = _tableCrystalInstance.Position;
            var minimum = Mathf.Max(0f, minEnemyCrystalDistance);
            var minimumSquared = minimum * minimum;
            var hardClearanceSquared = minRedCrystalDefenseDistance * minRedCrystalDefenseDistance;
            var spacingSquared = minRedCrystalSpacing * minRedCrystalSpacing;
            var triangles = _navMeshGenerator.GetRoomFloorTriangles();
            triangles.Shuffle();
            var path = new NavMeshPath();
            var seen = new HashSet<Vector3>();
            var fallback = new List<(Vector3 Position, float DistanceSquared)>();

            void LogRejection(Vector3 point, float distanceSquared, string reason)
            {
                if (!logEnemyCrystalPlacement) return;
                Debug.Log($"[EnemyCrystalPlacement] defense={destination:F2}; candidate={point:F2}; " +
                          $"horizontal={Mathf.Sqrt(distanceSquared):F2}m; minimum={minimum:F2}m; {reason}.", this);
            }

            void TrySpawn(Vector3 point, float distanceSquared, bool useFallback)
            {
                foreach (var crystal in _originCrystals)
                {
                    if ((crystal.Position - point).sqrMagnitude >= spacingSquared) continue;
                    LogRejection(point, distanceSquared, "too close to another enemy crystal");
                    return;
                }
                var local = floor.transform.InverseTransformPoint(point);
                if (!IsOpenRedCrystalFloorPoint(point, local, floor, ceilingPlane))
                {
                    LogRejection(point, distanceSquared, "outside room, obstructed, or invalid floor clearance");
                    return;
                }
                if (!NavMesh.CalculatePath(point, CrystalNavigationTarget, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete)
                {
                    LogRejection(point, distanceSquared, "no complete navigation path to defense");
                    return;
                }

                SpawnCrystal(point);
                if (useFallback || logEnemyCrystalPlacement)
                {
                    var message = $"[EnemyCrystalPlacement] defense={destination:F2}; selected={point:F2}; " +
                                  $"horizontal={Mathf.Sqrt(distanceSquared):F2}m; minimum={minimum:F2}m; fallback={useFallback}.";
                    if (useFallback)
                        Debug.LogWarning(message + " No remaining valid candidate meets the preferred distance.", this);
                    else
                        Debug.Log(message, this);
                }
            }

            void Consider(Vector3 candidate, float snapDistance)
            {
                if (!NavMesh.SamplePosition(candidate, out var hit, snapDistance, FloorAreaMask))
                {
                    LogRejection(candidate, HorizontalCrystalDistanceSquared(candidate, destination), "no floor NavMesh sample");
                    return;
                }

                var point = hit.position;
                if (!seen.Add(point)) return;
                var distanceSquared = HorizontalCrystalDistanceSquared(point, destination);
                if (distanceSquared < hardClearanceSquared)
                {
                    LogRejection(point, distanceSquared, "inside defense crystal clearance");
                    return;
                }
                if (distanceSquared < minimumSquared)
                {
                    fallback.Add((point, distanceSquared));
                    LogRejection(point, distanceSquared, "below preferred distance; deferred to fallback");
                    return;
                }

                TrySpawn(point, distanceSquared, useFallback: false);
            }

            for (var i = 0; triangles.Count > 0 && i < sampleBudget && _originCrystals.Count < targetCount; i++)
                Consider(triangles[i % triangles.Count].GetRandomPoint(), 0.12f);

            foreach (var corner in floor.PlaneBoundary2D)
            {
                if (_originCrystals.Count >= targetCount) break;
                Consider(floor.transform.TransformPoint(corner), 1f);
            }

            // Reuse the existing room-wide candidate list before allowing any closer spawn.
            foreach (var point in approachPoints)
            {
                if (_originCrystals.Count >= targetCount) break;
                Consider(point, 0.12f);
            }
            if (_originCrystals.Count < targetCount && _defenseVerifiedSpawnPoint is Vector3 verifiedStart)
                Consider(verifiedStart, 0.12f);

            if (_originCrystals.Count < targetCount)
            {
                // Validate closest-to-threshold points first so the farthest legal point wins.
                fallback.Sort((a, b) => b.DistanceSquared.CompareTo(a.DistanceSquared));
                foreach (var candidate in fallback)
                {
                    if (_originCrystals.Count >= targetCount) break;
                    TrySpawn(candidate.Position, candidate.DistanceSquared, useFallback: true);
                }
            }

            var message = $"[DefenseWave] Wave {settingsManager.Wave + 1}: red crystals {_originCrystals.Count}/{targetCount}.";
            if (_originCrystals.Count < targetCount)
                Debug.LogWarning(message + $" Checked {seen.Count} unique snapped positions; " +
                                 "no more candidates passed room, clearance, spacing and complete path checks.", this);
            else
                Debug.Log(message, this);
            return _originCrystals.Count > 0;
        }

        private static float HorizontalCrystalDistanceSquared(Vector3 point, Vector3 destination)
        {
            var delta = point - destination;
            return delta.x * delta.x + delta.z * delta.z;
        }

        private void SpawnDefensePhantos()
        {
            if (_defensePhantoPool.Count == 0)
            {
                _defensePhantoPool.Add(phanto);
                // Clone the inactive enemy before it gains runtime particle and voice emitters.
                for (var slot = 1; slot < maxPhantos; slot++)
                    _defensePhantoPool.Add(Instantiate(phanto, transform));
            }
            var count = Mathf.Min(_originCrystals.Count, _defensePhantoPool.Count);

            var i = 0;
            foreach (var crystal in _originCrystals)
            {
                if (i >= count) break;
                var instance = _defensePhantoPool[i++];
                _activePhantos.Add(instance);
                instance.SpawnForDefense(crystal, phantoHealthMultiplier, settingsManager.gameplaySettings.CurrentDefenseBalance,
                    _waveChangeManager != null ? _waveChangeManager.PhantoAppearancePrefab : null);
                instance.CombatEnemy.BeginScoredSpawn(this, _scoreWriter, flying: true);
            }
            Debug.Log($"[DefenseWave] Wave {settingsManager.Wave + 1}: Phanto {_activePhantos.Count}/{_originCrystals.Count}.");
        }

        private IEnumerator SpawnTimedPhantoms()
        {
            var settings = settingsManager.gameplaySettings.CurrentPhantomSetting;
            var balance = settingsManager.gameplaySettings.CurrentDefenseBalance;
            var interval = balance?.groundSpawnInterval ??
                (settings.SpawnRate > 0f ? settings.SpawnRate : fallbackPhantomSpawnInterval);
            var maxAlive = balance?.groundMaxAlive ??
                (settings.Quantity > 0 ? settings.Quantity : fallbackPhantomMaxAlive);
            var wait = new WaitForSeconds(Mathf.Max(0.02f, interval));
            Debug.Log($"[DefenseWave] Wave {settingsManager.Wave + 1}: Phantom interval {interval}s, cap {maxAlive}.");
            while (DefenseCombatActive)
            {
                yield return wait;
                if (DefenseCombatActive && _activePhantoms.Count < maxAlive && SpawnFromCrystal())
                {
                    if (++_wavePhantomSpawns == 1)
                        LogWaveState("first Phantom spawned", "combat spawn timer", _originCrystals.Count);
                }
            }
        }

        private void StopTimedEnemies()
        {
            if (_phantomSpawnerCoroutine != null)
            {
                StopCoroutine(_phantomSpawnerCoroutine);
                _phantomSpawnerCoroutine = null;
            }
            foreach (var phantom in _activePhantoms.ToArray()) phantom.ReturnToPool();
            foreach (var instance in _activePhantos)
                if (instance != null) instance.ReturnFromDefense();
            _activePhantos.Clear();
        }

        internal void ToggleWaveTurretPlacement()
        {
            if (CanToggleWaveTurretPlacement)
                _waveTurretPlacementEnabled = !_waveTurretPlacementEnabled;
        }

        public bool TryRegisterWaveTurret(EctoBlasterRadar turret)
        {
            if (!CanPlaceWaveTurret || !turret.isActiveAndEnabled) return false;
            _waveTurrets.Add(turret);
            _remainingTurrets--;
            _waveTurretPlacementEnabled = false;
            UpdateRightHandHud();
            return true;
        }

        private void ClearWaveTurrets()
        {
            foreach (var turret in _waveTurrets)
            {
                if (turret == null) continue;
                turret.gameObject.SetActive(false);
                Destroy(turret.gameObject);
            }
            _waveTurrets.Clear();
        }

        private void ClearDefenseWave()
        {
            _waveTurretPlacementEnabled = false;
            StopTimedEnemies();
            foreach (var spawner in FindObjectsByType<EctoBlasterSpawner>(FindObjectsSortMode.None))
                if (spawner.gameObject.scene == gameObject.scene) spawner.ClearWavePreview();

            foreach (var trigger in FindObjectsByType<PolterblastTrigger>(FindObjectsSortMode.None))
                if (trigger.gameObject.scene == gameObject.scene) trigger.ClearWaveFire();

            ClearWaveTurrets();
            DestroyOriginCrystals();
            if (_waveChangeManager != null) _waveChangeManager.StopWaveTransition();

            var pool = global::Phanto.PoolManagerSingleton.Instance;
            foreach (var projectile in FindObjectsByType<Phanto.PhantoGooBall>(FindObjectsSortMode.None))
            {
                if (projectile.gameObject.scene != gameObject.scene) continue;
                if (pool != null) pool.Discard(projectile.gameObject);
                else Destroy(projectile.gameObject);
            }
            ClearSceneGoo();
            var soundManager = PhantoGooSfxManager.Instance;
            if (soundManager != null) soundManager.StopWaveEnemySounds();
        }

        private void ClearSceneGoo()
        {
            foreach (var goo in PhantoGoo.ActiveGoos.ToArray())
            {
                if (goo == null || goo.gameObject.scene != gameObject.scene) continue;
                goo.StopSfx();
                goo.Extinguish(false);
            }
        }

        private void InitializePhantomPool()
        {
            for (var i = 0; i < _spawnCount; i++)
                AddPooledPhantom();
        }

        private void AddPooledPhantom()
        {
            var phantom = Instantiate(phantomPrefab, Vector3.zero,
                Quaternion.AngleAxis(Random.Range(0.0f, 360.0f), Vector3.up));
            try
            {
                phantom.Initialize(this);
                ReturnToPool(phantom);
                _phantoms.Add(phantom);
            }
            catch
            {
                phantom.gameObject.SetActive(false);
                Destroy(phantom.gameObject);
                throw;
            }
        }

        private IEnumerator WarmDefensePools()
        {
            var poolStarted = Time.realtimeSinceStartupAsDouble;
            GameSceneLoading.Mark(gameObject.scene, "EnemyPoolWarmupStarted");
            // Let the placement card present before spawning any pooled objects.
            yield return null;
            try
            {
                Init();
            }
            catch (System.Exception error)
            {
                _defensePoolFailed = true;
                Debug.LogException(error, this);
            }
            if (_defensePoolFailed) yield break;
            yield return null;

            var countInFrame = 0;
            var batchStarted = Time.realtimeSinceStartupAsDouble;
            for (var i = 0; i < _spawnCount; i++)
            {
                try
                {
                    AddPooledPhantom();
                }
                catch (System.Exception error)
                {
                    _defensePoolFailed = true;
                    Debug.LogException(error, this);
                }
                if (_defensePoolFailed) yield break;

                countInFrame++;
                if (i + 1 < _spawnCount && (countInFrame >= DefensePoolBatchSize ||
                    Time.realtimeSinceStartupAsDouble - batchStarted >= DefensePoolFrameBudget))
                {
                    yield return null;
                    countInFrame = 0;
                    batchStarted = Time.realtimeSinceStartupAsDouble;
                }
            }
            _defensePoolReady = true;
            GameSceneLoading.Mark(gameObject.scene, "EnemyPoolReady", poolStarted);
        }

        private IEnumerator PlaceDefenseCrystal(List<Vector3> approachPoints)
        {
            const string placementPrompt = "請放置據點\n右手瞄準地面，按 A 確認";
            const string invalidPlacementPrompt = "請放置據點\n此位置無法放置據點";
            var head = CameraRig.Instance.CenterEyeAnchor;
            var prompt = CreateDefenseText("DefenseCrystalCanvas", head, new Vector2(1600f, 320f),
                48f, 88f, out _defenseCanvas);
            FrontUiDepth.PlaceHeadChild(_defenseCanvas.transform, OriginalPlacementPromptDepth, placementPromptScale);
            prompt.text = placementPrompt;

            GameObject previewRoot = null;
            MeshRenderer[] previewRenderers = null;
            // The original crystal textures contain baked green. Override both maps for the red preview.
            var invalidTint = new MaterialPropertyBlock();
            invalidTint.SetTexture("_MainTex", Texture2D.whiteTexture);
            invalidTint.SetTexture("_EmissionMap", Texture2D.blackTexture);
            invalidTint.SetColor("_Color", new Color(0.85f, 0.015f, 0.02f));
            invalidTint.SetColor("_RimColor", new Color(1f, 0.02f, 0.02f));

            var path = new NavMeshPath();
            var floor = _sceneRoom.FloorAnchor;
            var normal = floor.transform.forward;
            if (Vector3.Dot(normal, Vector3.up) < 0f) normal = -normal;
            var floorPlane = new Plane(normal, floor.transform.position);
            var crystalHeightOffset = GetRedCrystalFloorOffset(floorPlane, approachPoints) + placementPreviewHeightOffset;
            var navigationGeometry = new DefenseNavigationGeometry(tableCrystalPrefab, phantomPrefab);

            var hand = CameraRig.Instance.RightControllerAnchor;
            DefensePlacementStatus? previousStatus = null;
            Vector3? lastGroundPosition = null;
            // Require a fresh press after leaving the lobby or tutorial.
            yield return null;
            GameSceneLoading.PlacementReady(gameObject.scene);
            while (true)
            {
                if (_defensePoolFailed)
                {
                    if (previewRoot != null) Destroy(previewRoot);
                    yield break;
                }
                // Read input first, then validate the current aim. Cached positions are display-only.
                var confirmRequested = OVRInput.GetDown(OVRInput.RawButton.A, OVRInput.Controller.RTouch);
                var result = EvaluateDefensePosition(hand, floor, floorPlane, approachPoints, path, navigationGeometry,
                    crystalHeightOffset);
                var valid = result.Status == DefensePlacementStatus.Valid;
                if (result.GroundPosition.HasValue) lastGroundPosition = result.GroundPosition;

                if (lastGroundPosition is Vector3 anchor)
                {
                    var placementPosition = anchor + Vector3.up * crystalHeightOffset;
                    if (previewRoot == null)
                        previewRoot = CreateDefensePreview(placementPosition, out previewRenderers);
                    else
                        previewRoot.transform.position = placementPosition;
                }

                if (result.Status != previousStatus)
                {
                    if (previewRenderers != null)
                        foreach (var renderer in previewRenderers)
                            renderer.SetPropertyBlock(valid ? null : invalidTint);
                    prompt.text = valid ? placementPrompt : invalidPlacementPrompt;
                    LogDefensePlacement(result, floorPlane, previewRoot, previewRenderers, crystalHeightOffset);
                    previousStatus = result.Status;
                }

                if (confirmRequested && valid && result.GroundPosition is Vector3 floorPoint &&
                    result.NavPosition is Vector3 navigationTarget && _tableCrystalInstance == null)
                {
                    var placementStarted = Time.realtimeSinceStartupAsDouble;
                    GameSceneLoading.PlacementConfirmed(gameObject.scene);
                    var position = floorPoint + Vector3.up * crystalHeightOffset;
                    previewRoot.SetActive(false);
                    Destroy(previewRoot);
                    CrystalNavigationTarget = navigationTarget;
                    _defenseVerifiedSpawnPoint = result.VerifiedSpawnPoint;
                    _tableCrystalInstance = Instantiate(tableCrystalPrefab, position, Quaternion.identity, transform);
                    var modelBottom = GetCrystalModelBottom(_tableCrystalInstance.GetComponentsInChildren<MeshRenderer>());
                    Debug.Log($"[DefensePlacement] 據點成功放置。floor={floorPoint:F3}; crystal={position:F3}; " +
                              $"modelBottom={modelBottom:F3}; offset={crystalHeightOffset:F3}m; " +
                              $"navigation={CrystalNavigationTarget:F3}。", this);
                    // The project collision matrix excludes Projectile versus Default.
                    var projectileLayers = LayerMask.GetMask("Projectile");
                    foreach (var collider in _tableCrystalInstance.GetComponentsInChildren<Collider>())
                    {
                        collider.includeLayers |= projectileLayers;
                        collider.layerOverridePriority = Mathf.Max(1, collider.layerOverridePriority);
                    }
                    maximumHealth = Mathf.Max(1f, maximumHealth);
                    _defenseHealth = maximumHealth;
                    GameSceneLoading.Mark(gameObject.scene, "DefenseCrystalReady", placementStarted);
                    var hudStarted = Time.realtimeSinceStartupAsDouble;
                    _frontHudText = prompt;
                    FrontUiDepth.PlaceHeadChild(_defenseCanvas.transform, OriginalFrontHudDepth,
                        frontHudScale, frontHudVerticalOffset);
                    ((RectTransform)_defenseCanvas.transform).sizeDelta = new Vector2(1000f, 190f);
                    _frontHudText.fontSizeMin = 36f;
                    _frontHudText.fontSizeMax = 66f;
                    var canvas = _defenseCanvas.GetComponent<Canvas>();
                    canvas.overrideSorting = true;
                    canvas.sortingOrder = 1;
                    _rightHandHudText = CreateDefenseText("RightHandDefenseHud", hand, new Vector2(680f, 380f),
                        34f, 58f, out var handCanvasObject, applyForeground: false);
                    _rightHandHud = handCanvasObject.GetComponent<Canvas>();
                    _rightHandHud.overrideSorting = true;
                    _rightHandHud.sortingOrder = 2;
                    CreateScoreHud();
                    PositionRightHandHud(head);
                    _upgradeShop = gameObject.AddComponent<UpgradeShopUI>();
                    _upgradeShop.Initialize(this, defenseFont, FrontUiDepth.Metres, shopVerticalOffset, shopCanvasScale);
                    _upgradeShop.ShopOpenStateChanged += OnShopOpenStateChanged;
                    GameSceneLoading.Mark(gameObject.scene, "HudAndShopControllerReady", hudStarted);
                    yield break;
                }
                yield return null;
            }
        }

        private GameObject CreateDefensePreview(Vector3 position, out MeshRenderer[] renderers)
        {
            // Disable gameplay components before the preview enters the active hierarchy.
            var root = new GameObject("DefenseCrystalPreview");
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            root.SetActive(false);
            var preview = Instantiate(tableCrystalPrefab, root.transform);
            preview.CrystalChaseTarget.enabled = false;
            foreach (var collider in preview.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var line in preview.GetComponentsInChildren<LineRenderer>(true))
                line.enabled = false;
            renderers = preview.GetComponentsInChildren<MeshRenderer>(true);
            root.SetActive(true);
            return root;
        }

        private enum DefensePlacementStatus
        {
            NoFloorIntersection, OutsideFloor, AimBlocked, Obstructed, NoNavMesh, NavHeightMismatch,
            NavOutsideAttackRange, NavBlocked, NoPath, Valid
        }

        private struct DefensePlacementResult
        {
            public DefensePlacementStatus Status;
            public RaycastHit? MeshHit;
            public Vector3? GroundPosition;
            public Vector3? NavPosition;
            public Vector3? VerifiedSpawnPoint;
            public float? MeshHeight;
            public float? FootprintBottom;
            public Collider OccupiedBy;
            public RaycastHit? NavigationHit;
            public float NavHorizontalDifference;
            public float NavHeightDifference;
            public int PathAttempts;
            public NavMeshPathStatus? LastPathStatus;
        }

        private static float GetRedCrystalFloorOffset(Plane floor, List<Vector3> redSpawnCandidates)
        {
            if (redSpawnCandidates.Count == 0 || floor.normal.y <= 0f) return 0f;

            // Both crystal prefabs share the same mesh and vertical pivot. Compare red spawn origins
            // to the floor at their own horizontal coordinates, independent of the Phantom attack point.
            var offsets = new float[redSpawnCandidates.Count];
            for (var i = 0; i < offsets.Length; i++)
                offsets[i] = floor.GetDistanceToPoint(redSpawnCandidates[i]) / floor.normal.y;
            System.Array.Sort(offsets);
            return (offsets[(offsets.Length - 1) / 2] + offsets[offsets.Length / 2]) * 0.5f;
        }

        private static float? GetCrystalModelBottom(MeshRenderer[] renderers)
        {
            if (renderers == null || renderers.Length == 0) return null;
            var height = float.PositiveInfinity;
            foreach (var renderer in renderers) height = Mathf.Min(height, renderer.bounds.min.y);
            return height;
        }

        private readonly struct DefenseNavigationGeometry
        {
            public readonly Vector3 CrystalColliderOffset;
            public readonly float CrystalRadius;
            public readonly float CapsuleHalfSegment;
            public readonly float PhantomHeadHeight;
            public readonly float MeleeRange;
            public readonly float StoppingDistance;
            public readonly float AgentRadius;

            public DefenseNavigationGeometry(TableCrystal crystal, PhantomController phantom)
            {
                var capsule = crystal.GetComponentInChildren<CapsuleCollider>(true);
                var agent = phantom.GetComponent<NavMeshAgent>();
                CrystalColliderOffset = capsule.transform.TransformPoint(capsule.center) - crystal.transform.position;
                CrystalRadius = capsule.radius * Mathf.Max(capsule.transform.lossyScale.x, capsule.transform.lossyScale.z);
                CapsuleHalfSegment = Mathf.Max(0f, capsule.height * capsule.transform.lossyScale.y * 0.5f - CrystalRadius);
                PhantomHeadHeight = phantom.HeadPosition.y - phantom.transform.position.y;
                MeleeRange = phantom.GetComponent<PhantomBehaviour>().MeleeRange;
                StoppingDistance = agent.stoppingDistance;
                AgentRadius = agent.radius;
            }
        }

        private string GetDefensePlacementMessage(DefensePlacementResult result) => result.Status switch
        {
            DefensePlacementStatus.NoFloorIntersection => "未偵測到地板。",
            DefensePlacementStatus.OutsideFloor => "超出房間範圍或太靠近邊界。",
            DefensePlacementStatus.AimBlocked => "瞄準路徑被家具或牆壁擋住。",
            DefensePlacementStatus.Obstructed => "與障礙物重疊或空間不足。",
            DefensePlacementStatus.NoNavMesh => "找不到附近的 NavMesh。",
            DefensePlacementStatus.NavHeightMismatch =>
                $"NavMesh 高度差過大（{Mathf.Abs(result.NavHeightDifference):F2} m，容許 {placementNavMeshHeightTolerance:F2} m）。",
            DefensePlacementStatus.NavOutsideAttackRange => "導航目標超出敵人攻擊範圍。",
            DefensePlacementStatus.NavBlocked => "NavMesh 落點跨越障礙物或房間邊界。",
            DefensePlacementStatus.NoPath => "無有效敵人移動路徑。",
            DefensePlacementStatus.Valid => "預覽位置有效。",
            _ => throw new System.ArgumentOutOfRangeException(nameof(result), result.Status, null)
        };

        private DefensePlacementResult EvaluateDefensePosition(
            Transform hand, MRUKAnchor floor, Plane floorPlane, List<Vector3> approachPoints, NavMeshPath path,
            DefenseNavigationGeometry geometry, float crystalHeightOffset)
        {
            const float maxAimDistance = 20f;
            var ray = new Ray(hand.position, hand.forward);
            var result = new DefensePlacementResult { Status = DefensePlacementStatus.NoFloorIntersection };
            if (Physics.Raycast(ray, out var hit, maxAimDistance, SceneMeshLayerMask, QueryTriggerInteraction.Ignore))
            {
                result.MeshHit = hit;
                result.MeshHeight = floorPlane.GetDistanceToPoint(hit.point);
            }

            if (Vector3.Dot(ray.direction, floorPlane.normal) >= 0f ||
                !floorPlane.Raycast(ray, out var floorDistance) || floorDistance > maxAimDistance)
                return result;

            var ground = ray.GetPoint(floorDistance);
            result.GroundPosition = ground;
            var radius = placementCrystalRadius + placementObstacleClearance;
            if (!FitsFloorBoundary(floor, ground, radius))
            {
                result.Status = DefensePlacementStatus.OutsideFloor;
                return result;
            }

            if (result.MeshHit.HasValue && hit.distance < floorDistance &&
                (Mathf.Abs(result.MeshHeight.Value) > placementFloorTolerance ||
                 Vector3.Dot(hit.normal, floorPlane.normal) < 0.85f))
            {
                result.Status = DefensePlacementStatus.AimBlocked;
                return result;
            }

            var crystalPosition = ground + Vector3.up * crystalHeightOffset;
            var rotation = Quaternion.FromToRotation(Vector3.up, floorPlane.normal);
            var crystalBottom = floorPlane.GetDistanceToPoint(crystalPosition);
            var bottom = Mathf.Max(crystalBottom, GetFootprintFloorHeight(ground, floorPlane, radius, rotation) + 0.01f);
            result.FootprintBottom = bottom;
            var top = Mathf.Max(bottom + 0.01f, crystalBottom + placementCrystalHeight + placementObstacleClearance);
            var centerOffset = floorPlane.normal * ((top + bottom) * 0.5f);
            var halfExtents = new Vector3(radius, (top - bottom) * 0.5f, radius);
            if (Physics.OverlapBoxNonAlloc(ground + centerOffset, halfExtents, _defensePlacementOverlaps,
                    rotation, SceneMeshLayerMask, QueryTriggerInteraction.Ignore) > 0)
            {
                result.Status = DefensePlacementStatus.Obstructed;
                result.OccupiedBy = _defensePlacementOverlaps[0];
                return result;
            }

            return FindDefenseNavigationTarget(result, ground, crystalPosition, floor, approachPoints, path, geometry);
        }

        private float GetFootprintFloorHeight(Vector3 ground, Plane floorPlane, float radius, Quaternion rotation)
        {
            const float supportSkin = 0.01f;
            var probeHeight = placementFloorTolerance + supportSkin;
            System.Span<float> heights = stackalloc float[5];
            var count = 0;
            for (var i = 0; i < 5; i++)
            {
                var offset = i == 0 ? Vector3.zero : rotation * new Vector3(
                    i % 2 == 0 ? radius : -radius, 0f, i <= 2 ? radius : -radius);
                if (!Physics.Raycast(ground + offset + floorPlane.normal * probeHeight, -floorPlane.normal,
                        out var hit, probeHeight * 2f, SceneMeshLayerMask, QueryTriggerInteraction.Ignore))
                    continue;
                var height = floorPlane.GetDistanceToPoint(hit.point);
                if (Mathf.Abs(height) > placementFloorTolerance ||
                    Vector3.Dot(hit.normal, floorPlane.normal) < 0.85f) continue;

                var index = count++;
                while (index > 0 && heights[index - 1] > height)
                {
                    heights[index] = heights[index - 1];
                    index--;
                }
                heights[index] = height;
            }
            // A lone upward-facing mesh hit can be a chair foot, so require agreement across the footprint.
            if (count < 3) return 0f;
            var median = heights[(count - 1) / 2];
            return heights[count - 1] - median <= supportSkin ? heights[count - 1] : median;
        }

        private DefensePlacementResult FindDefenseNavigationTarget(DefensePlacementResult result, Vector3 ground,
            Vector3 crystalPosition, MRUKAnchor floor, List<Vector3> approachPoints, NavMeshPath path,
            DefenseNavigationGeometry geometry)
        {
            const int ringSamples = 8;
            const int probeCount = ringSamples * 2 + 1;
            var preferredDistance = geometry.CrystalRadius + geometry.MeleeRange * 0.4f;
            var closeDistance = geometry.CrystalRadius + geometry.MeleeRange * 0.1f;
            var colliderCenter = crystalPosition + geometry.CrystalColliderOffset;
            var crystalCenterOnGround = new Vector3(colliderCenter.x, ground.y, colliderCenter.z);
            var floorTransform = floor.transform;
            var minDistanceSquared = minRedCrystalDefenseDistance * minRedCrystalDefenseDistance;
            var best = result;
            best.Status = DefensePlacementStatus.NoNavMesh;
            System.Span<Vector3> visited = stackalloc Vector3[probeCount];
            var count = 0;

            for (var i = 0; i < probeCount; i++)
            {
                var angle = (i % ringSamples) * (2f * Mathf.PI / ringSamples);
                var distance = i < ringSamples ? preferredDistance : closeDistance;
                var offset = i == probeCount - 1 ? Vector3.zero :
                    new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (!NavMesh.SamplePosition(crystalCenterOnGround + offset, out var sample,
                        placementNavMeshSampleDistance, FloorAreaMask))
                    continue;
                var navigationPoint = sample.position;
                var duplicate = false;
                for (var j = 0; j < count; j++)
                    if ((visited[j] - navigationPoint).sqrMagnitude < 0.000001f) duplicate = true;
                if (duplicate) continue;
                visited[count++] = navigationPoint;

                var candidate = result;
                candidate.NavPosition = navigationPoint;
                var delta = navigationPoint - ground;
                var local = floorTransform.InverseTransformPoint(navigationPoint);
                var floorPoint = floorTransform.TransformPoint(new Vector3(local.x, local.y, 0f));
                candidate.NavHeightDifference = navigationPoint.y - floorPoint.y;
                candidate.NavHorizontalDifference = new Vector2(delta.x, delta.z).magnitude;
                candidate.Status = CheckDefenseNavigationCandidate(ref candidate, navigationPoint, crystalPosition,
                    colliderCenter, floor, approachPoints, path, minDistanceSquared, geometry);
                if (candidate.Status == DefensePlacementStatus.Valid) return candidate;
                if (candidate.Status > best.Status) best = candidate;
            }
            return best;
        }

        private DefensePlacementStatus CheckDefenseNavigationCandidate(ref DefensePlacementResult result,
            Vector3 candidate, Vector3 crystalPosition, Vector3 colliderCenter, MRUKAnchor floor,
            List<Vector3> approachPoints, NavMeshPath path, float minDistanceSquared, DefenseNavigationGeometry geometry)
        {
            if (Mathf.Abs(result.NavHeightDifference) > placementNavMeshHeightTolerance)
                return DefensePlacementStatus.NavHeightMismatch;

            var head = candidate + Vector3.up * geometry.PhantomHeadHeight;
            var axisPoint = colliderCenter + Vector3.up *
                Mathf.Clamp(head.y - colliderCenter.y, -geometry.CapsuleHalfSegment, geometry.CapsuleHalfSegment);
            var toHead = head - axisPoint;
            var horizontal = Vector3.ProjectOnPlane(candidate - colliderCenter, Vector3.up).magnitude;
            if (horizontal < geometry.CrystalRadius ||
                horizontal > geometry.CrystalRadius + geometry.MeleeRange ||
                toHead.magnitude - geometry.CrystalRadius + geometry.StoppingDistance > geometry.MeleeRange)
                return DefensePlacementStatus.NavOutsideAttackRange;

            var floorProjection = new Plane(floor.transform.forward, floor.transform.position).ClosestPointOnPlane(candidate);
            if (!FitsFloorBoundary(floor, floorProjection, geometry.AgentRadius)) return DefensePlacementStatus.NavBlocked;

            var surface = axisPoint + toHead.normalized * geometry.CrystalRadius;
            var torsoOffset = Vector3.up * (geometry.PhantomHeadHeight * 0.5f);
            if (Physics.Linecast(head, surface, out var hit, SceneMeshLayerMask, QueryTriggerInteraction.Ignore) ||
                Physics.Linecast(candidate + torsoOffset, crystalPosition + torsoOffset, out hit,
                    SceneMeshLayerMask, QueryTriggerInteraction.Ignore))
            {
                result.NavigationHit = hit;
                return DefensePlacementStatus.NavBlocked;
            }

            foreach (var approach in approachPoints)
            {
                if ((approach - crystalPosition).sqrMagnitude < minDistanceSquared) continue;
                result.PathAttempts++;
                var calculated = NavMesh.CalculatePath(approach, candidate, NavMesh.AllAreas, path);
                result.LastPathStatus = calculated ? path.status : NavMeshPathStatus.PathInvalid;
                if (result.LastPathStatus != NavMeshPathStatus.PathComplete) continue;
                result.VerifiedSpawnPoint = approach;
                return DefensePlacementStatus.Valid;
            }
            return DefensePlacementStatus.NoPath;
        }

        private static bool FitsFloorBoundary(MRUKAnchor floor, Vector3 position, float clearance)
        {
            var boundary = floor.PlaneBoundary2D;
            var floorTransform = floor.transform;
            if (!SceneQuery.PointInPolygon2D(boundary, floorTransform.InverseTransformPoint(position))) return false;

            var clearanceSquared = clearance * clearance;
            var start = floorTransform.TransformPoint(boundary[boundary.Count - 1]);
            foreach (var vertex in boundary)
            {
                var end = floorTransform.TransformPoint(vertex);
                var edge = end - start;
                if (edge.sqrMagnitude > 0.000001f)
                {
                    var t = Mathf.Clamp01(Vector3.Dot(position - start, edge) / edge.sqrMagnitude);
                    if ((position - (start + t * edge)).sqrMagnitude < clearanceSquared) return false;
                }
                start = end;
            }
            return true;
        }

        private List<Vector3> GetDefenseApproachPoints(MRUKAnchor floor)
        {
            var ceiling = _sceneRoom.CeilingAnchor.transform;
            var ceilingPlane = new Plane(ceiling.forward, ceiling.position);
            var points = new List<Vector3>();
            var uniquePoints = new HashSet<Vector3>();

            void AddFloorCandidate(Vector3 candidate, float snapDistance)
            {
                if (!NavMesh.SamplePosition(candidate, out var sample, snapDistance, FloorAreaMask) ||
                    !uniquePoints.Add(sample.position)) return;
                var local = floor.transform.InverseTransformPoint(sample.position);
                if (IsOpenRedCrystalFloorPoint(sample.position, local, floor, ceilingPlane))
                    points.Add(sample.position);
            }

            foreach (var triangle in _navMeshGenerator.GetRoomFloorTriangles())
            {
                AddFloorCandidate(triangle.center, 0.12f);
                if (triangle.IsBorder) AddFloorCandidate(triangle.FurthestVert(floor.transform.position), 0.12f);
            }
            foreach (var corner in floor.PlaneBoundary2D)
                AddFloorCandidate(floor.transform.TransformPoint(corner), 1f);
            Debug.Log($"[DefensePlacement] Room {_sceneRoom.name}: {points.Count} usable red crystal candidates.", this);
            return points;
        }

        private bool IsOpenRedCrystalFloorPoint(Vector3 point, Vector3 local, MRUKAnchor floor, Plane ceiling)
        {
            var floorPoint = floor.transform.TransformPoint(new Vector3(local.x, local.y, 0f));
            return Mathf.Abs(point.y - floorPoint.y) <= placementNavMeshHeightTolerance &&
                   SceneQuery.PointInPolygon2D(floor.PlaneBoundary2D, local) &&
                   (SceneQuery.VerifyPointIsOpen(floorPoint, ceiling, SceneMeshLayerMask) ||
                    SceneQuery.VerifyPointIsOpen(point, ceiling, SceneMeshLayerMask)) &&
                   !Physics.CheckCapsule(point + Vector3.up * 0.18f, point + Vector3.up * 0.85f, 0.15f,
                       SceneMeshLayerMask, QueryTriggerInteraction.Ignore);
        }

        private void LogDefensePlacement(DefensePlacementResult result, Plane floorPlane, GameObject preview,
            MeshRenderer[] renderers, float crystalHeightOffset)
        {
            string FormatPoint(Vector3? point) => point?.ToString("F3") ?? "none";
            string FormatCollider(Collider hit) => hit != null
                ? $"{hit.name} ({LayerMask.LayerToName(hit.gameObject.layer)})" : "none";
            string FormatHit(RaycastHit? hit) => hit is RaycastHit value
                ? $"{FormatCollider(value.collider)}, point={value.point:F3}, normal={value.normal:F3}" : "none";
            var widerProbe = string.Empty;
            if (result.Status == DefensePlacementStatus.NoNavMesh && placementNavMeshSampleDistance < 0.30f &&
                result.GroundPosition is Vector3 ground)
            {
                var found = NavMesh.SamplePosition(ground, out var diagnosticSample, 0.30f, FloorAreaMask);
                widerProbe = found
                    ? $", 0.30m diagnostic hit={diagnosticSample.position:F3}, delta={diagnosticSample.position - ground:F3} (unvalidated)"
                    : ", 0.30m diagnostic found no floor NavMesh";
            }

            var heightProbe = "not available";
            if (result.NavPosition is Vector3 nav && floorPlane.normal.y > 0.85f)
            {
                // Compare all heights at the NavMesh sample's horizontal coordinates.
                var anchorY = nav.y - floorPlane.GetDistanceToPoint(nav) / floorPlane.normal.y;
                var probeHeight = placementNavMeshHeightTolerance + 0.02f;
                var origin = new Vector3(nav.x, anchorY + probeHeight, nav.z);
                heightProbe = $"anchorY={anchorY:F3}, navY={nav.y:F3}";
                if (Physics.Raycast(origin, Vector3.down, out var surface, probeHeight * 2f,
                        SceneMeshLayerMask, QueryTriggerInteraction.Ignore) &&
                    Vector3.Dot(surface.normal, floorPlane.normal) >= 0.85f)
                {
                    heightProbe += $", meshY={surface.point.y:F3}, mesh-anchor={surface.point.y - anchorY:F3}m, " +
                                   $"nav-mesh={nav.y - surface.point.y:F3}m";
                }
                else
                {
                    heightProbe += ", upward-facing mesh surface not found";
                }
            }

            Debug.Log($"[DefensePlacement] {GetDefensePlacementMessage(result)} reason={result.Status}; " +
                      $"valid={result.Status == DefensePlacementStatus.Valid}; mesh={FormatHit(result.MeshHit)}, " +
                      $"meshHeight={result.MeshHeight:F3}m; " +
                      $"floor={FormatPoint(result.GroundPosition)}; NavMesh={FormatPoint(result.NavPosition)}, " +
                      $"range={placementNavMeshSampleDistance:F2}m, horizontal={result.NavHorizontalDifference:F3}m, " +
                      $"height={result.NavHeightDifference:F3}m, tolerance={placementNavMeshHeightTolerance:F2}m" +
                      $"{widerProbe}; same-XZ height probe: {heightProbe}; " +
                      $"occupiedBy={FormatCollider(result.OccupiedBy)}, footprintBottom={result.FootprintBottom:F3}m; " +
                      $"navigationObstacle={FormatHit(result.NavigationHit)}; " +
                      $"paths={result.PathAttempts}, status={result.LastPathStatus?.ToString() ?? "not checked"}; " +
                      $"preview={(preview != null ? preview.transform.position.ToString("F3") : "hidden")}, " +
                      $"modelBottom={GetCrystalModelBottom(renderers):F3}, " +
                      $"redFloorOffset={crystalHeightOffset - placementPreviewHeightOffset:F3}m, " +
                      $"offset={crystalHeightOffset:F3}m.", this);
        }

        private TextMeshProUGUI CreateDefenseText(string name, Transform parent, Vector2 size,
            float minFontSize, float maxFontSize, out GameObject canvasObject, bool applyForeground = true)
        {
            canvasObject = new GameObject(name,
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(parent, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = size;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10f;

            var panelObject = new GameObject("CountdownPanel",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panelObject.transform.SetParent(canvasObject.transform, false);
            var panelRect = panelObject.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            panelObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, RightHandUiPanelOpacity);

            var textObject = new GameObject("DefenseCrystalText",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(panelObject.transform, false);
            var textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(24f, 12f);
            textRect.offsetMax = new Vector2(-24f, -12f);

            var countdownText = textObject.GetComponent<TextMeshProUGUI>();
            var resolvedFont = defenseFont != null
                ? defenseFont
                : FindAnyObjectByType<TMP_Text>()?.font;
            if (resolvedFont != null)
            {
                countdownText.font = resolvedFont;
            }
            countdownText.fontSize = maxFontSize;
            countdownText.alignment = TextAlignmentOptions.Center;
            countdownText.color = Color.white;
            countdownText.enableAutoSizing = true;
            countdownText.fontSizeMin = minFontSize;
            countdownText.fontSizeMax = maxFontSize;

            if (applyForeground) MRForegroundUI.Apply(canvasObject);
            return countdownText;
        }

        private void CreateScoreHud()
        {
            var hand = _rightHandHud.transform;
            var gold = new Color32(255, 211, 91, 255);
            _handPointsText = CreateScoreLabel(hand, "AvailablePoints", handPointsPosition,
                new Vector2(520f, 128f), 36f, Color.white);
            _killRewardText = CreateScoreLabel(hand, "KillReward", killRewardPosition,
                new Vector2(420f, 60f), 42f, new Color32(120, 255, 150, 255));
            var frontHud = (RectTransform)_defenseCanvas.transform;
            var waveRewardSize = new Vector2(780f, 64f);
            var waveRewardPosition = Vector2.down * (frontHud.rect.height * 0.5f + waveRewardGap +
                                                     waveRewardSize.y * 0.5f);
            _waveRewardText = CreateScoreLabel(frontHud, "WaveReward", waveRewardPosition, waveRewardSize, 44f, gold);
            _killRewardText.transform.parent.gameObject.SetActive(false);
            _waveRewardText.transform.parent.gameObject.SetActive(false);
            MRForegroundUI.Apply(hand.gameObject);
            MRForegroundUI.Apply(_waveRewardText.transform.parent.gameObject);
            BindScoreRewards(Score);
            _handPointsBinding.Bind(Score, ShowHandPoints);
        }

        private TextMeshProUGUI CreateScoreLabel(Transform parent, string name, Vector2 position,
            Vector2 size, float fontSize, Color color)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = panel.GetComponent<Image>();
            image.color = new Color(0f, 0f, 0f, RightHandUiPanelOpacity);
            image.raycastTarget = false;

            var label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            label.rectTransform.SetParent(rect, false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            label.font = _rightHandHudText.font;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private void ShowHandPoints(int available) =>
            _handPointsText.text = $"可用點數\n<color=#FFD35B><size=52>{available}</size></color>";

        private void BindScoreRewards(ScoreManager score)
        {
            if (_rewardScore == score) return;
            if (_rewardScore != null) _rewardScore.OnRewardGranted -= ShowScoreReward;
            _rewardScore = score;
            if (_rewardScore != null) _rewardScore.OnRewardGranted += ShowScoreReward;
        }

        private void ShowScoreReward(ScoreManager.RewardKind kind, int points, int wave)
        {
            if (!ShowDefenseEquipment || !HasControllerFocus) return;
            var now = Time.unscaledTimeAsDouble;
            if (kind == ScoreManager.RewardKind.WaveSurvival)
            {
                _waveRewardText.text = $"第{wave}波生存獎勵 +{points} 點";
                _waveRewardUntil = now + waveRewardSeconds;
                _waveRewardText.transform.parent.gameObject.SetActive(true);
            }
            else
            {
                _displayedKillReward = (now < _killRewardUntil ? _displayedKillReward : 0) + points;
                _killRewardText.text = $"+{_displayedKillReward} 點";
                _killRewardUntil = now + killRewardSeconds;
                var panel = _killRewardText.transform.parent.gameObject;
                if (!panel.activeSelf) panel.SetActive(true);
            }
        }

        private void ExpireScoreRewards(double now)
        {
            if (_killRewardUntil > 0 && now >= _killRewardUntil)
            {
                _killRewardUntil = 0;
                _displayedKillReward = 0;
                if (_killRewardText != null) _killRewardText.transform.parent.gameObject.SetActive(false);
            }
            if (_waveRewardUntil > 0 && now >= _waveRewardUntil)
            {
                _waveRewardUntil = 0;
                if (_waveRewardText != null) _waveRewardText.transform.parent.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (_roomSetupErrorCanvas != null && _roomSetupErrorCanvas.activeSelf)
                FrontUiDepth.PlaceHeadChild(_roomSetupErrorCanvas.transform, OriginalPlacementPromptDepth,
                    placementPromptScale * roomSetupErrorScaleMultiplier);
            if (_defenseCanvas != null && _defenseCanvas.activeSelf)
            {
                if (_frontHudText != null)
                    FrontUiDepth.PlaceHeadChild(_defenseCanvas.transform, OriginalFrontHudDepth,
                        frontHudScale, frontHudVerticalOffset);
                else
                    FrontUiDepth.PlaceHeadChild(_defenseCanvas.transform, OriginalPlacementPromptDepth,
                        placementPromptScale);
            }

            if (_rightHandHud == null && _defenseWarningUI == null) return;
            RefreshRightHandHudVisibility();
            if (_killRewardUntil > 0 || _waveRewardUntil > 0) ExpireScoreRewards(Time.unscaledTimeAsDouble);
            if (_rightHandHud != null && _rightHandHud.isActiveAndEnabled && CameraRig.Instance != null)
                PositionRightHandHud(CameraRig.Instance.CenterEyeAnchor);
        }

        private void OnShopOpenStateChanged(bool isOpen)
        {
            _shopInputFrame = Time.frameCount;
            if (isOpen) _waveTurretPlacementEnabled = false;
            if (_playerWeapon != null) _playerWeapon.OnShopStateChanged();
            RefreshRightHandHudVisibility();
        }

        private void RefreshDefenseEquipment()
        {
            if (_playerWeapon != null) _playerWeapon.RefreshVisibility();
            RefreshRightHandHudVisibility();
        }

        private void RefreshRightHandHudVisibility()
        {
            var visible = ShowDefenseEquipment && HasControllerFocus;
            if (_rightHandHud != null && _rightHandHud.gameObject.activeSelf != visible)
            {
                _rightHandHud.gameObject.SetActive(visible);
                if (visible) _handPointsBinding.Bind(Score, ShowHandPoints);
                else _handPointsBinding.Unbind();
            }
            if (!visible && (_killRewardUntil > 0 || _waveRewardUntil > 0))
                ExpireScoreRewards(double.PositiveInfinity);
            if (_defenseWarningUI != null)
                _defenseWarningUI.SetDefenseHealthWarning(visible ? _defenseHealth : 0f, maximumHealth);
        }

        public int GetUpgradeLevel(UpgradeShopUI.UpgradeTarget target, UpgradeShopUI.UpgradeStat stat) =>
            _formalUpgrades?.GetLevel(target, stat) ?? 0;

        internal bool LogCombatUpgrades => logCombatUpgrades;

        internal float GetCombatUpgradeBonus(UpgradeShopUI.UpgradeTarget target, UpgradeShopUI.UpgradeStat stat)
        {
            if (!UsesDefenseCrystal || SimulatesShopUpgrades || !ShopUpgradeTransactions.IsValid(target, stat))
                return 0f;

            var perLevel = stat == UpgradeShopUI.UpgradeStat.Damage ? damageBonusPerLevel : fireRateBonusPerLevel;
            return CombatUpgradeMath.Bonus(GetUpgradeLevel(target, stat), perLevel);
        }

        public bool IsUpgradeMaxLevel(UpgradeShopUI.UpgradeTarget target, UpgradeShopUI.UpgradeStat stat) =>
            GetUpgradeLevel(target, stat) >= MaxUpgradeLevel;

        public bool TryGetNextUpgradePrice(UpgradeShopUI.UpgradeTarget target,
            UpgradeShopUI.UpgradeStat stat, out int price)
        {
            price = 0;
            return _formalUpgrades != null && _formalUpgrades.TryGetNextPrice(target, stat, out price);
        }

        public UpgradePurchaseStatus GetFormalUpgradeStatus(UpgradeShopUI.UpgradeTarget target,
            UpgradeShopUI.UpgradeStat stat)
        {
            var gate = GetUpgradeShopGate();
            if (gate != UpgradePurchaseStatus.Ready) return gate;
            if (SimulatesShopUpgrades) return UpgradePurchaseStatus.MatchUnavailable;
            return _formalUpgrades?.GetStatus(target, stat, out _) ?? UpgradePurchaseStatus.ScoreUnavailable;
        }

        private UpgradePurchaseStatus GetUpgradeShopGate(bool requireOpen = true)
        {
            if (!UsesDefenseCrystal || !isActiveAndEnabled || _gameEnded)
                return UpgradePurchaseStatus.MatchUnavailable;
            if (!_roomSetupReady || _tableCrystalInstance == null) return UpgradePurchaseStatus.PlacementRequired;
            if (!_started) return UpgradePurchaseStatus.MatchUnavailable;
            if (_defenseWavePhase != DefenseWavePhase.Preparing) return UpgradePurchaseStatus.NotPreparing;
            if (!PreparationOpen) return UpgradePurchaseStatus.PreparationEnded;
            if (!HasControllerFocus || (requireOpen &&
                (_upgradeShop == null || !_upgradeShop.isActiveAndEnabled || !_upgradeShop.IsOpen)))
                return UpgradePurchaseStatus.ShopClosed;
            return UpgradePurchaseStatus.Ready;
        }

        internal int GetShopUpgradeLevel(UpgradeShopUI.UpgradeTarget target, UpgradeShopUI.UpgradeStat stat) =>
            SimulatesShopUpgrades ? _simulatedUpgradeLevels[(int)target, (int)stat] : GetUpgradeLevel(target, stat);

        internal bool CanRequestShopUpgrade(UpgradeShopUI.UpgradeTarget target, UpgradeShopUI.UpgradeStat stat) =>
            SimulatesShopUpgrades
                ? GetUpgradeShopGate() == UpgradePurchaseStatus.Ready &&
                  ShopUpgradeTransactions.IsValid(target, stat) && GetShopUpgradeLevel(target, stat) < MaxUpgradeLevel
                : GetFormalUpgradeStatus(target, stat) == UpgradePurchaseStatus.Ready;

        internal UpgradePurchaseStatus RequestShopUpgrade(UpgradeShopUI.UpgradeTarget target, UpgradeShopUI.UpgradeStat stat)
        {
            if (!SimulatesShopUpgrades) return AuthorizeUpgradePurchase(target, stat);
            var gate = GetUpgradeShopGate();
            if (gate != UpgradePurchaseStatus.Ready) return gate;
            if (!ShopUpgradeTransactions.IsValid(target, stat)) return UpgradePurchaseStatus.InvalidItem;
            if (GetShopUpgradeLevel(target, stat) >= MaxUpgradeLevel) return UpgradePurchaseStatus.MaxLevel;
            if (_lastUpgradeFrame == Time.frameCount) return UpgradePurchaseStatus.DuplicateRequest;
            _lastUpgradeFrame = Time.frameCount;
            _simulatedUpgradeLevels[(int)target, (int)stat]++;
            return UpgradePurchaseStatus.Success;
        }

        private UpgradePurchaseStatus AuthorizeUpgradePurchase(UpgradeShopUI.UpgradeTarget target,
            UpgradeShopUI.UpgradeStat stat)
        {
            var status = GetFormalUpgradeStatus(target, stat);
            if (status != UpgradePurchaseStatus.Ready) return status;
            return _formalUpgrades.TryPurchase(target, stat, Time.frameCount, FormalUpgradePurchased, ReportUpgradeError);
        }

        private void ReportUpgradeError(System.Exception error) => Debug.LogException(error, this);

        internal UpgradePurchaseStatus GetDefenseHealStatus()
        {
            var gate = GetUpgradeShopGate();
            if (gate != UpgradePurchaseStatus.Ready) return gate;
            if (SimulatesShopUpgrades) return UpgradePurchaseStatus.HealingUnavailable;
            return _formalUpgrades?.GetHealStatus(DefenseHealing, _defenseHealth, maximumHealth, out _) ??
                   UpgradePurchaseStatus.ScoreUnavailable;
        }

        internal UpgradePurchaseStatus AuthorizeDefenseHealPurchase(out float actualHeal)
        {
            actualHeal = 0f;
            var status = GetDefenseHealStatus();
            if (status != UpgradePurchaseStatus.Ready) return status;
            status = _formalUpgrades.TryHeal(DefenseHealing, ref _defenseHealth, maximumHealth, Time.frameCount,
                out actualHeal, ReportUpgradeError);
            if (status == UpgradePurchaseStatus.Success)
            {
                UpdateRightHandHud();
                RefreshRightHandHudVisibility();
            }
            return status;
        }

        private void PositionRightHandHud(Transform head)
        {
            var card = _rightHandHud.transform;
            var scale = Vector3.one * rightHandHudScale;
            if (!card.localPosition.Equals(rightHandHudOffset)) card.localPosition = rightHandHudOffset;
            if (!card.localScale.Equals(scale)) card.localScale = scale;
            var awayFromEye = card.position - head.position;
            var facing = Vector3.Cross(awayFromEye, head.up).sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(awayFromEye, head.up)
                : head.rotation;
            card.rotation = facing * Quaternion.Euler(rightHandHudRotation);
        }

        private void UpdateRightHandHud()
        {
            if (_rightHandHudText == null) return;
            var quota = _remainingTurrets == 0
                ? $"<color=#FF5C5C>0 / {_turretLimit}\n本波砲台放置額度已用完</color>"
                : $"{_remainingTurrets} / {_turretLimit}";
            _rightHandHudText.text = $"據點生命值\n{Mathf.CeilToInt(_defenseHealth)} / {Mathf.CeilToInt(maximumHealth)} HP\n" +
                $"剩餘砲台\n{quota}";
        }

        public void DamageDefenseCrystal(CrystalChaseTarget target, bool fromPhanto)
        {
            if (!AcceptsDefenseDamage || target == null || target != DefenseTarget) return;
            var previousHealth = _defenseHealth;
            var balance = settingsManager.gameplaySettings.CurrentDefenseBalance;
            var damage = fromPhanto ? (balance?.flyingAttackDamage ?? phantoDamage) :
                (balance?.groundAttackDamage ?? phantomDamage);
            _defenseHealth = Mathf.Clamp(_defenseHealth - damage, 0f, maximumHealth);
            UpdateRightHandHud();
            RefreshRightHandHudVisibility();
            if (fromPhanto) Debug.Log($"[DefenseCrystal] Phanto hit: {previousHealth} -> {_defenseHealth} HP.", this);
            if (_defenseHealth <= 0f)
                EndDefenseGame(false, fromPhanto ? "Phanto hit depleted defense HP" : "Phantom hit depleted defense HP");
        }

        internal ScoreManager.KillSource? GetEligibleKillSource(GameObject damageSource)
        {
            if (!AcceptsDefenseDamage || damageSource == null ||
                damageSource.scene != gameObject.scene ||
                !PolterblastTrigger.TryGetPolterblaster(damageSource, out var weapon) || weapon == null)
                return null;

            return weapon.IsTurretWeapon ? ScoreManager.KillSource.Turret : ScoreManager.KillSource.Player;
        }

        private void UpdateDefenseHud(bool force = false)
        {
            var seconds = Mathf.Max(0, Mathf.CeilToInt((float)(_waveDeadline - Time.timeAsDouble)));
            if (!force && seconds == _displayedWaveSeconds) return;
            _displayedWaveSeconds = seconds;
            var label = _defenseWavePhase == DefenseWavePhase.Preparing ? "準備階段" : "戰鬥剩餘時間";
            _frontHudText.text = $"{label} {seconds / 60:00}:{seconds % 60:00}\n敵方水晶 {_originCrystals.Count}";
        }

        private void EndDefenseGame(bool won, string source)
        {
            if (_gameEnded)
            {
                Debug.Log($"[GameEnd] ignored duplicate outcome; wave={settingsManager.Wave + 1}, source={source}.", this);
                return;
            }
            if (!_started || (won ? !_allDefenseWavesCompleted || _defenseHealth <= 0f : _defenseHealth > 0f))
                return;

            _gameEnded = true;
            _started = false;
            _scoreWriter?.FinalizeScore();
            CaptureMatchResult(won);
            if (_upgradeShop != null) _upgradeShop.SetOpen(false);
            System.Array.Clear(_simulatedUpgradeLevels, 0, _simulatedUpgradeLevels.Length);
            RefreshDefenseEquipment();
            LogWaveState(won ? "victory" : "defeat", source, _originCrystals.Count);
            _defenseWavePhase = DefenseWavePhase.Ending;
            StopDefenseWaveRoutine();
            ClearDefenseWave();
            if (_defenseCanvas != null) _defenseCanvas.SetActive(false);
            if (_rightHandHud != null) _rightHandHud.gameObject.SetActive(false);
            Debug.Log($"[GameEnd] wave={settingsManager.Wave + 1}, ended={_gameEnded}, won={won}, " +
                      $"waveTimerStopped={_defenseWaveRoutine == null}, spawnStopped={_phantomSpawnerCoroutine == null}, " +
                      $"nextWaveBlocked={!_started}, placement={_waveTurretPlacementEnabled}, source={source}.", this);
            SaveMatchResult();
            _gameplayManager.PublishOutcome(won);
        }

        private void CaptureMatchResult(bool won)
        {
            if (Result != null || Score == null || !Score.IsScoreFinalized || _matchId == System.Guid.Empty ||
                _tableCrystalInstance == null || string.IsNullOrEmpty(_scoreRuleset))
                return;

            Result = new MatchResult(_matchId, won, Score, settingsManager.gameplaySettings.MaxWaves,
                _defenseHealth, maximumHealth,
                GetUpgradeLevel(UpgradeShopUI.UpgradeTarget.Weapon, UpgradeShopUI.UpgradeStat.Damage),
                GetUpgradeLevel(UpgradeShopUI.UpgradeTarget.Weapon, UpgradeShopUI.UpgradeStat.FireRate),
                GetUpgradeLevel(UpgradeShopUI.UpgradeTarget.Turret, UpgradeShopUI.UpgradeStat.Damage),
                GetUpgradeLevel(UpgradeShopUI.UpgradeTarget.Turret, UpgradeShopUI.UpgradeStat.FireRate),
                System.DateTimeOffset.UtcNow, _scoreRuleset);
            if (!Result.HasConsistentScore)
                Debug.LogError($"[MatchResult] Inconsistent score for {_matchId}: total={Result.TotalScore}, " +
                               $"initial={Result.InitialPoints}, available={Result.AvailablePoints}, " +
                               $"spent={Result.TotalSpentPoints}, " +
                               $"kill={Result.KillRewardPoints}, wave={Result.WaveRewardPoints}.", this);
        }

        private void SaveMatchResult()
        {
            if (Result == null || ResultStanding != null) return;
            var board = new ScoreLeaderboard(key => PlayerPrefs.GetString(key, string.Empty),
                SaveLeaderboardPreference, message => Debug.LogWarning(message, this));
            ResultStanding = board.Record(Result, _canRankMatch);
            if (logMatchResults)
            {
                Debug.Log($"[MatchResult] {Result.MatchId} Victory={Result.IsVictory} " +
                          $"Waves={Result.CompletedWaves}/{Result.TotalWaves} Ground={Result.GroundEnemyKills} " +
                          $"Flying={Result.FlyingEnemyKills} KillReward={Result.KillRewardPoints} " +
                          $"WaveReward={Result.WaveRewardPoints} Total={Result.TotalScore} " +
                          $"Available={Result.AvailablePoints} Spent={Result.TotalSpentPoints} " +
                          $"DefenseHP={Result.RemainingDefenseHP}/{Result.MaxDefenseHP}", this);
                Debug.Log($"[Leaderboard] Status={ResultStanding.Status} Rank={ResultStanding.Rank}", this);
            }
        }

        private static void SaveLeaderboardPreference(string key, string value)
        {
            var hadPrevious = PlayerPrefs.HasKey(key);
            var previous = PlayerPrefs.GetString(key, string.Empty);
            PlayerPrefs.SetString(key, value);
            try
            {
                PlayerPrefs.Save();
            }
            catch
            {
                if (hadPrevious) PlayerPrefs.SetString(key, previous);
                else PlayerPrefs.DeleteKey(key);
                throw;
            }
        }

        protected virtual void OnEnable()
        {
            if (!UsesDefenseCrystal)
            {
                _targetSpawnerCoroutine = StartCoroutine(TargetSpawner());
                _phantomSpawnerCoroutine = StartCoroutine(PhantomSpawner());
                SceneBoundsChecker.WorldAligned += OnWorldAligned;
            }

            settingsManager.OnWaveAdvance += OnWaveAdvance;

        }

        private void OnDisable()
        {
            if (UsesDefenseCrystal)
            {
                _handPointsBinding.Unbind();
                BindScoreRewards(null);
                _scoreWriter?.Close();
                AbandonRoomSetup();
                if (_upgradeShop != null) _upgradeShop.SetOpen(false);
                FormalUpgradePurchased = null;
                System.Array.Clear(_simulatedUpgradeLevels, 0, _simulatedUpgradeLevels.Length);
                _lastUpgradeFrame = -1;
                RefreshDefenseEquipment();
            }
            StopDefenseWaveRoutine();
            if (UsesDefenseCrystal && _started && !_gameEnded)
            {
                _defenseWavePhase = DefenseWavePhase.Ending;
                _started = false;
                ClearDefenseWave();
            }
            if (_targetSpawnerCoroutine != null)
            {
                StopCoroutine(_targetSpawnerCoroutine);
                _targetSpawnerCoroutine = null;
            }

            if (_phantomSpawnerCoroutine != null)
            {
                StopCoroutine(_phantomSpawnerCoroutine);
                _phantomSpawnerCoroutine = null;
            }

            settingsManager.OnWaveAdvance -= OnWaveAdvance;

            SceneBoundsChecker.WorldAligned -= OnWorldAligned;
            if (UsesDefenseCrystal) StopAllCoroutines();
        }

        private void StopDefenseWaveRoutine()
        {
            if (_defenseWaveRoutine == null) return;
            StopCoroutine(_defenseWaveRoutine);
            _defenseWaveRoutine = null;
        }

        protected override void OnDestroy()
        {
            if (_upgradeShop != null)
            {
                _upgradeShop.SetOpen(false);
                _upgradeShop.ShopOpenStateChanged -= OnShopOpenStateChanged;
                Destroy(_upgradeShop);
            }
            if (_roomSetupErrorCanvas != null) Destroy(_roomSetupErrorCanvas);
            if (_defenseCanvas != null) Destroy(_defenseCanvas);
            if (_rightHandHud != null) Destroy(_rightHandHud.gameObject);
            foreach (var target in _allPhantomTargets) target.Destruct();

            _allPhantomTargets.Clear();

            base.OnDestroy();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (!EditorApplication.isPlaying) return;

            // Restart the targetSpawner if running, so we can adjust respawn timing live.
            if (isActiveAndEnabled && _targetSpawnerCoroutine != null)
            {
                StopCoroutine(_targetSpawnerCoroutine);
                _targetSpawnerCoroutine = StartCoroutine(TargetSpawner());
            }
        }

        [ContextMenu("TestAdvanceWave")]
        public void TestAdvanceWave()
        {
            if (UsesDefenseCrystal) return;

            settingsManager.AdvanceWave();
        }
#endif

        public void EndCrystalWave()
        {
            if (WinCondition == GameplaySettings.WinCondition.DefeatAllPhantoms)
            {
                RoundOver();
            }
        }

        public virtual void DecrementPhantom()
        {
            if (UsesDefenseCrystal) return;
            switch (WinCondition)
            {
                case GameplaySettings.WinCondition.DefeatPhanto:
                    // shouldn't care about phantom elimination
                    // care about statistics?
                    break;
                case GameplaySettings.WinCondition.DefeatAllPhantoms:
                    // TODO: adjust the phantom rounds win conditions
                    if (--_phantomWaveCount <= 0)
                    {
                        RoundOver();
                    }

                    break;
            }
        }

        protected virtual void RoundOver(bool victory = true)
        {
            if (UsesDefenseCrystal) return;
            settingsManager.AdvanceWave();
        }

        public void CompletePhantoWave()
        {
            RoundOver();
        }

        public void OnSceneDataProcessed(Transform sceneRoot)
        {
            if (_roomSetupAbandoned) return;
            _sceneRoom = sceneRoot.GetComponentsInChildren<MRUKRoom>()
                .FirstOrDefault(SceneDataLoader.HasUsableRoom);
            if (UsesDefenseCrystal && CameraRig.Instance != null)
            {
                var currentRoom = SceneQuery.GetRoomContainingPoint(CameraRig.Instance.CenterEyeAnchor.position,
                    gameObject.scene);
                if (SceneDataLoader.HasUsableRoom(currentRoom) && currentRoom.transform.IsChildOf(sceneRoot))
                    _sceneRoom = currentRoom;
            }

            Assert.IsNotNull(_sceneRoom);
        }

        protected void OnWorldAligned()
        {
            if (!_roomSetupAbandoned) _sceneReady = true;
        }

        /// <summary>
        /// Start of a new wave (start spawning phantoms for wave).
        /// Event sent from UIWaveChangeManager
        /// </summary>
        public void OnNewWave()
        {
            if (UsesDefenseCrystal) return;
            Debug.Log($"[{nameof(PhantomManager)}] [{nameof(OnNewWave)}]");
            if (_phantomSpawnerCoroutine == null) _phantomSpawnerCoroutine = StartCoroutine(PhantomSpawner());
        }

        /// <summary>
        /// Advancing to next wave, but hasn't shown wave UI yet.
        /// </summary>
        protected virtual void OnWaveAdvance()
        {
            if (!_started || UsesDefenseCrystal) return;

            Debug.Log($"[{nameof(PhantomManager)}] [{nameof(OnWaveAdvance)}]");

            if (_waveChangeManager != null) _waveChangeManager.ManagePhantoBetweenWave(phanto.gameObject, _started);
            _phantomsDestroyedCount = 0;

            // Figure out what the wave's Phantom behavior is supposed to be.

            var currentWave = GameplaySettingsManager.Instance.gameplaySettings.CurrentWave;
            var phantomSettings = currentWave.phantomSetting;

            Debug.Log($"wave type: {currentWave.winCondition} PhantomSettings: {phantomSettings}");

            WinCondition = currentWave.winCondition;
            _phantomWaveCount = currentWave.phantomSetting.Quantity;
            _spawnWait = new WaitForSeconds(currentWave.phantomSetting.SpawnRate);

            if (_phantomSpawnerCoroutine != null)
            {
                StopCoroutine(_phantomSpawnerCoroutine);
                _phantomSpawnerCoroutine = null;
            }

            if (_targetSpawnerCoroutine != null)
            {
                StopCoroutine(_targetSpawnerCoroutine);
                _targetSpawnerCoroutine = null;
            }

            if (!UsesDefenseCrystal && _tableCrystalInstance != null)
            {
                _tableCrystalInstance.Destruct();
            }

            DestroyOriginCrystals();

            // return all targets currently in the room
            foreach (var target in _allPhantomTargets)
            {
                target.Hide();
            }

            switch (currentWave.winCondition)
            {
                case GameplaySettings.WinCondition.DefeatPhanto:
                    var playerHeadPos = CameraRig.Instance.CenterEyeAnchor.position;

                    var spawnPoint = FindPhantoSpawnPosition(playerHeadPos);

                    phanto.transform.position = spawnPoint;

                    // delete any crystals
                    DeactivateCrystals();

                    // resume the chase target spawner
                    _targetSpawnerCoroutine = StartCoroutine(TargetSpawner());

                    // phantoms just wander around until they detect a target.
                    break;
                case GameplaySettings.WinCondition.DefeatAllPhantoms:
                    RemoveGoo();

                    // spawn window/door crystals.
                    // spawn a table crystal
                    ActivateCrystals();

                    // Create a spawn point that can't be removed for the phantoms.
                    CreateSpawnPoints(currentWave.phantomSetting.SpawnPoints);
                    break;
            }

            // any existing phantoms need to have their attack delays reset and clear any goa
            foreach (var phantom in _activePhantoms)
            {
                phantom.ResetState();
            }
        }

        protected Vector3 FindPhantoSpawnPosition(Vector3 playerHeadPos)
        {
            var stopwatch = Stopwatch.StartNew();
            Vector3 spawnPoint;
            var attempts = 0;

            var room = SceneQuery.GetRoomContainingPoint(playerHeadPos);
            Bounds roomBounds = SceneQuery.GetRoomBounds(room);

            while (true)
            {
                attempts++;

                var spawnBounds = roomBounds;
                // shrink the bounds by a foot to keep away from walls.
                spawnBounds.Expand(-0.3f);

                // Spherecast downwards to make sure there's enough room for the ghost..
                var randomPoint = spawnBounds.RandomPoint();
                var ray = new Ray(randomPoint, Vector3.down);

                if (!Physics.SphereCast(ray, 0.3f, out var hit, 2.0f, SceneMeshLayerMask,
                        QueryTriggerInteraction.Ignore))
                {
                    if (attempts <= 100)
                    {
                        continue;
                    }
                }

                if (hit.distance > 0.3f || attempts > 100)
                {
                    spawnPoint = ray.GetPoint(hit.distance);

                    if (Vector3.Distance(spawnPoint, playerHeadPos) < 1.0f && attempts < 100)
                    {
                        // keep trying (within limits) if the spawn point is near users head.
                        continue;
                    }

                    break;
                }
            }

            if (attempts > 10 || stopwatch.ElapsedMilliseconds > 10)
            {
                Debug.LogWarning($"Phanto spawn placement attempts: {attempts} took: {stopwatch.ElapsedMilliseconds}ms");
            }

            return spawnPoint;
        }

        protected void DestroyOriginCrystals()
        {
            foreach (var crystal in _originCrystals)
            {
                crystal.TargetsDestroyed -= OnCrystalTargetsDestroyed;
                crystal.Hide();
                crystal.Destruct();
            }

            _originCrystals.Clear();
        }

        private void OnCrystalTargetsDestroyed()
        {
            if (UsesDefenseCrystal) return;
            EndCrystalWave();
        }

        protected virtual void CreateSpawnPoints(int count)
        {
            Assert.IsNotNull(_sceneRoom);

            if (_originCrystals.Count > 0)
            {
                DestroyOriginCrystals();
            }

            var destination = _tableCrystalInstance.Position;

            // During the defeat phantoms wave there is an indestructible spawn point
            // so you have to defeat the whole wave.

            // find the navmesh verts closest to the corners of the room.
            var floor = _sceneRoom.FloorAnchor;
            var ceilingTransform = _sceneRoom.CeilingAnchor.transform;
            var ceilingPlane = new Plane(ceilingTransform.forward, ceilingTransform.position);

            var spawnPoints = new List<(Vector3 point, float pathLength)>();
            var defensePath = UsesDefenseCrystal ? new NavMeshPath() : null;

            bool TryGetSpawnPathLength(Vector3 point, out float length)
            {
                if (defensePath == null)
                    return SceneQuery.TryGetSqrPathLength(point, destination, out length);

                length = 0f;
                if (!NavMesh.CalculatePath(point, destination, NavMesh.AllAreas, defensePath) ||
                    defensePath.status != NavMeshPathStatus.PathComplete)
                    return false;

                var corners = defensePath.corners;
                for (var i = 1; i < corners.Length; i++)
                    length += (corners[i] - corners[i - 1]).sqrMagnitude;
                return true;
            }

            foreach (var corner in floor.PlaneBoundary2D)
            {
                var cornerPos = floor.transform.TransformPoint(corner);

                if (!NavMesh.SamplePosition(cornerPos, out var navMeshHit, 10.0f, FloorAreaMask))
                {
                    continue;
                }

                var point = navMeshHit.position;

                // Verify this point in the navmesh is not under furniture and is reachable.
                if (!SceneQuery.VerifyPointIsOpen(point, ceilingPlane, SceneMeshLayerMask) ||
                    !TryGetSpawnPathLength(point, out var length))
                {
                    continue;
                }

                spawnPoints.Add((point, length));
            }

            if (spawnPoints.Count < count)
            {
                // get all floor triangles.
                // Find a position on the floor that is furthest from the spawned table crystal.
                var floorTriangles = NavMeshBookKeeper.GetTrianglesWithId(FloorArea);
                Assert.IsTrue(floorTriangles.Count > 0);

                floorTriangles.RemoveAll((x) => !x.IsBorder);
                // There should always be border triangles in the navmesh.
                Assert.IsTrue(floorTriangles.Count > 0);

                foreach (var tri in floorTriangles)
                {
                    // furthest tri vertex from point
                    var point = tri.FurthestVert(destination);

                    if (!SceneQuery.VerifyPointIsOpen(point, ceilingPlane, SceneMeshLayerMask))
                    {
                        continue;
                    }

                    // prune points that are too close to each other.
                    var tooClose = false;
                    for (int i = 0; i < spawnPoints.Count; i++)
                    {
                        if (Vector3.Distance(spawnPoints[i].point, point) < 1.0f)
                        {
                            tooClose = true;
                            break;
                        }
                    }

                    if (tooClose)
                    {
                        continue;
                    }

                    // calculate path from vertex to crystal.
                    if (!TryGetSpawnPathLength(point, out var pathLength))
                    {
                        continue;
                    }

                    spawnPoints.Add((point, pathLength));
                }
            }

            // sort spawn points by path length;
            spawnPoints.Sort((a, b) => b.pathLength.CompareTo(a.pathLength));

            count = Mathf.Min(count, spawnPoints.Count);

            for (var i = 0; i < count; i++)
            {
                var spawnPoint = spawnPoints[i].point;

                var shuffledTriangles = new List<NavMeshTriangle>();
                var triCount = NavMeshBookKeeper.TrianglesInRadius(spawnPoint, 0.05f, true, shuffledTriangles);

                if (triCount == 0)
                {
                    Debug.LogError("No navmesh triangles around point?");
                    SpawnCrystal(spawnPoint);
                    continue;
                }

                var removed = shuffledTriangles.RemoveAll((tri) => tri.areaId != FloorArea);

                if (shuffledTriangles.Count == 0)
                {
                    Debug.LogError("No floor triangles around point?");
                    SpawnCrystal(spawnPoint);
                    continue;
                }

                var padding = 0.025f;

                shuffledTriangles.Shuffle();
                // Find a point within these triangles that are > 1 cm and < 30 cm from the vertex.
                var found = NavMeshBookKeeper.FindMatchingPoint(shuffledTriangles, out var result, (point, tri) =>
                {
                    var distance = Vector3.Distance(spawnPoint, point);

                    if (distance < 0.01f || distance > OneFoot)
                    {
                        return false;
                    }

                    return NavMesh.FindClosestEdge(point, out var navMeshHit, tri.AreaMask) &&
                           navMeshHit.distance <= padding;
                });

                if (found && (defensePath == null || TryGetSpawnPathLength(result, out _)))
                    spawnPoint = result;

                SpawnCrystal(spawnPoint);
            }
        }

        protected void SpawnCrystal(Vector3 point)
        {
            var crystal = Instantiate(originCrystalPrefab, point,
                Quaternion.AngleAxis(Random.Range(0f, 180f), Vector3.up));

            crystal.Initialize();
            crystal.TargetsDestroyed += OnCrystalTargetsDestroyed;

            _originCrystals.Enqueue(crystal);
        }

        private void DeactivateCrystals()
        {
            foreach (var target in PhantomTarget.AvailableTargets)
            {
                if (target is CrystalRangedTarget crystalTarget)
                {
                    crystalTarget.Activate(false);
                    crystalTarget.Reveal(false);
                }
            }
        }

        protected void RemoveGoo()
        {
            if (_extinguishGooCoroutine != null)
            {
                StopCoroutine(_extinguishGooCoroutine);
            }

            _extinguishGooCoroutine = StartCoroutine(PhantoGoo.ExtinguishAllGoo());
        }

        protected void ActivateCrystals()
        {
            if (UsesDefenseCrystal) return;
            foreach (var target in PhantomTarget.AvailableTargets)
            {
                if (target is CrystalRangedTarget crystalTarget)
                {
                    crystalTarget.Activate(true);
                    crystalTarget.Reveal();
                }
            }

            FurnitureNavMeshGenerator result;
            Vector3 crystalSpawnPoint;

            // pick a piece of furniture in the room to spawn a "table" crystal on.
            if (SceneQuery.TryGetFurniture(CrystalSurfaces, out result))
            {
                crystalSpawnPoint = result.RandomPoint();
            }
            else if (!SceneQuery.TryRandomPointOnFurniture(out crystalSpawnPoint))
            {
                Debug.LogWarning("Cannot spawn the table crystal until room NavMesh data is available.", this);
                return;
            }

            _tableCrystalInstance = Instantiate(tableCrystalPrefab, crystalSpawnPoint,
                Quaternion.AngleAxis(Random.Range(0, 180), Vector3.up), transform);
        }

        public void ReturnToPool(PhantomChaseTarget target)
        {
            target.Hide();
            if (!target.Flee && !_yumPool.Contains(target)) _yumPool.Enqueue(target);
        }

        public void ReturnToPool(PhantomController phantom)
        {
            _activePhantoms.Remove(phantom);
            phantom.Hide();
            _phantomPool.Enqueue(phantom);
            if (!UsesDefenseCrystal && !_gameEnded && _phantomSpawnerCoroutine == null)
                _phantomSpawnerCoroutine = StartCoroutine(PhantomSpawner());
        }

        public void SpawnOuch(Vector3 position, Vector3 normal)
        {
            var fleeNormal = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;

            // If there's already a flee target nearby, update it instead of adding one.
            if (PhantomFleeTarget.TryGetFleeTarget(position, out var fleeTarget))
            {
                // update the normal of the existing ouch
                fleeTarget.UpdateDirection(fleeNormal);

                return;
            }

            if (!_ouchPool.TryDequeue(out fleeTarget))
            {
                Debug.LogWarning("ouch queue empty!");
                return;
            }

            fleeTarget.SetPositionAndDirection(position, fleeNormal);
            fleeTarget.Show();

            _ouchPool.Enqueue(fleeTarget);
        }

        private IEnumerator TargetSpawner()
        {
            yield return new WaitUntil(() => GameplaySettingsManager.Instance != null);

            var wait = new WaitForSeconds(targetRefreshRate);

            while (!_started) yield return wait;

            while (enabled)
            {
                if (_yumPool.Count > 0)
                {
                    var yum = _yumPool.Dequeue();
                    if (SceneQuery.TryRandomPointOnFurniture(out var spawnPoint))
                    {
                        yum.Dispatch(spawnPoint);
                    }
                    else
                    {
                        _yumPool.Enqueue(yum);
                    }

                    yield return wait;
                }

                yield return wait;
            }
        }

        protected IEnumerator PhantomSpawner()
        {
            yield return new WaitUntil(() => GameplaySettingsManager.Instance != null);

            while (!_started) yield return _spawnWait;

            while (_phantomPool.Count > 0 && _activePhantoms.Count < _phantomWaveCount)
            {
                yield return _spawnWait;

                switch (WinCondition)
                {
                    case GameplaySettings.WinCondition.DefeatPhanto:
                        SpawnFromGoo();
                        break;
                    case GameplaySettings.WinCondition.DefeatAllPhantoms:
                        SpawnFromCrystal();
                        break;
                }
            }

            _phantomSpawnerCoroutine = null;
        }

        private bool SpawnFromCrystal()
        {
            // queue is empty or crystal hasn't been spawned.
            if (_originCrystals.Count == 0 || !_phantomPool.TryDequeue(out var phantom))
            {
                return false;
            }

            _originCrystals.TryDequeue(out var crystal);

            if (UsesDefenseCrystal)
                phantom.CombatEnemy.DefenseMaxHealth = settingsManager.gameplaySettings.CurrentDefenseBalance?.groundHealth;
            phantom.Respawn(crystal.Position);
            phantom.SetOriginCrystal(crystal);
            if (UsesDefenseCrystal)
                phantom.CombatEnemy.BeginScoredSpawn(this, _scoreWriter, flying: false);

            _activePhantoms.Add(phantom);

            _originCrystals.Enqueue(crystal);
            return true;
        }

        private void SpawnFromGoo()
        {
            // find a spot to spawn the phantom
            // near a goo, on the navmesh.
            var goos = PhantoGoo.ActiveGoos;
            _spawnLocations.Clear();

            foreach (var goo in goos)
                if (SceneQuery.TryGetClosestPoint(goo.Position, out var point, 0.3f))
                    _spawnLocations.Add(point);

            // either there's no furniture or floor point on goo, or queue got emptied.
            if (_spawnLocations.Count == 0 || !_phantomPool.TryDequeue(out var phantom)) return;

            var position = _spawnLocations.RandomElement();

            phantom.Respawn(position);
            _activePhantoms.Add(phantom);
        }

        public void CreateNavMeshLink(Vector3[] pathCorners, int pathCornerCount, Vector3 destination, int areaId)
        {
            _navMeshGenerator.CreateNavMeshLink(pathCorners, pathCornerCount, destination, areaId);
        }

        public NavMeshTriangle RandomFloorTriangle()
        {
            return _navMeshGenerator.RandomFloorTriangle();
        }
    }
}
