using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using LocalizationManager;
using ServerSync;
using UnityEngine;

namespace Fatbjorn
{
    [BepInPlugin(ModGUID, ModName, ModVersion)]
    public class Fatbjorn : BaseUnityPlugin
    {
        private const string ModName = "Fatbjorn";
        private const string ModVersion = "1.0.0";
        private const string ModGUID = "com.odinplus.fatbjorn";

        private static Harmony harmony;
        internal static SE_Fatbjorn WeightEffect;

        private ConfigSync configSync = new(ModGUID)
        { DisplayName = ModName, CurrentVersion = ModVersion, MinimumRequiredVersion = ModVersion };

        private ConfigEntry<T> config<T>(string group, string name, T value, ConfigDescription desc, bool synced = true)
        {
            var entry = Config.Bind(group, name, value, desc);
            var syncedEntry = configSync.AddConfigEntry(entry);
            syncedEntry.SynchronizedConfig = synced;
            return entry;
        }
        private ConfigEntry<T> config<T>(string group, string name, T value, string desc, bool synced = true)
            => config(group, name, value, new ConfigDescription(desc), synced);

        public void Awake()
        {
            Localizer.Load(); // discovers Translations/English.yml automatically

            // --- General ---
            WeightConfig.ServerConfigLocked = config("1 - General", "Lock Configuration", true,
                "If on, only server admins can change config values.");
            configSync.AddLockingConfigEntry(WeightConfig.ServerConfigLocked);

            // --- Tick timing ---
            WeightConfig.TickIntervalSeconds = config("2 - Weight Change", "Tick Interval (seconds)", 30f,
                new ConfigDescription("How often (real seconds) weight recalculates. Lower = faster weight changes.",
                    new AcceptableValueRange<float>(5f, 300f)));

            // --- Gain/loss rates ---
            WeightConfig.GainRatePerTick = config("2 - Weight Change", "Gain Rate Per Tick", 0.012f,
                new ConfigDescription("Weight gained per tick when fully well-fed (0-1 scale). Default: ~0.012 per tick.",
                    new AcceptableValueRange<float>(0.001f, 0.1f)));

            WeightConfig.BaseDecayPerTick = config("2 - Weight Change", "Base Decay Per Tick", 0.004f,
                new ConfigDescription("Passive weight lost per tick regardless of food/activity.",
                    new AcceptableValueRange<float>(0.001f, 0.05f)));

            WeightConfig.RunningDecayBonus = config("2 - Weight Change", "Running Decay Bonus Per Tick", 0.006f,
                new ConfigDescription("Extra weight lost per tick while running.",
                    new AcceptableValueRange<float>(0f, 0.05f)));

            WeightConfig.HungryDecayBonus = config("2 - Weight Change", "Hungry Decay Bonus Per Tick", 0.008f,
                new ConfigDescription("Extra weight lost per tick when no food buffs are active (starving).",
                    new AcceptableValueRange<float>(0f, 0.05f)));

            // --- Stats: speed ---
            WeightConfig.SpeedPenaltyAtMaxFat = config("4 - Stats", "Speed Penalty At Max Fat", -0.15f,
                new ConfigDescription("Speed modifier at maximum weight (1.0). Negative = slower. -0.15 = 15% slower.",
                    new AcceptableValueRange<float>(-0.5f, 0f)));

            WeightConfig.SpeedPenaltyAtSkinny = config("4 - Stats", "Speed Penalty When Skeletal", -0.08f,
                new ConfigDescription("Speed modifier at minimum weight (0.0). Skeletal players are also slow.",
                    new AcceptableValueRange<float>(-0.5f, 0f)));

            // --- Stats: carry weight ---
            WeightConfig.CarryBonusAtMaxFat = config("4 - Stats", "Carry Bonus At Max Fat (kg)", 25f,
                new ConfigDescription("Extra carry weight (kg) at maximum weight. Fat vikings can carry more.",
                    new AcceptableValueRange<float>(0f, 150f)));

            WeightConfig.CarryPenaltyAtSkinny = config("4 - Stats", "Carry Penalty When Skeletal (kg)", -20f,
                new ConfigDescription("Carry weight change (kg) at minimum weight. Negative = less carry capacity.",
                    new AcceptableValueRange<float>(-100f, 0f)));

            // --- Stats: stamina regen ---
            WeightConfig.StaminaRegenPenaltyAtMaxFat = config("4 - Stats", "Stamina Regen Penalty At Max Fat", -0.15f,
                new ConfigDescription("Stamina regen multiplier penalty at max fat. -0.15 = 15% slower regen when very fat.",
                    new AcceptableValueRange<float>(-0.5f, 0f)));

            // Register the always-on status effect.
            WeightEffect = ScriptableObject.CreateInstance<SE_Fatbjorn>();

            harmony = new Harmony(ModGUID);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
        }

