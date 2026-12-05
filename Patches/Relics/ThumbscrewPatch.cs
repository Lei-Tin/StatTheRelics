using System;
using System.Linq;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics {
    [HarmonyPatch(typeof(AttackCommand), nameof(AttackCommand.Execute))]
    public static class ThumbscrewPatch {
        static void Prefix(AttackCommand __instance, out int? __state) {
            __state = null;
            try {
                if (__instance.Results is { } results) __state = results.Count();
            } catch { }
        }

        static void Postfix(AttackCommand __instance, Task<AttackCommand>? __result, int? __state) {
            try {
                if (__state is not int previousHitCount || __instance.ModelSource is not CardModel card || card.Type != CardType.Attack) return;
                var relic = ReflectionUtil.FindRelic<Thumbscrew>(card.Owner);
                if (relic == null) return;

                CombatTaskObserver.OnSuccess(__result, command => {
                    if (!ReferenceEquals(command, __instance)) return;
                    var baseHits = ReflectionUtil.GetIntMemberValue(command, "_hitCount", 1);
                    if (baseHits <= 1) return;
                    // Only actual strikes populate Results; UI hit-count queries never reach here.
                    var extraHits = Math.Clamp(command.Results.Skip(previousHitCount).Count(hit => hit.Count > 0) - baseHits, 0, 1);
                    if (extraHits > 0) RelicTracker.AddAmount(relic, "Extra Hits Executed", extraHits);
                });
            } catch { }
        }
    }
}
