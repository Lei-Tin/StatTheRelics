using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using MegaCrit.Sts2.Core.Saves;

namespace StatTheRelics.RelicStats {
    // Handles saving/loading relic counter snapshots alongside run saves and run history files.
    internal static class RelicStatsPersistence {
        internal sealed class SnapshotEnvelope {
            public string ModVersion { get; set; } = string.Empty;
            public string GameVersion { get; set; } = string.Empty;
            public string GameBuild { get; set; } = string.Empty;
            public Dictionary<string, Dictionary<string, int>> Counters { get; set; } = new();
            public Dictionary<string, Dictionary<string, string>> TextStats { get; set; } = new();
            public string Note { get; set; } = string.Empty;
            public bool StatsUnavailable { get; set; }
            public bool RawDisplay { get; set; }
        }

        static readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = false };
        static readonly string currentModVersion = GetCurrentModVersion();
        static readonly string currentGameVersion = GetCurrentGameVersion();
        static readonly string currentGameBuild = GetCurrentGameBuild();

        public static void SaveSnapshot(string basePath, object? saveStore = null) {
            try {
                var snapshot = RelicTracker.ExportSnapshot();
                var textSnapshot = RelicTracker.ExportTextSnapshot();
                var archived = RelicTracker.ArchivedRun;
                var envelope = new SnapshotEnvelope {
                    ModVersion = archived?.ModVersion ?? currentModVersion,
                    GameVersion = archived?.GameVersion ?? currentGameVersion,
                    GameBuild = archived?.GameBuild ?? currentGameBuild,
                    Counters = snapshot,
                    TextStats = textSnapshot,
                    Note = archived?.Note ?? string.Empty,
                    RawDisplay = archived?.RawDisplay == true
                };
                var json = JsonSerializer.Serialize(envelope, jsonOptions);
                var path = SidecarPath(basePath);

                if (TryWriteWithSaveStore(saveStore, path, json)) return;

                var physicalPath = PhysicalSidecarPath(basePath);
                var dir = Path.GetDirectoryName(physicalPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(physicalPath, json);
            } catch (Exception ex) {
                ModLog.Info($"RelicStatsPersistence: failed to save sidecar for {basePath} - {ex.Message}");
            }
        }

        internal static void RestoreRunSnapshot(string basePath, object? saveStore) {
            if (LoadEnvelope(basePath, "run", saveStore) is not { } env) return;
            RelicTracker.LoadRunSnapshot(env);
        }

        internal static SnapshotEnvelope? LoadHistorySnapshot(string basePath, ISaveStore? saveStore) =>
            LoadEnvelope(basePath, "history", saveStore);

        static SnapshotEnvelope? LoadEnvelope(string basePath, string label, object? saveStore = null) {
            try {
                var path = SidecarPath(basePath);
                string? json = null;
                var saveStoreType = saveStore?.GetType().FullName ?? "null";

                ModLog.Info($"RelicStatsPersistence: loading {label} sidecar basePath={basePath}, sidecarPath={path}, saveStore={saveStoreType}");

                if (TryReadWithSaveStore(saveStore, path, label, out var storeJson)) {
                    json = storeJson;
                } else {
                    var physicalPath = PhysicalSidecarPath(basePath);
                    var physicalExists = File.Exists(physicalPath);
                    ModLog.Info($"RelicStatsPersistence: physical fallback {label} path={physicalPath}, exists={physicalExists}");
                    if (!physicalExists) return null;
                    json = File.ReadAllText(physicalPath);
                    ModLog.Info($"RelicStatsPersistence: physical read {label} path={physicalPath}, length={json.Length}");
                }

                if (string.IsNullOrWhiteSpace(json)) return null;

                var env = JsonSerializer.Deserialize<SnapshotEnvelope>(json, jsonOptions);
                if (env == null) return null;
                if (!MatchesMod(env) || !MatchesGame(env)) MarkAsArchivedSnapshot(env);
                return env;
            } catch (Exception ex) {
                ModLog.Info($"RelicStatsPersistence: failed to load sidecar for {label} - {ex.Message}");
                return null;
            }
        }

        static string SidecarPath(string basePath) {
            var normalized = NormalizeStorePath(basePath);
            var dir = GetDirectoryName(normalized);
            var fileName = GetFileName(normalized);
            if (string.IsNullOrWhiteSpace(fileName)) return normalized + ".relicstats.json";

            return string.IsNullOrWhiteSpace(dir)
                ? "relicstats/" + fileName + ".relicstats.json"
                : dir + "/relicstats/" + fileName + ".relicstats.json";
        }

        static string PhysicalSidecarPath(string basePath) {
            var logicalSidecar = SidecarPath(basePath);
            try {
                return Path.IsPathRooted(logicalSidecar) ? logicalSidecar : Path.GetFullPath(logicalSidecar);
            } catch {
                return logicalSidecar;
            }
        }

        static bool TryWriteWithSaveStore(object? saveStore, string path, string json) {
            if (saveStore is not ISaveStore store) return false;
            try {
                var dir = GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(dir)) store.CreateDirectory(dir);
                store.WriteFile(path, json);
                return true;
            } catch {
                return false;
            }
        }

