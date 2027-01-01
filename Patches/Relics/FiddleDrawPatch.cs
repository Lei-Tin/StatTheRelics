using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Relics;

namespace StatTheRelics.Patches.Relics;

// DrawInternal asks ShouldDraw and invokes the selected blocker before its first suspension.
// A blocked draw of N cards emits only one AfterPreventingDraw. Standalone queries emit none.
[HarmonyPatch(typeof(CardPileCmd), "DrawInternal")]
internal static class FiddleDrawPatch {
    [ThreadStatic] static (Player? Player, decimal Count) request;

    static void Prefix(Player player, decimal count, bool fromHandDraw,
        out (Player? Player, decimal Count) __state) {
        __state = request;
        request = fromHandDraw || count <= 0 ? default : (player, count);
    }

    static void Finalizer((Player? Player, decimal Count) __state) => request = __state;

    internal static void Record(Fiddle fiddle) {
        if (request.Player == null || request.Player != fiddle.Owner) return;
        var count = (int)Math.Ceiling(request.Count);
        request = default;
        RelicTracker.AddAmount(fiddle, "Draws Prevented", count);
    }
}

[HarmonyPatch(typeof(Fiddle), nameof(Fiddle.AfterPreventingDraw))]
internal static class FiddlePreventedPatch {
    static void Postfix(Fiddle __instance, bool __runOriginal) {
        try {
            if (__runOriginal) FiddleDrawPatch.Record(__instance);
        } catch { }
    }
}
