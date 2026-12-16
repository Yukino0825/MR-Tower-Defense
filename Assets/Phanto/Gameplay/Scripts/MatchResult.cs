using System;

namespace Phantom
{
    public sealed class MatchResult
    {
        public Guid MatchId { get; }
        public bool IsVictory { get; }
        public int TotalScore { get; }
        public int InitialPoints { get; }
        public int AvailablePoints { get; }
        public int TotalSpentPoints { get; }
        public int GroundEnemyKills { get; }
        public int FlyingEnemyKills { get; }
        public int KillRewardPoints { get; }
        public int WaveRewardPoints { get; }
        public int CompletedWaves { get; }
        public int TotalWaves { get; }
        public float RemainingDefenseHP { get; }
        public float MaxDefenseHP { get; }
        public int WeaponDamageLevel { get; }
        public int WeaponFireRateLevel { get; }
        public int TurretDamageLevel { get; }
        public int TurretFireRateLevel { get; }
        public DateTimeOffset CompletedAt { get; }
        public string RulesetVersion { get; }

        internal bool HasConsistentScore =>
            TotalScore == (long)KillRewardPoints + WaveRewardPoints &&
            (long)InitialPoints + TotalScore == (long)AvailablePoints + TotalSpentPoints;

        internal MatchResult(Guid matchId, bool victory, ScoreManager score, int totalWaves,
            float remainingHP, float maxHP, int weaponDamage, int weaponFireRate, int turretDamage,
            int turretFireRate, DateTimeOffset completedAt, string rulesetVersion)
        {
            MatchId = matchId;
            IsVictory = victory;
            TotalScore = score.TotalScore;
            InitialPoints = score.InitialPoints;
            AvailablePoints = score.AvailablePoints;
            TotalSpentPoints = score.TotalSpentPoints;
            GroundEnemyKills = score.GroundEnemyKills;
            FlyingEnemyKills = score.FlyingEnemyKills;
            KillRewardPoints = score.KillRewardPoints;
            WaveRewardPoints = score.WaveRewardPoints;
            CompletedWaves = score.CompletedWaves;
            TotalWaves = totalWaves;
            RemainingDefenseHP = remainingHP;
            MaxDefenseHP = maxHP;
            WeaponDamageLevel = weaponDamage;
            WeaponFireRateLevel = weaponFireRate;
            TurretDamageLevel = turretDamage;
            TurretFireRateLevel = turretFireRate;
            CompletedAt = completedAt;
            RulesetVersion = rulesetVersion;
        }
    }
}
