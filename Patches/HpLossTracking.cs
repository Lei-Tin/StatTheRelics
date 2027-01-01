using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Models;

namespace StatTheRelics.Patches;

// The game evaluates damage for previews and a kill check before the final calculation.
// Only AfterModifyingHpLostAfterOsty confirms which relics changed whole HP.
internal static class HpLossTracking {
    sealed class Pending {
        internal int Amount;
    }

    static readonly ConditionalWeakTable<RelicModel, Pending> pending = new();

    internal static void Stage(RelicModel relic, decimal before, decimal after, object[] args) {
        try {
            // v0.113 has five arguments. v0.115 appends DamagePreviewTiming (None = 0).
            // Avoid a hard dependency on a type absent from earlier game builds.
            if (args.Length > 5 && Convert.ToInt32(args[5]) != 0) return;
            var amount = (int)before - (int)after;
            // An unchanged second target (e.g. Osty overflow) must not erase a real change.
            if (amount <= 0) return;
            Interlocked.Exchange(ref pending.GetOrCreateValue(relic).Amount, amount);
        } catch { }
    }

    internal static void Commit(RelicModel relic, string counter) {
        if (!pending.TryGetValue(relic, out var state)) return;
        var amount = Interlocked.Exchange(ref state.Amount, 0);
        if (amount > 0) RelicTracker.AddAmount(relic, counter, amount);
    }
}
