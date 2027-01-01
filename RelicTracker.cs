using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using System.Threading;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using StatTheRelics.RelicStats;
using StatTheRelics;

public static class RelicTracker {
    public class RelicData {
        public readonly ConcurrentDictionary<string,int> Counters = new();
        public readonly ConcurrentDictionary<string,string> TextStats = new();
    }

    static ConcurrentDictionary<string, RelicData> dataByType = new();
    static volatile bool runActive;
    static int runSessionId;
    internal static int RunSessionId => Volatile.Read(ref runSessionId);
    static string bannerNote = string.Empty;
    static volatile bool rawDisplayMode;
    static bool statsUnavailable;
    static readonly IReadOnlyDictionary<string, int> emptyCounters = new Dictionary<string, int>();
    static readonly IReadOnlyDictionary<string, string> emptyTextStats = new Dictionary<string, string>();

    public static RelicData? GetOrCreate(object? relic) {
        return GetOrCreate(relic, null);
    }

    public static RelicData? GetOrCreateForOwner(object? relic, Player? owner) {
        return GetOrCreate(relic, owner);
    }

    static RelicData? GetOrCreate(object? relic, Player? ownerOverride) {
        var typeKey = GetTypeKey(relic);
        if (typeKey == null) return null;
        var instanceKey = GetInstanceKey(relic, ownerOverride);
        if (instanceKey == null) return null;
        return dataByType.GetOrAdd(instanceKey, _ => {
            var rd = new RelicData();
            var defaults = RelicStatsRegistry.GetDefaultCounters(typeKey);
            if (!string.Equals(instanceKey, typeKey, StringComparison.Ordinal)
                && dataByType.TryGetValue(typeKey, out var legacy)) {
                foreach (var counter in legacy.Counters) {
                    // Do not migrate the old generic Flash counter into a
                    // relic whose current definition tracks different stats.
                    if (string.Equals(counter.Key, "Flashes", StringComparison.OrdinalIgnoreCase)
                        && (defaults == null || !defaults.Any(key => string.Equals(key, "Flashes", StringComparison.OrdinalIgnoreCase)))) {
                        continue;
                    }
                    rd.Counters[counter.Key] = counter.Value;
                }
                foreach (var textStat in legacy.TextStats) rd.TextStats[textStat.Key] = textStat.Value;
            }

            if (defaults != null) {
                foreach (var key in defaults) {
                    if (!string.IsNullOrWhiteSpace(key)) rd.Counters.TryAdd(key, 0);
                }
            }
            return rd;
        });
    }

    public static void AddAmount(object relic, string key, int amount) {
        try {
            if (relic == null) return;
            if (IsRelicGone(relic)) return;
            if (amount == 0) return;
            var instanceKey = GetInstanceKey(relic);
            if (instanceKey == null) return;
            var d = GetOrCreate(relic);
            if (d == null) return;
            d.Counters.AddOrUpdate(key, amount, (_, old) => old + amount);
        } catch { }
    }

    static bool IsRelicGone(object relic) {
        try {
            var isMeltedRaw = ReflectionUtil.GetMemberValue(relic, "IsMelted");
            if (isMeltedRaw is bool isMelted && isMelted) return true;

            var removedRaw = ReflectionUtil.GetMemberValue(relic, "HasBeenRemovedFromState");
            if (removedRaw is bool removed && removed) return true;

            return false;
        } catch {
            return false;
        }
    }

    public static void SetText(object relic, string key, string value) {
        try {
            if (relic == null) return;
            if (IsRelicGone(relic)) return;
            if (string.IsNullOrWhiteSpace(key)) return;
            if (string.IsNullOrWhiteSpace(value)) return;
            var instanceKey = GetInstanceKey(relic);
            if (instanceKey == null) return;
            var d = GetOrCreate(relic);
            if (d == null) return;
            d.TextStats[key] = value;
        } catch { }
    }

    public static string? GetText(object relic, string key) {
        try {
            if (relic == null) return null;
            if (string.IsNullOrWhiteSpace(key)) return null;
            var typeKey = GetTypeKey(relic);
            if (typeKey == null || !TryGetDataForRelic(dataByType, relic, typeKey, out var d) || d == null) return null;
            return d.TextStats.TryGetValue(key, out var value) ? FormatStoredTextValue(value) : null;
        } catch { return null; }
    }

    public static string? GetStoredText(object relic, string key) {
        try {
            if (relic == null || string.IsNullOrWhiteSpace(key)) return null;
            var typeKey = GetTypeKey(relic);
            if (typeKey == null || !TryGetDataForRelic(dataByType, relic, typeKey, out var d) || d == null) return null;
            return d.TextStats.TryGetValue(key, out var value) ? value : null;
        } catch { return null; }
    }

