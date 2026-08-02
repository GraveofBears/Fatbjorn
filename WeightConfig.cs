using BepInEx.Configuration;

namespace Fatbjorn
{
    /// <summary>
    /// All config entries for Fatbjorn in one place.
    /// Bound and registered by ModCore.Awake() via the config() helper.
    ///
    /// Weight float: 0.0 = skeletal, 0.35 = normal, 1.0 = very fat.
    /// All rates are per-tick, where tick interval is TickIntervalSeconds.
    /// </summary>
    public static class WeightConfig
    {
        // --- General ---
        public static ConfigEntry<bool>  ServerConfigLocked;

        // --- Tick timing ---
        public static ConfigEntry<float> TickIntervalSeconds;   // how often weight updates

        // --- Gain/loss rates (per tick, as a fraction of the 0-1 range) ---
        public static ConfigEntry<float> GainRatePerTick;
        public static ConfigEntry<float> BaseDecayPerTick;
        public static ConfigEntry<float> RunningDecayBonus;
        public static ConfigEntry<float> HungryDecayBonus;

        // --- Stats: speed ---
        public static ConfigEntry<float> SpeedPenaltyAtMaxFat;  // negative, e.g. -0.15 = 15% slower
        public static ConfigEntry<float> SpeedPenaltyAtSkinny;  // negative, penalty for being skeletal

        // --- Stats: carry weight ---
        public static ConfigEntry<float> CarryBonusAtMaxFat;    // extra kg at weight=1
        public static ConfigEntry<float> CarryPenaltyAtSkinny;  // kg deducted at weight=0

        // --- Stats: stamina regen ---
        public static ConfigEntry<float> StaminaRegenPenaltyAtMaxFat; // fraction, e.g. -0.1
    }
}
