using UnityEngine;

namespace Fatbjorn
{
    /// <summary>
    /// Always-active status effect applied to every player at spawn. It
    /// has no visible icon, no cooldown, and never expires (TTL = 0) -
    /// it's purely a vehicle for applying weight-based stat modifiers
    /// through Valheim's existing SE_Stats machinery.
    ///
    /// WHY A STATUS EFFECT FOR SPEED/STAMINA BUT A HARMONY PATCH FOR CARRY:
    /// SE_Stats.m_speedModifier and m_staminaRegenMultiplier are fields
    /// that UpdateStatusEffect can set freely each tick - Valheim already
    /// sums these across all active status effects, so plugging in here is
    /// clean and doesn't fight other mods. Carry weight, however, is
    /// computed in Player.GetMaxCarryWeight() which doesn't look at status
    /// effects at all - it has its own separate calculation path, so we
    /// need a Harmony patch on that method instead (see ModCore.cs).
    /// </summary>
    public class SE_Fatbjorn : SE_Stats
    {
        public void OnEnable()
        {
            m_name = "$fatbjorn_statuseffect_name";
            m_ttl = 0;           // never expires
            m_cooldown = 0;
            m_icon = null;       // no HUD icon - this is a hidden passive
        }

        public override void UpdateStatusEffect(float dt)
        {
            float weight = WeightManager.GetLocalPlayerWeight();

            // --- Speed modifier ---
            // At normal weight (0.35): 0 modifier.
            // At max fat (1.0):  SpeedPenaltyAtMaxFat (negative).
            // At min weight (0.0): SpeedPenaltyAtSkinny (also negative -
            //   skeletal players are weak and slow in a different way).
            if (weight >= 0.35f)
            {
                float fatFraction = (weight - 0.35f) / 0.65f;
                m_speedModifier = Mathf.Lerp(0f, WeightConfig.SpeedPenaltyAtMaxFat.Value, fatFraction);
            }
            else
            {
                float skinnyFraction = (0.35f - weight) / 0.35f;
                m_speedModifier = Mathf.Lerp(0f, WeightConfig.SpeedPenaltyAtSkinny.Value, skinnyFraction);
            }

            // --- Stamina regen modifier ---
            // Only penalized when very fat - breathing hard. No bonus
            // when skinny (skeletal players are just slow, not more
            // enduring). Kick in only above 0.7 weight to match the
            // "upper range gets dramatic" design from WeightVisual.
            if (weight > 0.7f)
            {
                float heavyFraction = (weight - 0.7f) / 0.3f;
                m_staminaRegenMultiplier = 1f + Mathf.Lerp(0f, WeightConfig.StaminaRegenPenaltyAtMaxFat.Value, heavyFraction);
            }
            else
            {
                m_staminaRegenMultiplier = 1f;
            }

            base.UpdateStatusEffect(dt);
        }
    }
}
