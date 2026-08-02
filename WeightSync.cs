using UnityEngine;

namespace Fatbjorn
{
    /// <summary>
    /// Attached to EVERY player Character that spawns (including the local
    /// player, but for the local player we read directly from WeightManager
    /// rather than the ZDO to avoid a one-frame lag). For remote players,
    /// this is the only weight consumer - it reads the ZDO value that the
    /// remote player's WeightManager wrote, and applies visual changes only
    /// (no stats, since we never drive the stats of another client's
    /// player).
    ///
    /// Why ZDO instead of RPC: same reasoning as ShrinkSync. ZDOs replicate
    /// automatically to every client in range, including late joiners who
    /// would miss a one-shot RPC broadcast. A polling approach in Update
    /// is slightly cheaper than we'd like, but since we're only comparing
    /// a single float per player per frame, it's negligible.
    /// </summary>
    [DisallowMultipleComponent]
    public class WeightSync : MonoBehaviour
    {
        private const string ZdoKey = "Fatbjorn_Weight";
        private const float DefaultWeight = 0.35f;

        private Player player;
        private ZNetView znv;
        private float lastAppliedWeight = -1f;
        private bool isLocalPlayer;

        private void Awake()
        {
            player = GetComponent<Player>();
            znv = GetComponent<ZNetView>();
        }

        private void Start()
        {
            isLocalPlayer = player == Player.m_localPlayer;
            // Apply on spawn so the visual is correct immediately without
            // waiting for the first Update poll.
            ApplyFromZdo(force: true);
        }

        private void Update()
        {
            // Local player's visual is driven by WeightManager directly,
            // which already calls WeightVisual.Apply on each tick. Polling
            // the ZDO here too would just duplicate that work (and might
            // apply a stale ZDO value in between WeightManager ticks).
            // Remote players have no WeightManager, so this is their only
            // path to getting the visual applied.
            if (isLocalPlayer) return;

            ApplyFromZdo(force: false);
        }

        private void ApplyFromZdo(bool force)
        {
            if (znv == null || !znv.IsValid()) return;

            float weight = znv.GetZDO().GetFloat(ZdoKey, DefaultWeight);
            if (!force && Mathf.Approximately(weight, lastAppliedWeight)) return;

            lastAppliedWeight = weight;

            var visual = transform.Find("Visual");
            if (visual != null)
            {
                WeightVisual.Apply(visual, weight);
            }
        }

        private void OnDestroy()
        {
            // Reset visual for this player instance so if they relog or
            // the mod is removed, they don't look permanently fat on
            // everyone else's screen.
            var visual = transform.Find("Visual");
            if (visual != null)
            {
                WeightVisual.Reset(visual);
            }
        }
    }
}
