using System;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics {
    // Count only HP loss that was actually prevented.
    //
    // Since game v0.115.0, ModifyHpLostAfterOsty receives a DamagePreviewTiming and is also
    // called for damage previews (enemy intents, card previews, poison previews, ...).
    // It is additionally called twice for a single real damage instance: once for the VFX
    // pre-check and once when the damage is applied. Counting in that postfix therefore
    // counts every preview as prevented HP loss.
    //
    // AfterModifyingHpLostAfterOsty is invoked by the game once per applied HP-loss event and
    // only when this relic actually changed the amount, so count the reduction there instead.
    [HarmonyPatch(typeof(TungstenRod), nameof(TungstenRod.AfterModifyingHpLostAfterOsty))]
    public static class TungstenRodPatch {
        static void Postfix(TungstenRod __instance) {
            try {
                if (__instance?.Owner?.Creature == null) return;
                var prevented = 1;
                if (__instance.DynamicVars.TryGetValue("HpLossReduction", out var reduction))
                    prevented = (int)reduction.BaseValue;
                if (prevented > 0) RelicTracker.AddAmount(__instance, "HP Loss Prevented", prevented);
            } catch { }
        }
    }
}
