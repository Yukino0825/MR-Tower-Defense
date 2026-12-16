// Copyright (c) Meta Platforms, Inc. and affiliates.

using Meta.XR.Samples;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OVRSimpleJSON;
using Phanto;
using UnityEngine;

[MetaCodeSample("Phanto")]
[CreateAssetMenu(fileName = "Data", menuName = "Phanto/GameplaySettings", order = 1)]
public class GameplaySettings : ScriptableObject
{
    [SerializeField]
    private List<WaveSettings> waveSettings;

    [SerializeField, Min(0), Tooltip("Spendable points granted once per timed-defense match. Excluded from score.")]
    private int initialDefensePoints;

    [SerializeField, Tooltip("Use the timed-defense balance profiles in GameScene.")]
    private bool useDefenseBalanceV1;
    [SerializeField, Min(0f), Tooltip("Timed-defense hand weapon hit scale against Phantom.")]
    private float defensePlayerPhantomHitScale = 20f;
    [SerializeField, Min(0f), Tooltip("Timed-defense hand weapon damage scale against Phanto.")]
    private float defensePlayerPhantoDamageScale = 1.5f;
    [SerializeField, Min(0f), Tooltip("Timed-defense turret damage scale against Phanto.")]
    private float defenseTurretPhantoDamageScale = 0.5f;

    private GameplaySettingsManager _manager;

    // Individual settings list
    public PhantoSetting[] PhantoSettingsList => waveSettings.Select((setting) => setting.phantoSetting).ToArray();
    public PhantomSetting[] PhantomSettingsList => waveSettings.Select((setting) => setting.phantomSetting).ToArray();
    public GuiSettings[] GuiSettingsList => waveSettings.Select((setting) => setting.guiSettings).ToArray();

    // Current settings accessor
    public WaveSettings CurrentWaveSettings => waveSettings[_manager.Wave];
    internal DefenseWaveBalance CurrentDefenseBalance =>
        useDefenseBalanceV1 && _manager != null && _manager.gameObject.scene.name == "GameScene"
            ? CurrentWaveSettings.defenseBalance : null;
    internal float DefensePlayerPhantomHitScale => defensePlayerPhantomHitScale;
    internal float DefensePhantoDamageScale(bool turret) =>
        turret ? defenseTurretPhantoDamageScale : defensePlayerPhantoDamageScale;
    public PhantoSetting CurrentPhantoSetting
    {
        get
        {
            var index = _manager.Wave;
            var setting = waveSettings[index].phantoSetting;
            if (_manager.gameObject.scene.name != "GameScene") return setting;

            // Former ground-only rounds have disabled flying profiles with zeroed AI timings.
            while (!setting.isEnabled && index > 0)
                setting = waveSettings[--index].phantoSetting;
            return setting;
        }
    }
    public PhantomSetting CurrentPhantomSetting => PhantomSettingsList[_manager.Wave];
    public GuiSettings CurrentGuiSetting => GuiSettingsList[_manager.Wave];

    public WaveSettings CurrentWave => waveSettings[_manager.Wave];

    internal int InitialDefensePoints => initialDefensePoints;
    public int MaxWaves => waveSettings.Count;

    public enum WinCondition
    {
        DefeatPhanto,
        DefeatAllPhantoms
    }

    [MetaCodeSample("Phanto")]
    public class GameSetting
    {
        [Tooltip("Whether this setting will apply to the wave")]
        public bool isEnabled = true;
    }

    [MetaCodeSample("Phanto")]
    [System.Serializable]
    public class WaveSettings
    {
        [Tooltip("This wave win conditions")]
        public WinCondition winCondition = WinCondition.DefeatPhanto;

        [Header("Individual settings")]
        public GuiSettings guiSettings;
        public PhantoSetting phantoSetting;
        public PhantomSetting phantomSetting;
        public DefenseWaveBalance defenseBalance = new();
    }

