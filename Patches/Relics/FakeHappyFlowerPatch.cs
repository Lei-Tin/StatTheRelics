using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics;

[HarmonyPatch]
[PatchTargetAlternative(typeof(FakeHappyFlower), "AfterPlayerTurnStartEarly")]
[PatchTargetAlternative(typeof(FakeHappyFlower), "AfterSideTurnStart")]
public static class FakeHappyFlowerPatch {
    static MethodBase TargetMethod() => PatchTargetResolver.RequireAny(
        typeof(FakeHappyFlower),
        new PatchTargetCandidate("AfterPlayerTurnStartEarly"),
        new PatchTargetCandidate("AfterSideTurnStart"));

    static void Prefix(FakeHappyFlower __instance, object[] __args, out FlowerEnergyTracking.Activation? __state) =>
        __state = FlowerEnergyTracking.Before(__instance, __args);

    static void Postfix(FakeHappyFlower __instance, Task? __result, FlowerEnergyTracking.Activation? __state, bool __runOriginal) {
        if (__runOriginal) FlowerEnergyTracking.After(__instance, __state, __result);
    }
}
