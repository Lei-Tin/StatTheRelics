using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics;

[HarmonyPatch(typeof(BeatingRemnant))]
public static class BeatingRemnantPatch {
    [HarmonyPostfix]
    [HarmonyPatch(nameof(BeatingRemnant.ModifyHpLostAfterOsty))]
    static void Stage(BeatingRemnant __instance, decimal amount, decimal __result, object[] __args, bool __runOriginal) {
        if (__runOriginal) HpLossTracking.Stage(__instance, amount, __result, __args);
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(BeatingRemnant.AfterModifyingHpLostAfterOsty))]
    static void Commit(BeatingRemnant __instance, bool __runOriginal) {
        if (__runOriginal) HpLossTracking.Commit(__instance, "Damage Mitigated");
    }
}