        static bool TryReadWithSaveStore(object? saveStore, string path, string label, out string? json) {
            json = null;
            if (saveStore is not ISaveStore store) {
                var saveStoreType = saveStore?.GetType().FullName ?? "null";
                ModLog.Info($"RelicStatsPersistence: no ISaveStore for {label} sidecar path={path}, saveStore={saveStoreType}");
                return false;
            }
            try {
                var exists = store.FileExists(path);
                ModLog.Info($"RelicStatsPersistence: ISaveStore FileExists {label} path={path}, exists={exists}, store={store.GetType().FullName}");
                if (!exists) return false;
                json = store.ReadFile(path);
                ModLog.Info($"RelicStatsPersistence: ISaveStore read {label} path={path}, length={json?.Length ?? 0}");
                return true;
            } catch (Exception ex) {
                ModLog.Info($"RelicStatsPersistence: ISaveStore read failed for {label} path={path} - {ex.GetType().Name}: {ex.Message}");
                json = null;
                return false;
            }
        }

        static string? GetDirectoryName(string path) {
            if (string.IsNullOrWhiteSpace(path)) return null;
            var slash = path.LastIndexOf('/');
            var backslash = path.LastIndexOf('\\');
            var index = Math.Max(slash, backslash);
            return index > 0 ? path[..index] : null;
        }

        static string? GetFileName(string path) {
            if (string.IsNullOrWhiteSpace(path)) return null;
            var slash = path.LastIndexOf('/');
            var backslash = path.LastIndexOf('\\');
            var index = Math.Max(slash, backslash);
            return index >= 0 && index < path.Length - 1 ? path[(index + 1)..] : path;
        }

        static string NormalizeStorePath(string path) {
            return (path ?? string.Empty).Replace('\\', '/');
        }

        static void MarkAsArchivedSnapshot(SnapshotEnvelope env) {
            // Localize the mismatch notice when hovering, even for older saves with a long Note.
            env.StatsUnavailable = false;
            env.RawDisplay = true;
        }

        static bool MatchesMod(SnapshotEnvelope env) =>
            string.Equals(NormalizeVersion(env.ModVersion), currentModVersion, StringComparison.Ordinal);

        static bool MatchesGame(SnapshotEnvelope env) =>
            IsKnownVersion(env.GameBuild) && IsKnownVersion(currentGameBuild)
                ? string.Equals(env.GameBuild, currentGameBuild, StringComparison.OrdinalIgnoreCase)
                : IsKnownVersion(env.GameVersion) && IsKnownVersion(currentGameVersion)
                    && string.Equals(NormalizeVersion(env.GameVersion), currentGameVersion, StringComparison.Ordinal);

        internal static string FormatVersionNotice(SnapshotEnvelope env) {
            // Use the same comparison as loading. The game can ship different builds under one version.
            var lines = new List<string>(3);
            if (!MatchesMod(env)) {
                lines.Add(Localization.Format("[gold]Mod[/gold]  {0} → {1}",
                    DisplayVersion(env.ModVersion), DisplayVersion(currentModVersion)));
            }
            if (!MatchesGame(env)) {
                var saved = DisplayVersion(env.GameVersion);
                var current = DisplayVersion(currentGameVersion);
                if (saved != current)
                    lines.Add(Localization.Format("[gold]Game[/gold]  {0} → {1}", saved, current));
                else if (IsKnownVersion(currentGameVersion))
                    lines.Add(Localization.Format("[gold]Game[/gold]  {0} (build differs)", current));
                else
                    lines.Add(Localization.Get("[gold]Game version unknown[/gold]"));
            }
            if (lines.Count == 0) return string.Empty;
            lines.Add(Localization.Get("Stats may be off."));
            return string.Join("\n", lines);
        }

        static string DisplayVersion(string? version) {
            var normalized = NormalizeVersion(version);
            return IsKnownVersion(normalized) ? normalized : Localization.Get("Unknown");
        }

        static bool IsKnownVersion(string? value) {
            return !string.IsNullOrWhiteSpace(value)
                && !string.Equals(value.Trim(), "unknown", StringComparison.OrdinalIgnoreCase);
        }

        static string GetCurrentModVersion() {
            try {
                var asm = typeof(RelicStatsPersistence).Assembly;
                var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                var normalizedInfo = NormalizeVersion(info);
                if (!string.IsNullOrWhiteSpace(normalizedInfo)) return normalizedInfo;

                var version = asm.GetName().Version;
                if (version != null) return $"{version.Major}.{version.Minor}.{version.Build}";
            } catch { }

            return "unknown";
        }

        static string NormalizeVersion(string? version) {
            if (string.IsNullOrWhiteSpace(version)) return string.Empty;
            var value = version.Trim();
            var metadataIndex = value.IndexOf('+');
            if (metadataIndex >= 0) value = value[..metadataIndex];
            return value;
        }

        static string GetCurrentGameVersion() {
            try {
                var modManager = Type.GetType("MegaCrit.Sts2.Core.Modding.ModManager, sts2", throwOnError: false);
                var field = modManager?.GetField("_gameVersion", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var value = field?.GetValue(null)?.ToString();
                var normalized = NormalizeVersion(value);
                if (!string.IsNullOrWhiteSpace(normalized)) return normalized;
            } catch { }

            return "unknown";
        }

        static string GetCurrentGameBuild() {
            try {
                return typeof(MegaCrit.Sts2.Core.Models.RelicModel).Assembly.ManifestModule.ModuleVersionId.ToString("D");
            } catch {
                return "unknown";
            }
        }
    }
}
