using System;

namespace Phantom
{
    /// <summary>Owns the points and statistics for one formal defense match.</summary>
    public sealed class ScoreManager
    {
        public enum RewardKind { GroundKill, FlyingKill, WaveSurvival }
        internal enum KillSource { Player, Turret }

        internal struct EnemyLife
        {
            private bool _ended;

            internal bool TryEnd(float previousHealth, float currentHealth)
            {
                if (_ended || !(previousHealth > 0f) || !(currentHealth <= 0f)) return false;
                _ended = true;
                return true;
            }
        }

        // Only the match holds this writer. A writer always creates its own score.
        internal sealed class MatchWriter
        {
            internal ScoreManager Score { get; }

            internal MatchWriter(int groundReward, int flyingReward, int[] waveRewards, Action<string> log,
                int initialPoints = 0)
            {
                Score = new ScoreManager(groundReward, flyingReward, waveRewards, log, initialPoints);
            }

            internal void AwardKill(bool flying, KillSource source, int wave) => Score.AwardKill(flying, source, wave);
            internal void AwardCompletedWave(int wave) => Score.AwardCompletedWave(wave);
            internal void LogDuplicateDeath(int wave) => Score.LogDuplicateDeath(wave);
            internal void FinalizeScore() => Score.IsScoreFinalized = true;
            internal bool TryBeginPurchaseDebit(int cost)
            {
                if (Score._purchaseDebitActive || !Score.TryDebitPoints(cost)) return false;
                Score._purchaseDebitActive = true;
                return true;
            }

            internal void EndPurchaseDebit() => Score._purchaseDebitActive = false;

            internal void PublishPurchaseDebit(int cost, Action<Exception> reportError)
            {
                try
                {
                    Score.LogSpend(cost);
                }
                catch (Exception error)
                {
                    reportError(error);
                }

                // A failing subscriber must not prevent later subscribers from seeing the committed purchase.
                var listeners = Score.OnPointsChanged;
                if (listeners == null) return;
                foreach (Action<int, int> listener in listeners.GetInvocationList())
                {
                    try
                    {
                        listener(Score.AvailablePoints, Score.TotalScore);
                    }
                    catch (Exception error)
                    {
                        reportError(error);
                    }
                }
            }

            internal void Close()
            {
                FinalizeScore();
                Score.OnPointsChanged = null;
                Score.OnRewardGranted = null;
                Score._log = null;
            }
        }

        private readonly int _groundReward;
        private readonly int _flyingReward;
        private readonly int[] _waveRewards;
        private Action<string> _log;
        private bool _purchaseDebitActive;

        public int InitialPoints { get; }
        public int AvailablePoints { get; private set; }
        public int TotalScore { get; private set; }
        public int TotalSpentPoints { get; private set; }
        public int GroundEnemyKills { get; private set; }
        public int FlyingEnemyKills { get; private set; }
        public int KillRewardPoints { get; private set; }
        public int WaveRewardPoints { get; private set; }
        public int CompletedWaves { get; private set; }
        public bool IsScoreFinalized { get; private set; }

        public event Action<int, int> OnPointsChanged;
        public event Action<RewardKind, int, int> OnRewardGranted;

        private ScoreManager(int groundReward, int flyingReward, int[] waveRewards, Action<string> log,
            int initialPoints)
        {
            InitialPoints = Math.Max(0, initialPoints);
            AvailablePoints = InitialPoints;
            _groundReward = Math.Max(0, groundReward);
            _flyingReward = Math.Max(0, flyingReward);
            _waveRewards = waveRewards == null ? Array.Empty<int>() : (int[])waveRewards.Clone();
            _log = log;
        }

        public bool CanAfford(int cost) =>
            !IsScoreFinalized && cost >= 0 && AvailablePoints >= cost;

        public bool TrySpendPoints(int cost)
        {
            if (_purchaseDebitActive || !TryDebitPoints(cost)) return false;
            LogSpend(cost);
            OnPointsChanged?.Invoke(AvailablePoints, TotalScore);
            return true;
        }

        private bool TryDebitPoints(int cost)
        {
            if (cost <= 0 || !CanAfford(cost)) return false;
            AvailablePoints -= cost;
            TotalSpentPoints += cost;
            return true;
        }

        private void LogSpend(int cost) =>
            _log?.Invoke($"[Score] Spent {cost}; Available={AvailablePoints} Total={TotalScore}");

        private void AwardKill(bool flying, KillSource source, int wave)
        {
            if (IsScoreFinalized) return;

            if (flying)
                FlyingEnemyKills = FlyingEnemyKills < int.MaxValue ? FlyingEnemyKills + 1 : int.MaxValue;
            else
                GroundEnemyKills = GroundEnemyKills < int.MaxValue ? GroundEnemyKills + 1 : int.MaxValue;

            var reward = AddPoints(flying ? _flyingReward : _groundReward);
            KillRewardPoints += reward;
            _log?.Invoke($"[Score] {(flying ? "Flying" : "Ground")} enemy killed by {source}, wave {wave}: " +
                         $"+{reward}; Available={AvailablePoints} Total={TotalScore}");
            NotifyReward(flying ? RewardKind.FlyingKill : RewardKind.GroundKill, reward, wave);
        }

        private void AwardCompletedWave(int wave)
        {
            if (IsScoreFinalized || wave <= 0 || wave - 1 != CompletedWaves)
            {
                _log?.Invoke($"[Score] Rejected wave {wave}: finalized={IsScoreFinalized}, " +
                             $"completed waves={CompletedWaves}; expected the next unawarded wave.");
                return;
            }

            CompletedWaves = wave;
            var reward = AddPoints(wave <= _waveRewards.Length ? Math.Max(0, _waveRewards[wave - 1]) : 0);
            WaveRewardPoints += reward;
            _log?.Invoke($"[Score] Wave {wave} completed: +{reward}; Available={AvailablePoints} Total={TotalScore}");
            NotifyReward(RewardKind.WaveSurvival, reward, wave);
        }

        private void LogDuplicateDeath(int wave) =>
            _log?.Invoke($"[Score] Rejected duplicate enemy death in wave {wave}: life already recorded.");

        // Keep total spendable funds (initial grant plus earned score) within the integer range.
        private int AddPoints(int reward)
        {
            var credited = Math.Min(reward, int.MaxValue - InitialPoints - TotalScore);
            TotalScore += credited;
            AvailablePoints += credited;
            return credited;
        }

        private void NotifyReward(RewardKind kind, int reward, int wave)
        {
            if (reward <= 0) return;
            OnPointsChanged?.Invoke(AvailablePoints, TotalScore);
            OnRewardGranted?.Invoke(kind, reward, wave);
        }

    }
}