    static string FormatStoredTextValue(string value) {
        return RelicNameUtil.FormatStoredRelicList(DeckUtil.FormatStoredCardList(value));
    }

    static Dictionary<string, string> FormatStoredTextStats(IReadOnlyDictionary<string, string> textStats) {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in textStats) result[pair.Key] = FormatStoredTextValue(pair.Value);
        return result;
    }

    public static int GetCounter(object? relic, string key) {
        try {
            if (relic == null || string.IsNullOrWhiteSpace(key)) return 0;
            var typeKey = GetTypeKey(relic);
            if (typeKey == null || !TryGetDataForRelic(dataByType, relic, typeKey, out var d) || d == null) return 0;
            return d.Counters.TryGetValue(key, out var value) ? value : 0;
        } catch { return 0; }
    }

    public static void StartNewRunSession(string reason = "start") {
        dataByType = new ConcurrentDictionary<string, RelicData>();
        Interlocked.Increment(ref runSessionId);
        runActive = true;
        bannerNote = string.Empty;
        rawDisplayMode = false;
        statsUnavailable = false;
        RelicStatsPersistence.ClearRunMetadata();
    }

    public static void MarkOutOfRun(string reason = "inactive") {
        runActive = false;
        bannerNote = string.Empty;
        rawDisplayMode = false;
        statsUnavailable = false;
        RelicStatsPersistence.ClearRunMetadata();
    }

    public static bool IsRunActive => runActive;

    public static string FormatTooltipAppend(object? relic) {
        try {
            if (!runActive || statsUnavailable) return string.Empty;
            var typeKey = GetTypeKey(relic);
            if (typeKey == null) return string.Empty;

            if (rawDisplayMode) {
                if (!TryGetDataForRelic(dataByType, relic, typeKey, out var saved) || saved == null) return string.Empty;
                return FormatTooltip(typeKey, saved.Counters, saved.TextStats, false, true, bannerNote);
            }
            var data = GetOrCreate(relic);
            return FormatTooltip(typeKey, data?.Counters, data?.TextStats, false, false, bannerNote);
        } catch { return string.Empty; }
    }

    internal static string FormatHistoryTooltipAppend(object? relic, RelicStatsPersistence.SnapshotEnvelope? snapshot) {
        if (snapshot == null || snapshot.StatsUnavailable) return string.Empty;
        var typeKey = GetTypeKey(relic);
        if (typeKey == null) return string.Empty;

        var instanceKey = GetInstanceKey(relic);
        bool HasEntry(string id) => snapshot.Counters?.ContainsKey(id) == true
            || snapshot.TextStats?.ContainsKey(id) == true;
        var key = instanceKey ?? typeKey;
        if (!HasEntry(key)) {
            // Only older snapshots used a shared type key. Missing owner data is not a zero.
            if (!HasEntry(typeKey)) return string.Empty;
            var prefix = typeKey + ownerKeySeparator;
            if (snapshot.Counters?.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal)) == true
                || snapshot.TextStats?.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal)) == true)
                return string.Empty;
            key = typeKey;
        }
        return FormatTooltip(typeKey, snapshot.Counters?.GetValueOrDefault(key),
            snapshot.TextStats?.GetValueOrDefault(key), true, snapshot.RawDisplay, snapshot.Note);
    }

    static string FormatTooltip(
        string typeKey,
        IReadOnlyDictionary<string, int>? counters,
        IReadOnlyDictionary<string, string>? storedTextStats,
        bool historyMode,
        bool rawDisplay,
        string note
    ) {
        counters ??= emptyCounters;
        storedTextStats ??= emptyTextStats;
        var def = RelicStatsRegistry.GetDefinition(typeKey);
        var changed = RelicStatsRegistry.IsImplementationChanged(typeKey);
        if (rawDisplay) {
            var saved = FormatSavedStats(changed ? null : def, counters, storedTextStats, historyMode);
            return FormatWithHeader(saved + "\n" + Localization.Get("Version mismatch. Stats may be off."));
        }

        var historyNote = historyMode ? note : string.Empty;
        if (changed) {
            var fallbackBody = FormatImplementationChanged(counters, historyMode, historyNote);
            return FormatWithHeader(Localization.TranslateTooltip(fallbackBody));
        }

        var textStats = FormatStoredTextStats(storedTextStats);
        var body = def != null
            ? def.Format(counters, textStats, historyMode, historyNote)
            : BaseRelicStats.FormatDefault(RelicStatsRegistry.DefaultCounters, counters, historyMode, historyNote);

        var bodyText = Localization.TranslateTooltip((body ?? string.Empty).TrimEnd());
        return FormatWithHeader(bodyText);
    }

    static bool IsFlash(string key) => string.Equals(key, "Flashes", StringComparison.OrdinalIgnoreCase);

    static string FormatSavedStats(
        BaseRelicStats? definition,
        IReadOnlyDictionary<string, int> counters,
        IReadOnlyDictionary<string, string> storedTextStats,
        bool historyMode
    ) {
        var textStats = FormatStoredTextStats(storedTextStats);
        var hasDetails = counters.Keys.Any(key => !IsFlash(key)) || textStats.Values.Any(v => !string.IsNullOrWhiteSpace(v));
        if (hasDetails && counters.Keys.Any(IsFlash)) {
            counters = counters.Where(pair => !IsFlash(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        }

        // Reuse the usual layout only when it can represent the saved fields. A newer
        // definition may add default zeros (Fiddle) or omit retired fields entirely.
        if (hasDetails && definition != null) {
            var keys = definition.DefaultCounters;
            if (keys.Count == counters.Count && keys.All(counters.ContainsKey)) {
                var body = definition.Format(counters, textStats, historyMode, string.Empty).TrimEnd();
                // Some layouts show card names in place of the count (e.g. Precise Scissors).
                // Keep the number when the older save lacks that list.
                var showsCounters = counters.All(pair =>
                    body.Contains($"{pair.Key}: {pair.Value}", StringComparison.Ordinal)
                    || (textStats.TryGetValue(pair.Key, out var list) && !string.IsNullOrWhiteSpace(list)));
                var showsText = textStats.Values.All(value =>
                    string.IsNullOrWhiteSpace(value) || body.Contains(value, StringComparison.Ordinal));
                if (showsCounters && showsText) return Localization.TranslateTooltip(body);
            }
        }

        var sb = new StringBuilder();
        foreach (var pair in counters.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)) {
            sb.AppendLine($"{Localization.Get(pair.Key)}: {pair.Value}");
        }
        foreach (var pair in textStats.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)) {
            if (!string.IsNullOrWhiteSpace(pair.Value))
                sb.AppendLine($"{Localization.Get(pair.Key)}: {pair.Value}");
        }
        return sb.Length > 0 ? sb.ToString().TrimEnd() : Localization.Get("No stored values for this relic");
    }

    static string FormatImplementationChanged(
        IReadOnlyDictionary<string, int> counters,
        bool historyMode,
        string note
    ) {
        var sb = new StringBuilder();
        if (historyMode && !string.IsNullOrWhiteSpace(note)) sb.AppendLine(note.TrimEnd());
        sb.AppendLine("Relic implementation changed");
        sb.Append($"Flashes: {(counters.TryGetValue("Flashes", out var flashes) ? flashes : 0)}");
        return sb.ToString();
    }

    static string FormatWithHeader(string bodyText) {
        try {
            bodyText = (bodyText ?? string.Empty).TrimEnd();
            var header = Localization.Get(ModLog.RelicStatsHeader ?? string.Empty);
            if (string.IsNullOrWhiteSpace(header)) return bodyText;
            if (string.IsNullOrEmpty(bodyText)) return header;

            var sb = new StringBuilder();
            sb.AppendLine(header);
            sb.Append(bodyText);
            return sb.ToString();
        } catch { return string.Empty; }
    }

    // Check if we already have data for this instance without creating new entry
    public static bool HasData(object? relic) {
        try {
            var typeKey = GetTypeKey(relic);
            if (typeKey == null) return false;
            if (TryGetDataForRelic(dataByType, relic, typeKey, out var d) && d != null) {
                return d.Counters.Count > 0 || d.TextStats.Count > 0;
            }
            return false;
        } catch { return false; }
    }

    public static Dictionary<string, Dictionary<string,int>> ExportSnapshot() {
        var result = new Dictionary<string, Dictionary<string, int>>();
        // GetOrCreate seeds defaults using the relic type. Looking them up again with
        // a player-qualified key used to insert a spurious Flashes: 0 in each save.
        foreach (var kv in dataByType) {
            result[kv.Key] = new Dictionary<string, int>(kv.Value.Counters);
        }
        return result;
    }

    public static Dictionary<string, Dictionary<string,string>> ExportTextSnapshot() {
        var result = new Dictionary<string, Dictionary<string, string>>();
        foreach (var kv in dataByType) {
            result[kv.Key] = new Dictionary<string, string>(kv.Value.TextStats);
        }
        return result;
    }

    internal static void LoadRunSnapshot(RelicStatsPersistence.SnapshotEnvelope snapshot) {
        var data = new ConcurrentDictionary<string, RelicData>(StringComparer.Ordinal);
        if (snapshot.Counters != null) {
            foreach (var (key, counters) in snapshot.Counters) {
                var entry = new RelicData();
                foreach (var (name, value) in counters) entry.Counters[name] = value;
                data[key] = entry;
            }
        }
        if (snapshot.TextStats != null) {
            foreach (var (key, textStats) in snapshot.TextStats) {
                var entry = data.GetOrAdd(key, _ => new RelicData());
                foreach (var (name, value) in textStats) entry.TextStats[name] = value;
            }
        }

        dataByType = data;
        Interlocked.Increment(ref runSessionId);
        bannerNote = snapshot.RawDisplay ? snapshot.Note : string.Empty;
        statsUnavailable = snapshot.StatsUnavailable;
        rawDisplayMode = snapshot.RawDisplay;
        runActive = true;
    }

    public static class RelicPatches {
        public static void ApplyDynamicPatches(Harmony harmony) {
            try {
                var relicModelType = AccessTools.TypeByName("MegaCrit.Sts2.Core.Models.RelicModel");
                if (relicModelType != null) {
                    // Flash() forwards to this overload. Direct targeted flashes use it too.
                    var flash = AccessTools.DeclaredMethod(relicModelType, "Flash",
                        new[] { typeof(IEnumerable<MegaCrit.Sts2.Core.Entities.Creatures.Creature>) });
                    if (flash != null) {
                        try { harmony.Patch(flash, prefix: new HarmonyMethod(typeof(RelicPatches), nameof(CountFlashPrefix))); }
                        catch (Exception ex) { ModLog.Exception("RelicModel.Flash", ex); }
                    }

                    // Seed tracker entries when relics are obtained so 0-value counters can still render.
                    var afterObtained = AccessTools.Method(relicModelType, "AfterObtained");
                    if (afterObtained != null) {
                        try {
                            harmony.Patch(afterObtained, postfix: new HarmonyMethod(typeof(RelicPatches).GetMethod(nameof(AfterObtainedPostfix), BindingFlags.Static | BindingFlags.NonPublic)));
                        } catch (Exception ex) {
                            ModLog.Info($"RelicTracker: failed to patch RelicModel.AfterObtained - {ex.GetType().Name}: {ex.Message}");
                        }
                    } else {
                        ModLog.Info("RelicTracker: RelicModel.AfterObtained not found");
                    }
                }
            } catch { }
        }

        static void CountFlashPrefix(object __instance) {
            try {
                var tk = GetTypeKey(__instance);
                if (tk == null) return;
                var def = RelicStatsRegistry.GetDefinition(tk);
                // Generic Flash statistics are reserved for relics without a
                // dedicated definition, or whose dedicated patch group failed
                // and was explicitly put into the generic fallback mode.
                if (def != null && !RelicStatsRegistry.IsImplementationChanged(tk)) return;
                AddAmount(__instance, "Flashes", 1);
            } catch { }
        }

        static void AfterObtainedPostfix(object __instance) {
            try {
                var tk = GetTypeKey(__instance);
                if (tk == null) return;
                GetOrCreate(__instance);
            } catch { }
        }

    }

    static readonly string relicNamespaceToken = ".Relics";
    const string ownerKeySeparator = "|player:";

    static bool TryGetDataForRelic(ConcurrentDictionary<string, RelicData> source, object? relic, string typeKey, out RelicData? data) {
        data = null;
        var instanceKey = GetInstanceKey(relic);
        if (instanceKey != null && source.TryGetValue(instanceKey, out data)) return true;
        return source.TryGetValue(typeKey, out data);
    }

    static string? GetInstanceKey(object? relic, Player? ownerOverride = null) {
        try {
            if (relic == null) return null;
            var typeKey = GetTypeKey(relic);
            if (typeKey == null) return null;
            var owner = ownerOverride ?? (relic as RelicModel)?.Owner;
            return owner == null ? typeKey : typeKey + ownerKeySeparator + owner.NetId;
        } catch {
            return GetTypeKey(relic);
        }
    }

    static string? GetTypeKey(object? relic) {
        try {
            if (relic == null) return null;
            var type = relic.GetType();
            var ns = type.Namespace ?? string.Empty;
            if (ns.IndexOf(relicNamespaceToken, StringComparison.OrdinalIgnoreCase) < 0) return null;
            return type.FullName;
        } catch { return null; }
    }

}
