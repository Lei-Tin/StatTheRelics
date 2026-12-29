using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Relics;
using StatTheRelics;

namespace StatTheRelics.Patches.Relics {
    // Capture how much HP loss is prevented by Beating Remnant.
    //
    // ModifyHpLostAfterOsty is also called for damage previews (timing != None) and twice for
    // a single real damage instance (VFX pre-check + apply), so only remember the value for
    // real damage here and commit it once from AfterModifyingHpLostAfterOsty, which the game
    // calls once per applied HP-loss event.
    [HarmonyPatch(typeof(BeatingRemnant), nameof(BeatingRemnant.ModifyHpLostAfterOsty))]
    public static class BeatingRemnantPatch {
        static readonly Dictionary<BeatingRemnant, int> Pending = new();

        static void Postfix(BeatingRemnant __instance, decimal amount, DamagePreviewTiming timing, ref decimal __result) {
            try {
                if (timing != DamagePreviewTiming.None) return;
                var mitigated = amount - __result; // pre-mitigated input minus post-mitigation output
                if (mitigated > 0m) Pending[__instance] = Convert.ToInt32(mitigated);
                else Pending.Remove(__instance);
            } catch { }
        }

        internal static int TakePending(BeatingRemnant instance) {
            if (Pending.TryGetValue(instance, out var value)) {
                Pending.Remove(instance);
                return value;
            }
            return 0;
        }
    }

    [HarmonyPatch(typeof(BeatingRemnant), nameof(BeatingRemnant.AfterModifyingHpLostAfterOsty))]
    public static class BeatingRemnantAfterPatch {
        static void Postfix(BeatingRemnant __instance) {
            try {
                var mitigated = BeatingRemnantPatch.TakePending(__instance);
                if (mitigated > 0) RelicTracker.AddAmount(__instance, "Damage Mitigated", mitigated);
            } catch { }
        }
    }
}
