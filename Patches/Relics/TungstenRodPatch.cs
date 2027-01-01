using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics;

[HarmonyPatch(typeof(TungstenRod))]
public static class TungstenRodPatch {
    [HarmonyPostfix]
    [HarmonyPatch(nameof(TungstenRod.ModifyHpLostAfterOsty))]
    static void Stage(TungstenRod __instance, decimal amount, decimal __result, object[] __args, bool __runOriginal) {
        if (__runOriginal) HpLossTracking.Stage(__instance, amount, __result, __args);
    }

    [HarmonyPostfix]
    [HarmonyPatch(nameof(TungstenRod.AfterModifyingHpLostAfterOsty))]
    static void Commit(TungstenRod __instance, bool __runOriginal) {
        if (__runOriginal) HpLossTracking.Commit(__instance, "HP Loss Prevented");
    }
}
