using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace StatTheRelics.Patches;

internal static class FlowerEnergyTracking {
    internal readonly record struct Activation(PlayerCombatState State, int Energy, int Session);

    internal static Activation? Before(RelicModel flower, object[] args) {
        try {
            var owner = flower.Owner;
            if (owner?.PlayerCombatState is not { } state || args.Length < 2) return null;
            // v0.114+ arms the flower before the turn, then consumes the flag in this hook.
            if (args[1] is Player player) {
                if (owner != player || ReflectionUtil.GetMemberValue(flower, "GrantEnergyThisTurn") is not true)
                    return null;
            } else {
                // v0.113 increments the turn counter inside AfterSideTurnStart.
                if (args[1] is not IReadOnlyList<Creature> creatures || !creatures.Contains(owner.Creature)) return null;
                var turns = ReflectionUtil.GetDynamicVarIntValue(flower, "Turns", 0);
                if (turns <= 0 || ReflectionUtil.GetIntMemberValue(flower, "TurnsSeen", -1) != turns - 1) return null;
            }
            return new Activation(state, state.Energy, RelicTracker.RunSessionId);
        } catch { return null; }
    }

    internal static void After(RelicModel flower, Activation? before, Task? task) {
        if (before is not { } activation || task == null) return;
        try {
            if (task.IsCompletedSuccessfully) Record();
            else if (!task.IsCanceled && !task.IsFaulted) {
                _ = task.ContinueWith(_ => Record(), CancellationToken.None,
                    TaskContinuationOptions.OnlyOnRanToCompletion | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            void Record() {
                try {
                    // Delayed effects can finish after loading a save or changing combats.
                    if (activation.Session != RelicTracker.RunSessionId ||
                        !ReferenceEquals(activation.State, flower.Owner.PlayerCombatState)) return;
                    var gained = activation.State.Energy - activation.Energy;
                    if (gained > 0) RelicTracker.AddAmount(flower, "Energy Gained", gained);
                } catch { }
            }
        } catch (ObjectDisposedException) { }
    }
}
