using System;
using System.Collections.Generic;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;

namespace StatTheRelics.Patches.Relics {
    // Same preview/double-call problem as Tungsten Rod: ModifyHpLostAfterOstyLate is called
    // for previews and twice per real damage instance. Remember the bonus for real damage only
    // and commit it once from AfterModifyingHpLostAfterOsty.
    [HarmonyPatch(typeof(TheBoot), nameof(TheBoot.ModifyHpLostAfterOstyLate))]
    public static class TheBootPatch {
        static readonly Dictionary<TheBoot, int> Pending = new();

        static void Postfix(TheBoot __instance, Creature target, decimal amount, ValueProp props, Creature dealer, CardModel cardSource, DamagePreviewTiming timing, decimal __result) {
            try {
                _ = cardSource;
                if (timing != DamagePreviewTiming.None) return;
                if (__instance?.Owner?.Creature == null || target == null || dealer == null) return;
                if (dealer != __instance.Owner.Creature && dealer != __instance.Owner.Osty) return;
                if (target == __instance.Owner.Creature) return;
                if (!props.IsPoweredAttack()) return;

                var bonus = Math.Max(0, Convert.ToInt32(Math.Floor(__result - amount)));
                if (bonus > 0) Pending[__instance] = bonus;
                else Pending.Remove(__instance);
            } catch { }
        }

        internal static int TakePending(TheBoot instance) {
            if (Pending.TryGetValue(instance, out var value)) {
                Pending.Remove(instance);
                return value;
            }
            return 0;
        }
    }

    [HarmonyPatch(typeof(TheBoot), nameof(TheBoot.AfterModifyingHpLostAfterOsty))]
    public static class TheBootAfterPatch {
        static void Postfix(TheBoot __instance) {
            try {
                var bonus = TheBootPatch.TakePending(__instance);
                if (bonus > 0) RelicTracker.AddAmount(__instance, "Bonus Damage Dealt", bonus);
            } catch { }
        }
    }
}
