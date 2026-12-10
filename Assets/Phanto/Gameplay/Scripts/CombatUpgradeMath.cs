using System;

namespace Phantom
{
    internal static class CombatUpgradeMath
    {
        internal static float Bonus(int level, float perLevel)
        {
            var bonus = Math.Clamp(level, 0, ShopUpgradeTransactions.MaxLevel) * perLevel;
            return float.IsFinite(bonus) && bonus > 0f ? bonus : 0f;
        }

        internal static float DamageMultiplier(float baseMultiplier, float bonus)
        {
            var effective = baseMultiplier * (1f + bonus);
            return float.IsFinite(effective) ? effective : baseMultiplier;
        }

        internal static float ShotInterval(float baseInterval, float baseRateMultiplier, float bonus)
        {
            var baseRate = float.IsFinite(baseRateMultiplier) ? Math.Max(0.01f, baseRateMultiplier) : 1f;
            var effectiveRate = baseRate * (1f + bonus);
            return baseInterval / (float.IsFinite(effectiveRate) ? effectiveRate : baseRate);
        }
    }
}
