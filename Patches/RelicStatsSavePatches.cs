using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using StatTheRelics.RelicStats;

namespace StatTheRelics.Patches {
    // Targeted save/load hooks to persist relic stats alongside run saves and run history files.
    internal static class RelicStatsSavePatches {
        // Menu checks and mods can read many saves before a run actually starts.
        // Only the save passed to InitializeSavedRun should restore its sidecar.
        sealed record RunSource(string? Path, ISaveStore? Store) {
            internal int? InitializedSession { get; set; }
        }
        static readonly ConditionalWeakTable<SerializableRun, RunSource> runSources = new();
        static readonly ConditionalWeakTable<RunHistory, Lazy<RelicStatsPersistence.SnapshotEnvelope?>> historySnapshots = new();

        public static void Apply(Harmony harmony) {
            PatchSaveRun(harmony);
            PatchLoadRun(harmony);
            PatchInitializeSavedRun(harmony);
            PatchSaveHistory(harmony);
            PatchLoadHistory(harmony);
            PatchLoadAllRunHistoryNames(harmony);
        }

        static void PatchSaveRun(Harmony harmony) {
            var target = AccessTools.DeclaredMethod(typeof(RunSaveManager), "SaveRun", new[] { typeof(AbstractRoom) })
                         ?? throw new MissingMethodException("RunSaveManager.SaveRun(AbstractRoom) not found");
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(RelicStatsSavePatches), nameof(AfterSaveRun)));
        }

        static void PatchLoadRun(Harmony harmony) {
            var target = AccessTools.DeclaredMethod(typeof(RunSaveManager), "LoadRunSave", Type.EmptyTypes)
                         ?? throw new MissingMethodException("RunSaveManager.LoadRunSave() not found");
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(RelicStatsSavePatches), nameof(AfterLoadRunSave)));
        }

        static void PatchInitializeSavedRun(Harmony harmony) {
            var initSavedRun = AccessTools.DeclaredMethod(typeof(RunManager), "InitializeSavedRun", new[] { typeof(SerializableRun) });
            var setupSavedSinglePlayer = AccessTools.DeclaredMethod(typeof(RunManager), "SetUpSavedSinglePlayer", new[] { typeof(RunState), typeof(SerializableRun) });
            var target = initSavedRun ?? setupSavedSinglePlayer;
            if (target == null) {
                throw new MissingMethodException("RunManager.InitializeSavedRun(SerializableRun) or RunManager.SetUpSavedSinglePlayer(RunState, SerializableRun) not found");
            }

            harmony.Patch(target, postfix: new HarmonyMethod(typeof(RelicStatsSavePatches), nameof(AfterInitializeSavedRun)));
        }

        static void PatchSaveHistory(Harmony harmony) {
            var target = AccessTools.DeclaredMethod(typeof(RunHistorySaveManager), "SaveHistoryInternal", new[] { typeof(string), typeof(string) })
                         ?? throw new MissingMethodException("RunHistorySaveManager.SaveHistoryInternal(string, string) not found");
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(RelicStatsSavePatches), nameof(AfterSaveHistoryInternal)));
        }

        static void PatchLoadHistory(Harmony harmony) {
            var target = AccessTools.DeclaredMethod(typeof(RunHistorySaveManager), "LoadHistory", new[] { typeof(string) })
                         ?? throw new MissingMethodException("RunHistorySaveManager.LoadHistory(string) not found");
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(RelicStatsSavePatches), nameof(AfterLoadHistory)));
        }

        static void PatchLoadAllRunHistoryNames(Harmony harmony) {
            var target = AccessTools.DeclaredMethod(typeof(RunHistorySaveManager), "LoadAllRunHistoryNames", Type.EmptyTypes)
                         ?? throw new MissingMethodException("RunHistorySaveManager.LoadAllRunHistoryNames() not found");
            harmony.Patch(target, postfix: new HarmonyMethod(typeof(RelicStatsSavePatches), nameof(AfterLoadAllRunHistoryNames)));
        }

        static void AfterSaveRun(RunSaveManager __instance) {
            try {
                var path = GetProperty<string>(__instance, "CurrentRunSavePath");
                if (string.IsNullOrEmpty(path)) return;

                RelicStatsPersistence.SaveSnapshot(path, GetField<object>(__instance, "_saveStore"));
            } catch { }
        }

        static void AfterLoadRunSave(RunSaveManager __instance, ReadSaveResult<SerializableRun> __result) {
            try {
                if (__result is not { Success: true, SaveData: { } save }) return;
                var path = GetProperty<string>(__instance, "CurrentRunSavePath");
                if (string.IsNullOrEmpty(path)) return;
                runSources.AddOrUpdate(save, new RunSource(path, GetField<ISaveStore>(__instance, "_saveStore")));
            } catch (Exception ex) { ModLog.Exception("Remember run sidecar", ex); }
        }

        static void AfterInitializeSavedRun(SerializableRun save) {
            try {
                var source = runSources.GetValue(save, _ => new RunSource(null, null));
                if (source.InitializedSession == RelicTracker.RunSessionId) return;

                // A run can predate the mod or be supplied by another loader. Clear the old
                // counters and archive metadata even when there's no usable snapshot to read.
                RelicTracker.StartNewRunSession("InitializeSavedRun");
                if (source.Path != null)
                    RelicStatsPersistence.RestoreRunSnapshot(source.Path, source.Store);
                source.InitializedSession = RelicTracker.RunSessionId;
            } catch (Exception ex) { ModLog.Exception("Restore run sidecar", ex); }
        }

        static void AfterSaveHistoryInternal(RunHistorySaveManager __instance, string path, string content) {
            try {
                if (string.IsNullOrEmpty(path)) return;
                RelicStatsPersistence.SaveSnapshot(path, GetField<object>(__instance, "_saveStore"));
            } catch { }
        }

        static void AfterLoadHistory(RunHistorySaveManager __instance, string fileName, ReadSaveResult<RunHistory> __result) {
            try {
                if (!__result.Success || __result.SaveData is not { } history) return;
                historySnapshots.TryAdd(history, CreateHistorySnapshot(__instance, fileName));
            } catch { }
        }

        internal static RelicStatsPersistence.SnapshotEnvelope? GetHistorySnapshot(NRunHistory screen) {
            var history = RunHistoryRelicTooltipPatch.SelectedRun(screen);
            if (history == null) return null;

            return historySnapshots.GetValue(history, run => {
                // Run History Plus can deserialize a history file without calling LoadHistory.
                // Use the same file name as RunHistorySaveManager.SaveHistory.
                var manager = GetField<RunHistorySaveManager>(SaveManager.Instance, "_runHistorySaveManager");
                var fileName = run.StartTime.ToString(CultureInfo.InvariantCulture) + ".run";
                return CreateHistorySnapshot(manager, fileName);
            }).Value;
        }

        static Lazy<RelicStatsPersistence.SnapshotEnvelope?> CreateHistorySnapshot(RunHistorySaveManager? manager, string fileName) {
            var directory = manager == null ? null : GetProperty<string>(manager, "HistoryPath");
            var path = string.IsNullOrEmpty(directory) ? null : Path.Combine(directory, fileName);
            var store = manager == null ? null : GetField<ISaveStore>(manager, "_saveStore");
            return new(() => path == null ? null : RelicStatsPersistence.LoadHistorySnapshot(path, store));
        }

        static void AfterLoadAllRunHistoryNames(List<string> __result) {
            try {
                __result?.RemoveAll(name => (name ?? string.Empty).EndsWith(".relicstats.json", StringComparison.OrdinalIgnoreCase));
            } catch { }
        }

        // Minimal helper for property access without needing explicit references to game assemblies.
        static T? GetProperty<T>(object obj, string name) {
            try {
                var getter = AccessTools.PropertyGetter(obj.GetType(), name) ?? AccessTools.Method(obj.GetType(), "get_" + name);
                if (getter == null) return default;
                return (T?)getter.Invoke(obj, null);
            } catch { return default; }
        }

        static T? GetField<T>(object obj, string name) {
            try {
                var field = AccessTools.Field(obj.GetType(), name);
                if (field == null) return default;
                return (T?)field.GetValue(obj);
            } catch { return default; }
        }
    }
}
