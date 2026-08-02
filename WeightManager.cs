using UnityEngine;

namespace Fatbjorn
{
    /// <summary>
    /// Attached to the local player only. Drives the weight simulation:
    /// ticks weight up/down on a configurable interval based on food state
    /// and running, writes the result to the player's ZDO for WeightSync
    /// to replicate to other clients, and applies bone scaling via
    /// WeightVisual. Stats (speed, stamina) are driven by SE_Fatbjorn;
    /// carry weight is driven by the CarryWeightPatch in ModCore.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeightManager : MonoBehaviour
    {
        private const string ZdoKey = "Fatbjorn_Weight";
        private const float DefaultWeight = 0.35f;

        private Player player;
        private ZNetView znv;
        private float tickTimer;
        private float currentWeight;
        private bool initialized;

        private void Awake()
        {
            player = GetComponent<Player>();
            znv = GetComponent<ZNetView>();
        }

        private void Start() => TryInitialize();

        private void TryInitialize()
        {
            if (initialized) return;
            if (!HasValidZdo()) return;

            // Weight was read from the .fch file by PlayerLoadPatch
            // (which runs before WeightManager is attached). Use that
            // value as the starting point rather than the ZDO, since
            // the ZDO is session-only and resets on every login.
            currentWeight = WeightPersistence.LoadedWeight;

            // Seed the ZDO immediately so other clients see the correct
            // weight as soon as possible after spawn.
            WriteToZdo();

            initialized = true;
            ApplyWeight(currentWeight);
        }

        private void Update()
        {
            if (!initialized)
            {
                TryInitialize();
                return;
            }

            if (player == null || player != Player.m_localPlayer) return;
            if (!HasValidZdo()) return;

            tickTimer += Time.deltaTime;
            if (tickTimer < WeightConfig.TickIntervalSeconds.Value) return;
            tickTimer = 0f;

            Tick();
        }

        private void Tick()
        {
            int activeFoods = 0;
            foreach (var food in player.m_foods)
                if (food.m_time > 0f) activeFoods++;

            float fedFraction = (float)activeFoods / 3;
            float delta = WeightConfig.GainRatePerTick.Value * fedFraction
                        - WeightConfig.BaseDecayPerTick.Value;

            if (player.IsRunning())
                delta -= WeightConfig.RunningDecayBonus.Value;

            if (activeFoods == 0)
                delta -= WeightConfig.HungryDecayBonus.Value;

            float newWeight = Mathf.Clamp01(currentWeight + delta);
            if (Mathf.Abs(newWeight - currentWeight) > 0.001f)
            {
                currentWeight = newWeight;
                WriteToZdo();
                ApplyWeight(currentWeight);
            }
        }

        private void ApplyWeight(float weight)
        {
            var visual = player.transform.Find("Visual");
            if (visual != null)
                WeightVisual.Apply(visual, weight);
        }

        private void WriteToZdo()
        {
            if (!HasValidZdo()) return;
            znv.GetZDO().Set(ZdoKey, currentWeight);
            // Weight is saved to .fch by PlayerSavePatch in ModCore,
            // which reads GetCurrentWeight() when Player.Save fires.
        }

        private bool HasValidZdo() => znv != null && znv.IsValid();

        public float GetCurrentWeight() => currentWeight;

        public static float GetLocalPlayerWeight()
        {
            var manager = Player.m_localPlayer?.GetComponent<WeightManager>();
            return manager != null ? manager.currentWeight : 0.35f;
        }

        /// <summary>Called by the 'fatbjorn' console command for testing.</summary>
        public void ForceSetWeight(float weight)
        {
            currentWeight = Mathf.Clamp01(weight);
            WriteToZdo(); // also persists to disk via WriteToZdo
            ApplyWeight(currentWeight);
        }

        private void OnDestroy()
        {
            var visual = player?.transform.Find("Visual");
            if (visual != null)
                WeightVisual.Reset(visual);
        }
    }
}