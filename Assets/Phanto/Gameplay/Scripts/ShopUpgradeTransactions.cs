using System;
using Target = Phantom.UpgradeShopUI.UpgradeTarget;
using Stat = Phantom.UpgradeShopUI.UpgradeStat;

namespace Phantom
{
    public enum UpgradePurchaseStatus
    {
        Ready, Success, MatchUnavailable, PlacementRequired, NotPreparing, PreparationEnded,
        ShopClosed, InvalidItem, MaxLevel, InvalidPrice, ScoreUnavailable, ScoreFinalized,
        InsufficientPoints, DuplicateRequest, HealingUnavailable, DefenseDestroyed, DefenseAtFullHealth
    }

    internal readonly struct DefenseHealingSettings
    {
        internal readonly bool Enabled;
        internal readonly int Cost;
        internal readonly float Amount;
        internal bool IsAvailable => Enabled && Cost > 0 && float.IsFinite(Amount) && Amount > 0f;

        internal DefenseHealingSettings(bool enabled, int cost, float amount)
        {
            Enabled = enabled;
            Cost = cost;
            Amount = amount;
        }
    }

    internal sealed class ShopUpgradeTransactions
    {
        internal const int MaxLevel = 4;
        internal static int[] CreateDefaultPrices() => new[] { 100, 200, 300, 400 };

        private readonly int[,] _levels = new int[2, 2];
        private readonly int[,][] _prices;
        private readonly ScoreManager.MatchWriter _scoreWriter;
        private bool _publishingPurchase;
        private int _lastPurchaseFrame = -1;

        internal ShopUpgradeTransactions(ScoreManager.MatchWriter scoreWriter,
            int[] weaponDamage, int[] weaponFireRate, int[] turretDamage, int[] turretFireRate)
        {
            _scoreWriter = scoreWriter;
            // Keep the displayed quote and debit on the same price schedule for this match.
            _prices = new int[2, 2][]
            {
                { CopyPrices(weaponDamage), CopyPrices(weaponFireRate) },
                { CopyPrices(turretDamage), CopyPrices(turretFireRate) }
            };
        }

        private static int[] CopyPrices(int[] prices) =>
            prices == null ? Array.Empty<int>() : (int[])prices.Clone();

        internal static bool IsValid(Target target, Stat stat) => (uint)target < 2 && (uint)stat < 2;

        internal int GetLevel(Target target, Stat stat) =>
            IsValid(target, stat) ? _levels[(int)target, (int)stat] : 0;

        internal bool TryGetNextPrice(Target target, Stat stat, out int price)
        {
            price = 0;
            if (!IsValid(target, stat)) return false;
            var level = GetLevel(target, stat);
            var prices = _prices[(int)target, (int)stat];
            if (level >= MaxLevel || level >= prices.Length || prices[level] <= 0)
                return false;

            price = prices[level];
            return true;
        }

        internal UpgradePurchaseStatus GetStatus(Target target, Stat stat, out int cost)
        {
            cost = 0;
            if (!IsValid(target, stat)) return UpgradePurchaseStatus.InvalidItem;
            if (GetLevel(target, stat) >= MaxLevel) return UpgradePurchaseStatus.MaxLevel;
            if (!TryGetNextPrice(target, stat, out cost)) return UpgradePurchaseStatus.InvalidPrice;
            return GetDebitStatus(cost);
        }

        internal UpgradePurchaseStatus GetHealStatus(DefenseHealingSettings settings, float health,
            float maximumHealth, out float healedHealth)
        {
            healedHealth = health;
            if (!settings.IsAvailable) return UpgradePurchaseStatus.HealingUnavailable;
            if (!float.IsFinite(health) || !(health > 0f)) return UpgradePurchaseStatus.DefenseDestroyed;
            if (!float.IsFinite(maximumHealth) || !(maximumHealth > 0f))
                return UpgradePurchaseStatus.HealingUnavailable;
            if (health >= maximumHealth) return UpgradePurchaseStatus.DefenseAtFullHealth;

            var next = Math.Min(health + Math.Min(settings.Amount, maximumHealth - health), maximumHealth);
            if (!(next > health)) return UpgradePurchaseStatus.HealingUnavailable;
            healedHealth = next;
            return GetDebitStatus(settings.Cost);
        }

        private UpgradePurchaseStatus GetDebitStatus(int cost)
        {
            var score = _scoreWriter?.Score;
            if (score == null) return UpgradePurchaseStatus.ScoreUnavailable;
            if (score.IsScoreFinalized) return UpgradePurchaseStatus.ScoreFinalized;
            return score.CanAfford(cost) ? UpgradePurchaseStatus.Ready : UpgradePurchaseStatus.InsufficientPoints;
        }

        internal UpgradePurchaseStatus TryPurchase(Target target, Stat stat, int frame,
            Action<Target, Stat, int> purchased, Action<Exception> reportError)
        {
            if (IsDuplicate(frame)) return UpgradePurchaseStatus.DuplicateRequest;
            var status = GetStatus(target, stat, out var cost);
            if (status != UpgradePurchaseStatus.Ready) return status;
            status = BeginPurchase(cost, frame);
            if (status != UpgradePurchaseStatus.Ready) return status;

            try
            {
                var level = ++_levels[(int)target, (int)stat];
                if (purchased != null)
                {
                    foreach (Action<Target, Stat, int> listener in purchased.GetInvocationList())
                    {
                        try
                        {
                            listener(target, stat, level);
                        }
                        catch (Exception error)
                        {
                            reportError(error);
                        }
                    }
                }
                _scoreWriter.PublishPurchaseDebit(cost, reportError);
                return UpgradePurchaseStatus.Success;
            }
            finally
            {
                EndPurchase();
            }
        }

        internal UpgradePurchaseStatus TryHeal(DefenseHealingSettings settings, ref float health,
            float maximumHealth, int frame, out float actualHeal, Action<Exception> reportError)
        {
            actualHeal = 0f;
            if (IsDuplicate(frame)) return UpgradePurchaseStatus.DuplicateRequest;
            var status = GetHealStatus(settings, health, maximumHealth, out var healedHealth);
            if (status != UpgradePurchaseStatus.Ready) return status;
            status = BeginPurchase(settings.Cost, frame);
            if (status != UpgradePurchaseStatus.Ready) return status;

            try
            {
                // Commit the authoritative HP field before notifying any listener.
                actualHeal = healedHealth - health;
                health = healedHealth;
                _scoreWriter.PublishPurchaseDebit(settings.Cost, reportError);
                return UpgradePurchaseStatus.Success;
            }
            finally
            {
                EndPurchase();
            }
        }

        private bool IsDuplicate(int frame) => _publishingPurchase || _lastPurchaseFrame == frame;

        private UpgradePurchaseStatus BeginPurchase(int cost, int frame)
        {
            if (!_scoreWriter.TryBeginPurchaseDebit(cost))
            {
                return _scoreWriter.Score.IsScoreFinalized
                    ? UpgradePurchaseStatus.ScoreFinalized : UpgradePurchaseStatus.InsufficientPoints;
            }
            _publishingPurchase = true;
            _lastPurchaseFrame = frame;
            return UpgradePurchaseStatus.Ready;
        }

        private void EndPurchase()
        {
            _scoreWriter.EndPurchaseDebit();
            _publishingPurchase = false;
        }
    }
}