        private void OnDestroy()
        {
            WeightVisual.ClearAllCaches();
            harmony?.UnpatchSelf();
        }

        // --- Harmony patches ---

        /// <summary>
        /// Attach WeightSync to every Player that spawns. WeightManager is
        /// attached separately only to the local player via OnSpawned, so
        /// we don't drive ticks on remote players (we only read their ZDO).
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.Awake))]
        public static class PlayerAwakePatch
        {
            public static void Postfix(Player __instance)
            {
                if (__instance.GetComponent<WeightSync>() == null)
                    __instance.gameObject.AddComponent<WeightSync>();
            }
        }

        /// <summary>
        /// Attach WeightManager to the local player when they fully spawn
        /// into the world. OnSpawned fires after the player's ZNetView is
        /// valid and the ZDO is accessible, which is required for reading
        /// the persisted weight value.
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
        public static class PlayerSpawnedPatch
        {
            public static void Postfix(Player __instance)
            {
                if (__instance != Player.m_localPlayer) return;

                if (__instance.GetComponent<WeightManager>() == null)
                    __instance.gameObject.AddComponent<WeightManager>();

                // Apply the always-on weight status effect if not already
                // active. HaveStatusEffect lives on SEMan, not Player.
                if (!__instance.GetSEMan().HaveStatusEffect(WeightEffect.NameHash()))
                    __instance.GetSEMan().AddStatusEffect(WeightEffect);
            }
        }

        /// <summary>
        /// Register the Fatbjorn status effect into ObjectDB so Valheim
        /// can find it by hash (required for HaveStatusEffect to work).
        /// </summary>
        [HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.Awake))]
        public static class ObjectDBPatch
        {
            public static void Prefix(ObjectDB __instance)
            {
                if (__instance.m_StatusEffects.Count <= 0) return;
                if (!__instance.m_StatusEffects.Contains(WeightEffect))
                    __instance.m_StatusEffects.Add(WeightEffect);
            }
        }

        /// <summary>
        /// Hook into carry weight calculation. SE_Stats doesn't cover
        /// Player.GetMaxCarryWeight() - that's a separate code path that
        /// Valheim computes independently of status effects, so we patch
        /// it directly.
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.GetMaxCarryWeight))]
        public static class CarryWeightPatch
        {
            public static void Postfix(Player __instance, ref float __result)
            {
                // Apply to ALL players so carry capacity reflects visible
                // weight (both the local player and anyone else with the
                // mod - their weight is already synced via ZDO so this
                // reads the same value everyone else uses).
                var manager = __instance.GetComponent<WeightManager>();
                float weight;

                if (manager != null)
                {
                    // Local player: read from manager for zero-lag accuracy.
                    weight = manager.GetCurrentWeight();
                }
                else
                {
                    // Remote player: read from their ZDO. This gives other
                    // clients an accurate view of what a remote player can
                    // carry (e.g. for trade/sharing decisions), even though
                    // the actual carry enforcement happens on that player's
                    // own client.
                    var znv = __instance.GetComponent<ZNetView>();
                    if (znv == null || !znv.IsValid()) return;
                    weight = znv.GetZDO().GetFloat("Fatbjorn_Weight", 0.35f);
                }

                // Interpolate between skinny penalty and fat bonus,
                // with zero change at normal weight (0.35).
                float modifier;
                if (weight >= 0.35f)
                {
                    float fatFraction = (weight - 0.35f) / 0.65f;
                    modifier = Mathf.Lerp(0f, WeightConfig.CarryBonusAtMaxFat.Value, fatFraction);
                }
                else
                {
                    float skinnyFraction = (0.35f - weight) / 0.35f;
                    modifier = Mathf.Lerp(0f, WeightConfig.CarryPenaltyAtSkinny.Value, skinnyFraction);
                }

                __result += modifier;
            }
        }

        /// <summary>
        /// Register the 'fatbjorn' console command using Valheim's own
        /// Terminal.ConsoleCommand system rather than patching
        /// Terminal.InputText - the latter requires a reference to the
        /// gui_framework assembly (for GuiInputField) that isn't in the
        /// standard publicized assembly set.
        ///
        /// Usage in F5 console:
        ///   fatbjorn         - prints current weight
        ///   fatbjorn 0.8     - sets weight to 0.8 (very fat)
        ///   fatbjorn 0       - sets weight to 0 (skeletal)
        ///   fatbjorn 0.35    - resets to normal weight
        /// </summary>
        /// <summary>
        /// Writes weight into the ZPackage that Player.Save serializes
        /// into the .fch character file. Runs on logout, manual save,
        /// and every 20 min autosave - same as food timers and skills.
        ///
        /// A magic string prefix ("FATBJORN") is written before the float
        /// so PlayerLoadPatch can identify our data even if Valheim adds
        /// more fields after Player.Save in a future update.
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.Save))]
        public static class PlayerSavePatch
        {
            public static void Postfix(Player __instance, ZPackage pkg)
            {
                if (__instance != Player.m_localPlayer) return;
                var manager = __instance.GetComponent<WeightManager>();
                float weight = manager != null ? manager.GetCurrentWeight() : 0.35f;
                pkg.Write("FATBJORN");
                pkg.Write(weight);
            }
        }

        /// <summary>
        /// Reads weight back from the ZPackage on character load.
        /// Looks for the "FATBJORN" magic string at the current read
        /// position (end of vanilla data) to confirm our data is present.
        /// Stores the result in WeightPersistence.LoadedWeight for
        /// WeightManager.TryInitialize to consume at spawn.
        ///
        /// Also fires during character select preview load, so the
        /// preview character displays the correct weight automatically.
        /// </summary>
        [HarmonyPatch(typeof(Player), nameof(Player.Load))]
        public static class PlayerLoadPatch
        {
            public static void Postfix(Player __instance, ZPackage pkg)
            {
                try
                {
                    string magic = pkg.ReadString();
                    if (magic != "FATBJORN")
                    {
                        WeightPersistence.LoadedWeight = 0.35f;
                        return;
                    }

                    float weight = pkg.ReadSingle();
                    WeightPersistence.LoadedWeight = Mathf.Clamp01(weight);

                    // Apply visuals immediately so both the character select
                    // preview AND the in-game spawn show correct weight
                    // without any additional FejdStartup patch needed.
                    var visual = __instance.transform.Find("Visual");
                    if (visual != null)
                        WeightVisual.Apply(visual, WeightPersistence.LoadedWeight);
                }
                catch
                {
                    // No Fatbjorn data in this save file yet (first login
                    // with mod installed, or vanilla save). Start at normal.
                    WeightPersistence.LoadedWeight = 0.35f;
                }
            }
        }

        [HarmonyPatch(typeof(Terminal), nameof(Terminal.InitTerminal))]
        public static class ConsoleCommandPatch
        {
            public static void Postfix()
            {
                new Terminal.ConsoleCommand("fatbjorn",
                    "[0-1] Set or print player weight (0=skeletal 0.35=normal 1=very fat)",
                    args =>
                    {
                        var manager = Player.m_localPlayer?.GetComponent<WeightManager>();
                        if (manager == null)
                        {
                            Debug.LogWarning("[Fatbjorn] No local player or WeightManager found.");
                            return;
                        }

                        if (args.Length < 2)
                        {
                            // No argument - print current weight.
                            Debug.Log($"[Fatbjorn] Current weight: {manager.GetCurrentWeight():F3}  (0=skeletal, 0.35=normal, 1=very fat)");
                            return;
                        }

                        if (float.TryParse(args[1],
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out float value))
                        {
                            manager.ForceSetWeight(Mathf.Clamp01(value));
                        }
                        else
                        {
                            Debug.LogWarning($"[Fatbjorn] Couldn't parse '{args[1]}' as a number. Usage: fatbjorn [0-1]");
                        }
                    });
            }
        }
    }
}