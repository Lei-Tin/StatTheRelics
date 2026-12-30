using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics {
    // Game v0.114.0+ moved the trigger from AfterSideTurnStart to
    // BeforeSideTurnStart / AfterPlayerTurnStartEarly. Count the energy grant
    // right where the game consumes GrantEnergyThisTurn so we match real grants.
    [HarmonyPatch(typeof(FakeHappyFlower), nameof(FakeHappyFlower.AfterPlayerTurnStartEarly))]
    public static class FakeHappyFlowerPatch {
        static void Prefix(FakeHappyFlower __instance, Player player, ref object __state) {
            try {
                if (__instance == null || player == null || __instance.Owner != player) return;
                if (ReflectionUtil.GetMemberValue(__instance, "GrantEnergyThisTurn") is bool grant && grant) {
                    __state = true;
                }
            } catch { }
        }

        static void Postfix(FakeHappyFlower __instance, object __state) {
            try {
                if (__state is bool grant && grant && __instance != null) {
                    RelicTracker.AddAmount(__instance, "Energy Gained",
                        ReflectionUtil.GetDynamicVarIntValue(__instance, "Energy", 1));
                }
            } catch { }
        }
    }
}
