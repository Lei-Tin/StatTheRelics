using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics;

[HarmonyPatch(typeof(TheBoot))]
public static class TheBootPatch {
    [HarmonyPostfix]
    [HarmonyPatch(nameof(TheBoot.ModifyHpLostAfterOstyLate))]
    static void Stage(TheBoot __instance, decimal amount, decimal __result, object[] __args, bool __runOriginal) {
        if (__runOriginal) HpLossTracking.Stage(__instance, __result, amount, __args);
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(TheBoot.AfterModifyingHpLostAfterOsty))]
    static void Commit(TheBoot __instance, bool __runOriginal) {
        if (__runOriginal) HpLossTracking.Commit(__instance, "Bonus Damage Dealt");
    }
}
