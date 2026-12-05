using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;

namespace StatTheRelics.Patches;

[HarmonyPatch(typeof(NRelicBasicHolder), "OnFocus")]
internal static class RunHistoryRelicTooltipPatch {
    static readonly AccessTools.FieldRef<NRunHistory, RunHistory?> historyRef =
        AccessTools.FieldRefAccess<NRunHistory, RunHistory?>("_history");

    // Both renderers generate their tooltips synchronously here, including for pooled holders.
    [ThreadStatic]
    internal static NRunHistory? CurrentScreen;

    internal static RunHistory? SelectedRun(NRunHistory screen) => historyRef(screen);

    [HarmonyPriority(Priority.First)]
    static void Prefix(NRelicBasicHolder __instance, out NRunHistory? __state) {
        __state = CurrentScreen;
        CurrentScreen = null;
        for (Node? node = __instance.GetParent(); node != null; node = node.GetParent()) {
            if (node is NRunHistory screen) {
                CurrentScreen = screen;
                break;
            }
        }
    }

    static void Finalizer(NRunHistory? __state) => CurrentScreen = __state;
}
