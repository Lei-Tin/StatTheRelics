using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics;

[HarmonyPatch]
[PatchTargetAlternative(typeof(HappyFlower), "AfterPlayerTurnStartEarly")]
[PatchTargetAlternative(typeof(HappyFlower), "AfterSideTurnStart")]
public static class HappyFlowerPatch {
    static MethodBase TargetMethod() => PatchTargetResolver.RequireAny(
        typeof(HappyFlower),
        new PatchTargetCandidate("AfterPlayerTurnStartEarly"),
        new PatchTargetCandidate("AfterSideTurnStart"));

    static void Prefix(HappyFlower __instance, object[] __args, out FlowerEnergyTracking.Activation? __state) =>
        __state = FlowerEnergyTracking.Before(__instance, __args);

    static void Postfix(HappyFlower __instance, Task? __result, FlowerEnergyTracking.Activation? __state, bool __runOriginal) {
        if (__runOriginal) FlowerEnergyTracking.After(__instance, __state, __result);
    }
}
