using System.Collections.Generic;
using UnityEngine;

namespace Fatbjorn
{
    /// <summary>
    /// Translates a 0-1 weight float into bone scale changes on the
    /// player's Visual rig. Target scales confirmed from UnityExplorer
    /// on the real _base_PlayerCharacter_01_3 rig.
    ///
    /// Spine/Spine1/Spine2: safe to scale freely - these bones don't
    /// swing during locomotion so our scale persists without animation
    /// interference.
    ///
    /// LeftUpLeg/RightUpLeg: scaled on X/Z only (Y=1 to prevent
    /// elongation). Child leg bones inherit the width change naturally
    /// through the hierarchy - they are NOT explicitly listed here,
    /// which avoids the scale-composition stretching that occurred when
    /// lower leg bones were also being scaled on top of an already-scaled
    /// parent.
    ///
    /// Hips is the skeleton root - scaling it scales everything, so it
    /// is intentionally excluded. Animator-driven position is also never
    /// touched for the same reason.
    /// </summary>
    public static class WeightVisual
    {
        private const float NormalWeight = 0.35f;

        private static readonly (string name, Vector3 fatScale)[] Targets =
        {
            ("Spine",      new Vector3(2.139915f,  1f,         2.494665f  )),
            ("Spine1",     new Vector3(0.6697931f, 0.8291496f, 0.5909472f )),
            ("Spine2",     new Vector3(0.6976906f, 1f,         0.6784722f )),
            ("LeftUpLeg",  new Vector3(1.4708f,    1f,         1.2f       )),
            ("RightUpLeg", new Vector3(1.4708f,    1f,         1.2f       )),
        };

        // Skinny end: mild X/Z reduction, Y always 1 (no height change).
        private static readonly Vector3 SkinnyScale = new Vector3(0.88f, 1f, 0.88f);

        private static readonly Dictionary<Transform, List<(Transform bone, Vector3 fatScale)>> caches = new();

        /// <summary>Called on mod reload or when Targets changes to force cache rebuild.</summary>
        public static void ClearAllCaches() => caches.Clear();

        public static void Apply(Transform visualRoot, float weight)
        {
            if (visualRoot == null) return;

            var smr = visualRoot.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr == null || smr.bones == null || smr.bones.Length == 0) return;

            if (!caches.TryGetValue(visualRoot, out var entries))
            {
                entries = BuildCache(smr);
                caches[visualRoot] = entries;
            }

            float deviation = weight - NormalWeight;
            float fatT = deviation > 0f ? Mathf.Clamp01(deviation / (1f - NormalWeight)) : 0f;
            float skinnyT = deviation < 0f ? Mathf.Clamp01(Mathf.Abs(deviation) / NormalWeight) : 0f;

            foreach (var (bone, fatScale) in entries)
            {
                if (bone == null) continue;

                Vector3 target;
                if (fatT > 0f)
                    target = Vector3.Lerp(Vector3.one, fatScale, fatT);
                else if (skinnyT > 0f)
                    target = Vector3.Lerp(Vector3.one, SkinnyScale, skinnyT);
                else
                    target = Vector3.one;

                bone.localScale = target;
            }
        }

        public static void Reset(Transform visualRoot)
        {
            if (visualRoot == null) return;
            if (!caches.TryGetValue(visualRoot, out var entries)) return;

            foreach (var (bone, _) in entries)
                if (bone != null) bone.localScale = Vector3.one;

            caches.Remove(visualRoot);
        }

        private static List<(Transform, Vector3)> BuildCache(SkinnedMeshRenderer smr)
        {
            var targetMap = new Dictionary<string, Vector3>();
            foreach (var (name, scale) in Targets)
                targetMap[name] = scale;

            var result = new List<(Transform, Vector3)>();
            foreach (var bone in smr.bones)
            {
                if (bone == null) continue;
                if (targetMap.TryGetValue(bone.name, out var fatScale))
                    result.Add((bone, fatScale));
            }
            return result;
        }
    }
}