    [System.Serializable]
    public sealed class DefenseWaveBalance
    {
        [Min(1f), Tooltip("Phanto maximum HP per life.")] public float flyingHealth = 50f;
        [Min(0f), Tooltip("Damage to the defense crystal per Phanto goo ball hit.")] public float flyingAttackDamage = 30f;
        [Min(0.01f), Tooltip("Seconds before Phanto reappears at its origin crystal.")] public float flyingReviveSeconds = 3f;
        [Range(0.01f, 1f), Tooltip("Nominal roam speed scale before the existing flight multiplier and AI reactions.")]
        public float flyingRoamSpeedScale = 0.5f;
        [Min(0f), Tooltip("Base damage received by Phanto per valid particle hit.")] public float flyingSplashDamage = 0.20f;
        [Min(1f), Tooltip("Phantom maximum HP per pooled life.")] public float groundHealth = 8f;
        [Min(0f), Tooltip("Damage to the defense crystal per Phantom melee hit.")] public float groundAttackDamage = 10f;
        [Min(0.01f), Tooltip("Effective Phantom NavMesh speed in metres per second.")] public float groundSpeed = 0.56f;
        [Min(0.02f), Tooltip("Seconds between single-Phantom spawn attempts.")] public float groundSpawnInterval = 2f;
        [Min(1), Tooltip("Maximum number of simultaneous Phantoms in this wave.")] public int groundMaxAlive = 4;
    }

    [MetaCodeSample("Phanto")]
    [System.Serializable]
    public class PhantoSetting : GameSetting
    {
        [Header("Phanto General settings")]
        [Tooltip("The amount of damage to apply to the enemy.")]
        public float splashDamage = 0.03f;

        [Tooltip("Splash amount")]
        public float splashAmount = 0.4f;

        [Tooltip("Sets the speed of the projectile.")]
        public Vector2 gooBallSpeed = new Vector2(2, 5);

        [Header("Phanto Behaviour settings")]
        public PhantoBehaviour.Nova.NovaSettings novaSettings;
        public PhantoBehaviour.SpitGooBall.SpitGooBallSettings spitGooBallSettings;
        public PhantoBehaviour.Pain.PainSettings painSettings;
        public PhantoBehaviour.GoEthereal.GoEtherealSettings goEtherealSettings;
        public PhantoBehaviour.Dodge.DodgeSettings dodgeSettings;
        public PhantoBehaviour.Roam.RoamSettings roamSettings;
    }

    [MetaCodeSample("Phanto")]
    [System.Serializable]
    public class PhantomSetting : GameSetting
    {
        [Tooltip("Phantom movement speed")]
        public float Speed = 1;

        [Tooltip("Phantom movement flee speed multiplier = ")]
        public float FleeSpeedMultiplier = 3.0f;

        [Tooltip("Max number of phantoms to spawn")]
        public int Quantity = 4;

        [Tooltip("Phantom spawn rate")]
        public float SpawnRate = 2;
        public int SpawnPoints = 1;


        [Tooltip("Phantom attack delay")]
        public float AttackDelay = 1.0f;
        public float RangedAttackDelay = 1.5f;

        public override string ToString()
        {
            var json = new JSONObject
            {
                [nameof(Quantity)] = Quantity,
                [nameof(SpawnRate)] = SpawnRate,
                [nameof(AttackDelay)] = AttackDelay,
                [nameof(RangedAttackDelay)] = RangedAttackDelay
            };

            return json.ToString(2);
        }

        public enum BlasterHands
        {
            LeftHand,
            RightHand,
            Both
        }

        public BlasterHands blasterHands = BlasterHands.LeftHand;
    }

    [MetaCodeSample("Phanto")]
    [System.Serializable]
    public class GuiSettings : GameSetting
    {
        [Tooltip("The wave title")]
        public string WaveTitle = "第 X 波";
        [Tooltip("The subtitle for the wave objective")]
        public string WaveObjective = "範例目標";
        [Tooltip("Wave popup delay time")]
        public float popupDelayShowTime = 5;
        [Tooltip("Phanto wave time")]
        public float showBackPhantoWaveTime;
    }

    public void SetManager(GameplaySettingsManager gameplaySettingsManager)
    {
        _manager = gameplaySettingsManager;
    }

    public WaveSettings GetWaveSettings(int wave)
    {
        return waveSettings[wave];
    }
}
