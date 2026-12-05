using System;
using System.Threading;
using System.Threading.Tasks;

namespace StatTheRelics.Patches;

internal static class CombatTaskObserver {
    internal static void OnSuccess<T>(Task<T>? combatTask, Action<T> record) where T : class {
        if (combatTask == null) return;

        // Another mod can replace the command's task. Keep stat recording off its completion path.
        try {
            _ = combatTask.ContinueWith(task => {
                try {
                    if (task.Result is { } result) record(result);
                } catch { }
            }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnRanToCompletion | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        } catch (ObjectDisposedException) { }
    }
}
