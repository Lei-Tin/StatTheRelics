using Godot;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using HarmonyLib;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;
using StatTheRelics.RelicStats;
using System.IO;
using System.Linq;

public partial class Probe : Node
{
    static readonly string dir = System.Environment.GetEnvironmentVariable("RELIC_TEST_DATA") ??
        throw new InvalidOperationException("Use Run.ps1 to select the installed game assemblies.");
    public override void _Ready()
    {
        AssemblyLoadContext.GetLoadContext(typeof(Probe).Assembly)!.Resolving += (context, name) =>
        {
            var path = Path.Combine(dir, name.Name + ".dll");
            return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        };
        try { Test(); GD.Print("CHECK finished"); GetTree().Quit(); }
        catch (Exception ex) { GD.Print("FAIL " + ex); GetTree().Quit(1); }
    }
    static Task<IEnumerable<DamageResult>> replaced = Task.FromResult(Enumerable.Empty<DamageResult>());
    static bool Skip(CardModel? cardSource, decimal amount, ref Task<IEnumerable<DamageResult>> __result) { if (cardSource is StrikeRegent) GD.Print("CHECK StrikeRegent reached Damage amount=" + amount); __result = replaced; return false; }
    static T Empty<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static TaskCompletionSource? delayedEnergy;
    static bool HoldEnergy(ref Task __result)
    {
        if (delayedEnergy == null) return true;
        __result = delayedEnergy.Task;
        return false;
    }
    static decimal gainFactor;
    static void ScaleGain(ref decimal __result) => __result *= gainFactor;
    static bool Yes(ref bool __result) { __result = true; return false; }
    static bool No(ref bool __result) { __result = false; return false; }
    public class CombatProxy : DispatchProxy
    {
        public Player[] Party = Array.Empty<Player>();
        public AbstractModel[] Models = Array.Empty<AbstractModel>();
        protected override object? Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
        {
            "IterateHookListeners" => Models,
            "get_Players" => Party,
            "get_CurrentSide" => CombatSide.Player,
            _ => m.ReturnType.IsValueType ? Activator.CreateInstance(m.ReturnType) : null
        };
    }
    public class Store : DispatchProxy
    {
        public string Json = "";
        public Dictionary<string, string>? Files;
        public int Reads;
        public bool Exists = true;
        protected override object? Invoke(MethodInfo? m, object?[]? args)
        {
            switch (m!.Name)
            {
                case "FileExists": return Exists;
                case "ReadFile": Reads++; return Files == null ? Json : Files[(string)args![0]!];
                case "WriteFile":
                    Json = (string)args![1]!;
                    if (Files != null) Files[(string)args[0]!] = Json;
                    return null;
                default: return null;
            }
        }
    }
    static bool Chinese(ref string __result) { __result = "zhs"; return false; }

    static void CheckArchivedTooltips(Assembly asm, Harmony harmony, Pear pear, Fiddle fiddle, SmallCapsule capsule, FakeSneckoEye eye, PreciseScissors scissors)
    {
        var persistence = asm.GetType("StatTheRelics.RelicStats.RelicStatsPersistence")!;
        var history = AccessTools.Method(typeof(RelicTracker), "FormatHistoryTooltipAppend");
        var store = DispatchProxy.Create<ISaveStore, Store>();
        var files = (Store)(object)store;
        string Hover(RelicModel relic, Dictionary<string, int> counts, Dictionary<string, string>? text = null,
            string modVersion = "1.0.9", string gameVersion = "v0.113.1", string gameBuild = "older", bool raw = false)
        {
            // Synthetic 1.0.9 record, including the redundant Flashes field from older exports.
            var key = relic.GetType().FullName + "|player:" + relic.Owner.NetId;
            files.Json = System.Text.Json.JsonSerializer.Serialize(new {
                ModVersion = modVersion, GameVersion = gameVersion, GameBuild = gameBuild,
                RawDisplay = raw, Note = raw ? "Legacy archived description" : "",
                Counters = new Dictionary<string, Dictionary<string, int>> { [key] = counts },
                TextStats = new Dictionary<string, Dictionary<string, string>> { [key] = text ?? new() }
            });
            var snapshot = AccessTools.Method(persistence, "LoadHistorySnapshot").Invoke(null, new object[] { "old.run", store });
            return (string)history.Invoke(null, new[] { relic, snapshot })!;
        }
        string Lines(string tip) => tip.Replace("\r", "").Replace("\n", " | ");
        var pearStats = new Dictionary<string, int> { ["Max HP Gained"] = 10, ["Flashes"] = 0 };
        var tip = Hover(pear, pearStats);
        GD.Print("CHECK archive pear " + Lines(tip));
        var label = new RichTextLabel { BbcodeEnabled = true };
        try
        {
            label.InstallEffect(new MegaCrit.Sts2.Core.RichTextTags.RichTextPurple());
            label.InstallEffect(new MegaCrit.Sts2.Core.RichTextTags.RichTextGold());
            label.Text = tip;
            GD.Print("CHECK archive parsed " + Lines(label.GetParsedText()));
        }
        finally { label.Free(); }
        GD.Print("CHECK archive old fiddle " + Lines(Hover(fiddle, new() { ["Extra Draws"] = 8, ["Flashes"] = 3 })));
        GD.Print("CHECK archive text " + Lines(Hover(capsule, new() { ["Flashes"] = 2 }, new() { ["Relic Offered"] = "Pear" })));
        GD.Print("CHECK archive flash only " + Lines(Hover(pear, new() { ["Flashes"] = 4 })));
        GD.Print("CHECK archive unknown " + Lines(Hover(pear, new() { ["Old stat"] = 0, ["Flashes"] = 7 }, new() { ["Old name"] = "Echo" })));
        GD.Print("CHECK archive count only " + Lines(Hover(scissors, new() { ["Cards Removed"] = 2 })));
        GD.Print("CHECK archive list " + Lines(Hover(scissors, new() { ["Cards Removed"] = 2 }, new() { ["Cards Removed"] = "Strike, Defend" })));
        var currentMod = (string)AccessTools.Field(persistence, "currentModVersion").GetValue(null)!;
        GD.Print("CHECK archive game only " + Lines(Hover(pear, pearStats, modVersion: currentMod)));
        var currentGame = (string)AccessTools.Field(persistence, "currentGameVersion").GetValue(null)!;
        var build = typeof(RelicModel).Assembly.ManifestModule.ModuleVersionId.ToString("D");
        GD.Print("CHECK archive mod only " + Lines(Hover(pear, pearStats, gameVersion: currentGame, gameBuild: build)));
        GD.Print("CHECK archive build only " + Lines(Hover(pear, pearStats, modVersion: currentMod, gameVersion: currentGame)));
        GD.Print("CHECK archive match " + Lines(Hover(pear, pearStats, modVersion: currentMod, gameVersion: currentGame, gameBuild: build)));
        GD.Print("CHECK archive legacy match " + Lines(Hover(pear, pearStats, modVersion: currentMod + "+old", gameVersion: currentGame, gameBuild: "", raw: true)));
        GD.Print("CHECK archive missing " + Lines(Hover(pear, pearStats, modVersion: "", gameVersion: "", gameBuild: "")));
        var costs = new Dictionary<string, int> { ["0 Cost"] = 1, ["1 Cost"] = 1, ["2 Cost"] = 1, ["3 Cost"] = 1, ["Flashes"] = 4 };
        var custom = Lines(Hover(eye, costs));
        GD.Print("CHECK archive layout " + custom.Replace($"{1.5m:F2}", "1.50"));
        var language = AccessTools.Method(asm.GetType("Localization"), "GetCurrentLanguageCode");
        var chinese = AccessTools.Method(typeof(Probe), nameof(Chinese));
        harmony.Patch(language, prefix: new HarmonyMethod(chinese));
        try
        {
            GD.Print("CHECK archive mod only zhs " + Lines(Hover(pear, pearStats, gameVersion: currentGame, gameBuild: "")));
            GD.Print("CHECK archive pear zhs " + Lines(Hover(pear, pearStats, raw: true)));
        }
        finally { harmony.Unpatch(language, chinese); }

        RelicTracker.StartNewRunSession("archive export");
        RelicTracker.AddAmount(pear, "Max HP Gained", 10);
        GD.Print("CHECK current pear " + Lines(RelicTracker.FormatTooltipAppend(pear)));
        GD.Print("CHECK pear export flash=" + RelicTracker.ExportSnapshot().Values.Single().ContainsKey("Flashes"));
        AccessTools.Method(persistence, "RestoreRunSnapshot").Invoke(null, new object[] { "old.run", store });
        GD.Print("CHECK resumed pear " + Lines(RelicTracker.FormatTooltipAppend(pear)));
        GD.Print("CHECK resumed missing hidden=" + string.IsNullOrEmpty(RelicTracker.FormatTooltipAppend(fiddle)));
        GD.Print("CHECK original flash preserved=" + RelicTracker.ExportSnapshot().Values.Single().ContainsKey("Flashes"));
        AccessTools.Method(persistence, "SaveSnapshot").Invoke(null, new object[] { "resaved.run", store });
        using var saved = System.Text.Json.JsonDocument.Parse(files.Json!);
        var root = saved.RootElement;
        GD.Print($"CHECK archive resaved {root.GetProperty("ModVersion").GetString()} {root.GetProperty("GameVersion").GetString()} {root.GetProperty("GameBuild").GetString()}");
    }

    static void Test()
    {
        TestMode.IsOn = true;
        var asm = typeof(ModEntry).Assembly;
        GD.Print("CHECK build " + asm.GetName().Version);
        // Simulate an earlier mod taking ownership of Damage. Keep the real Strike and AttackCommand.
        var harmony = new Harmony("isolated.probe");
        var damage = typeof(CreatureCmd).GetMethods().Single(m => m.Name == "Damage" && m.GetParameters()[1].ParameterType == typeof(IEnumerable<DamageTargetData>));
        harmony.Patch(damage, prefix: new HarmonyMethod(typeof(Probe), nameof(Skip)) { priority = Priority.First });
        // The headless probe bypasses ModManager.Initialize, which normally sets this from release_info.json.
        using var release = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "..", "release_info.json")));
        var gameVersion = MegaCrit.Sts2.Core.Debug.SemanticVersion.FromString(release.RootElement.GetProperty("version").GetString()!);
        AccessTools.Field(typeof(MegaCrit.Sts2.Core.Modding.ModManager), "_gameVersion").SetValue(null, gameVersion);
        ModEntry.Initialize();
        try
        {
            var result = CreatureCmd.Damage(null!, Array.Empty<DamageTargetData>(), 6m, ValueProp.Move, null, null, null);
            GD.Print("CHECK replaced damage sameTask=" + ReferenceEquals(replaced, result) + " success=" + result.IsCompletedSuccessfully);
        }
        catch (Exception ex) { GD.Print("CHECK damage exception " + ex.ToString().Split('\n')[0] + " " + ex.StackTrace?.Split('\n')[0]); }
        var p = Empty<Player>(); var c = Empty<Creature>();
        AccessTools.Field(typeof(Player), "<Creature>k__BackingField").SetValue(p, c);
        T Owned<T>() where T : RelicModel, new()
        {
            ModelDb.Inject(typeof(T)); var r = (T)ModelDb.Relic<T>().ToMutable(); r.Owner = p; return r;
        }
        RelicTracker.StartNewRunSession("probe");
        var rod = Owned<TungstenRod>();
        var st = DispatchProxy.Create<ICombatState, CombatProxy>();
        c.CombatState = st; ((CombatProxy)(object)st).Party = new[] { p };
        AccessTools.Field(typeof(Creature), "<Side>k__BackingField").SetValue(c, CombatSide.Player);
        AccessTools.Field(typeof(Player), "<PlayerCombatState>k__BackingField").SetValue(p, Empty<PlayerCombatState>());
        foreach (var name in new[] { "IsInProgress", "IsOverOrEnding", "ShouldSkipCombatEffect" })
        {
            harmony.Patch(AccessTools.PropertyGetter(typeof(CombatManager), name), prefix: new HarmonyMethod(typeof(Probe), name == "IsInProgress" ? nameof(Yes) : nameof(No)));
        }
        try
        {
            AccessTools.Field(typeof(Creature), "_currentHp").SetValue(c, 60);
            AccessTools.Field(typeof(Creature), "<Player>k__BackingField").SetValue(c, p);
            AccessTools.Field(typeof(Player), "<Character>k__BackingField").SetValue(p, Empty<Regent>());
            ModelDb.Inject(typeof(StrikeRegent));
            var card = ModelDb.Card<StrikeRegent>().ToMutable();
            card.Owner = p;
            var enemy = Empty<Creature>(); enemy.CombatState = st;
            AccessTools.Field(typeof(Creature), "_currentHp").SetValue(enemy, 40);
            AccessTools.Field(typeof(Creature), "<Side>k__BackingField").SetValue(enemy, CombatSide.Enemy);
            var play = new CardPlay { Card = card, Player = p, Target = enemy, ResultPile = PileType.Discard, Resources = default!, IsAutoPlay = false, PlayIndex = 0, PlayCount = 1 };
            var task = (Task)AccessTools.Method(typeof(StrikeRegent), "OnPlay").Invoke(card, new object?[] { null, play })!;
            if (task.IsCompleted) { task.GetAwaiter().GetResult(); GD.Print("CHECK StrikeRegent played OK"); }
            else GD.Print("CHECK StrikeRegent pending");
        }
        catch (Exception ex) { GD.Print("CHECK Strike error " + ex.ToString().Substring(0, Math.Min(1350, ex.ToString().Length))); }

        // Synthetic stress case. This does not reconstruct a user session.
        var preview = Enum.GetValues<DamagePreviewTiming>().First(x => x != DamagePreviewTiming.None);
        void Rod(DamagePreviewTiming timing) => rod.ModifyHpLostAfterOsty(c, 6m, ValueProp.Move, null, null, timing);
        for (int i = 0; i < 1384; i++) Rod(preview);
        GD.Print("CHECK rod previews=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
        for (int i = 0; i < 16; i++) { Rod(DamagePreviewTiming.None); Rod(DamagePreviewTiming.None); rod.AfterModifyingHpLostAfterOsty().GetAwaiter().GetResult(); }
        GD.Print("CHECK rod final=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
        var boot = Owned<TheBoot>(); var target = Empty<Creature>();
        void Boot(DamagePreviewTiming timing) => boot.ModifyHpLostAfterOstyLate(target, 2m, ValueProp.Move, c, null, timing);
        Boot(preview); Boot(DamagePreviewTiming.None); Boot(DamagePreviewTiming.None); boot.AfterModifyingHpLostAfterOsty().GetAwaiter().GetResult();
        GD.Print("CHECK boot=" + RelicTracker.GetCounter(boot, "Bonus Damage Dealt"));
        var rem = Owned<BeatingRemnant>();
        foreach (var t in new[] { preview, DamagePreviewTiming.None, DamagePreviewTiming.None })
            rem.ModifyHpLostAfterOsty(c, 27m, ValueProp.Move, null, null, t);
        rem.AfterModifyingHpLostAfterOsty().GetAwaiter().GetResult();
        GD.Print("CHECK remnant=" + RelicTracker.GetCounter(rem, "Damage Mitigated"));

        // Exercise the real game calculation and application separately from the skipped Damage command.
        try
        {
            RelicTracker.StartNewRunSession("pipeline");
            var run = DispatchProxy.Create<IRunState, CombatProxy>();
            ((CombatProxy)(object)run).Models = ((CombatProxy)(object)st).Models = new AbstractModel[] { rod };
            AccessTools.Field(typeof(Creature), "_maxHp").SetValue(c, 60);
            AccessTools.Field(typeof(Creature), "_currentHp").SetValue(c, 60);
            for (int i = 0; i < 12; i++) CreatureCmd.GetDamageResultsPreview(run, st, c, 6m, ValueProp.Move, null, null, i % 2 == 0 ? DamagePreviewTiming.Immediate : DamagePreviewTiming.Poison);
            var get = AccessTools.Method(typeof(CreatureCmd), "GetDamageResults");
            var apply = AccessTools.Method(typeof(CreatureCmd), "ApplyDamageResults");
            object? Eval(decimal amount) => get.Invoke(null, new object?[] { run, st, c, amount, ValueProp.Move, null, null, DamagePreviewTiming.None });
            GD.Print("CHECK pipeline preview hp=" + c.CurrentHp + " counter=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
            foreach (var amount in new[] { 0m, 6m, 1m })
            {
                Eval(amount);
                var settled = Eval(amount);
                ((Task)apply.Invoke(null, new[] { run, st, settled })!).GetAwaiter().GetResult();
            }
            GD.Print("CHECK pipeline applied hp=" + c.CurrentHp + " counter=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
            // Both relics modify the same hit. A later preview must leave the real deltas intact.
            foreach (var remFirst in new[] { false, true })
            {
                RelicTracker.StartNewRunSession("two modifiers");
                AccessTools.Field(typeof(Creature), "_currentHp").SetValue(c, 60);
                ((CombatProxy)(object)run).Models = ((CombatProxy)(object)st).Models = remFirst
                    ? new AbstractModel[] { rem, rod } : new AbstractModel[] { rod, rem };
                Eval(27.9m);
                var hit = Eval(27.9m);
                CreatureCmd.GetDamageResultsPreview(run, st, c, 42m, ValueProp.Move, null, null, DamagePreviewTiming.Immediate);
                ((Task)apply.Invoke(null, new[] { run, st, hit })!).GetAwaiter().GetResult();
                GD.Print("CHECK combined remFirst=" + remFirst + " hp=" + c.CurrentHp +
                    " rod=" + RelicTracker.GetCounter(rod, "HP Loss Prevented") +
                    " remnant=" + RelicTracker.GetCounter(rem, "Damage Mitigated"));
            }
        }
        catch (Exception ex) { GD.Print("CHECK pipeline error " + ex.ToString()[..Math.Min(ex.ToString().Length, 750)]); }

        // The game truncates each HP result before subtracting. Exercise both directions.
        RelicTracker.StartNewRunSession("fractional");
        var boosted = boot.ModifyHpLostAfterOstyLate(target, 2.5m, ValueProp.Move, c, null, DamagePreviewTiming.None);
        boot.AfterModifyingHpLostAfterOsty().GetAwaiter().GetResult();
        var capped = rem.ModifyHpLostAfterOsty(c, 27.9m, ValueProp.Move, null, null, DamagePreviewTiming.None);
        rem.AfterModifyingHpLostAfterOsty().GetAwaiter().GetResult();
        int Loss(decimal n) => c.LoseHpInternal(n, dryRun: true).hpLost;
        GD.Print("CHECK fractional boot=" + RelicTracker.GetCounter(boot, "Bonus Damage Dealt") +
            " actual=" + (Loss(boosted) - Loss(2.5m)) + " remnant=" + RelicTracker.GetCounter(rem, "Damage Mitigated") +
            " actual=" + (Loss(27.9m) - Loss(capped)));

        var anchor = Owned<Anchor>();
        try
        {
            ((CombatProxy)(object)st).Models = new AbstractModel[] { anchor };
            var give = anchor.BeforeCombatStart();
            if (!give.IsCompleted) throw new Exception("Anchor grant has not completed");
            give.GetAwaiter().GetResult();
            GD.Print("CHECK anchor grant=" + RelicTracker.GetCounter(anchor, "Block Generated") + " block=" + c.Block);
            c.GainBlockInternal(5);
            c.DamageBlockInternal(12, ValueProp.Move, dryRun: true);
            GD.Print("CHECK anchor preview=" + RelicTracker.GetCounter(anchor, "Damage Blocked (Estimate)"));
            c.DamageBlockInternal(8, ValueProp.Move);
            GD.Print("CHECK anchor spent=" + RelicTracker.GetCounter(anchor, "Damage Blocked (Estimate)") + " block=" + c.Block);
            c.LoseBlockInternal(7);
            c.GainBlockInternal(10);
            c.DamageBlockInternal(10, ValueProp.Move);
            GD.Print("CHECK anchor after expiry=" + RelicTracker.GetCounter(anchor, "Damage Blocked (Estimate)"));
        }
        catch (Exception ex) { GD.Print("CHECK anchor error " + ex.ToString()[..Math.Min(ex.ToString().Length, 750)]); }

        // Exercise both overloads independently of the flowers.
        var example = Owned<Lantern>();
        RelicStatsRegistry.MarkImplementationChanged(typeof(Lantern).FullName!);
        typeof(RelicModel).GetMethod("Flash", Type.EmptyTypes)!.Invoke(example, null);
        GD.Print("CHECK fallback plain=" + RelicTracker.GetCounter(example, "Flashes"));
        typeof(RelicModel).GetMethod("Flash", new[] { typeof(IEnumerable<Creature>) })!.Invoke(example, new object[] { new Creature[] { c } });
        GD.Print("CHECK fallback both=" + RelicTracker.GetCounter(example, "Flashes"));
        AccessTools.Method(asm.GetType("StatTheRelics.Patches.HoverTipPatch"), "Postfix").Invoke(null, new object?[] { ModelDb.Relic<Anchor>(), null });
        var flower = Owned<HappyFlower>();
        var fake = Owned<FakeHappyFlower>();
        foreach (var r in new RelicModel[] { flower, fake })
        {
            ((CombatProxy)(object)st).Models = new AbstractModel[] { r };
            for (int i = 0; i < 15; i++)
            {
                r.BeforeSideTurnStart(null!, CombatSide.Player, new[] { c }, st).GetAwaiter().GetResult();
                r.AfterPlayerTurnStartEarly(null!, p).GetAwaiter().GetResult();
            }
            GD.Print("CHECK " + r.GetType().Name + " energy=" + RelicTracker.GetCounter(r, "Energy Gained") + " flash=" + RelicTracker.GetCounter(r, "Flashes") + " totalEnergy=" + p.PlayerCombatState!.Energy);
        }

        // Simulate another hook suppressing gains. Keep the real turn hooks and PlayerCmd.
        harmony.Patch(AccessTools.Method(typeof(MegaCrit.Sts2.Core.Hooks.Hook), "ModifyEnergyGain"),
            postfix: new HarmonyMethod(typeof(Probe), nameof(ScaleGain)));
        foreach (var r in new RelicModel[] { flower, fake })
        {
            var before = p.PlayerCombatState!.Energy;
            var tracked = RelicTracker.GetCounter(r, "Energy Gained");
            ((CombatProxy)(object)st).Models = new AbstractModel[] { r };
            for (int i = 0; i < 5; i++)
            {
                r.BeforeSideTurnStart(null!, CombatSide.Player, new[] { c }, st).GetAwaiter().GetResult();
                r.AfterPlayerTurnStartEarly(null!, p).GetAwaiter().GetResult();
            }
            GD.Print("CHECK suppressed " + r.GetType().Name + " actual=" + (p.PlayerCombatState.Energy - before) +
                " tracked=" + (RelicTracker.GetCounter(r, "Energy Gained") - tracked));
        }

        gainFactor = 2m;
        foreach (var r in new RelicModel[] { flower, fake })
        {
            var before = p.PlayerCombatState!.Energy;
            var tracked = RelicTracker.GetCounter(r, "Energy Gained");
            ((CombatProxy)(object)st).Models = new AbstractModel[] { r };
            var turns = r is HappyFlower ? 3 : 5;
            var unrelated = Empty<Player>();
            for (int i = 0; i < turns; i++)
            {
                r.BeforeSideTurnStart(null!, CombatSide.Player, new[] { c }, st).GetAwaiter().GetResult();
                r.AfterPlayerTurnStartEarly(null!, unrelated).GetAwaiter().GetResult();
                r.AfterPlayerTurnStartEarly(null!, p).GetAwaiter().GetResult();
                r.AfterPlayerTurnStartEarly(null!, p).GetAwaiter().GetResult();
            }
            GD.Print("CHECK doubled " + r.GetType().Name + " actual=" + (p.PlayerCombatState.Energy - before) +
                " tracked=" + (RelicTracker.GetCounter(r, "Energy Gained") - tracked));
        }
        gainFactor = 1m;

        // Finish a grant normally, cancel the next one, then complete a stale grant after a run switch.
        if (asm.GetType("StatTheRelics.Patches.FlowerEnergyTracking") != null)
        {
            harmony.Patch(AccessTools.Method(typeof(PlayerCmd), nameof(PlayerCmd.GainEnergy)),
                prefix: new HarmonyMethod(typeof(Probe), nameof(HoldEnergy)));
            ((CombatProxy)(object)st).Models = new AbstractModel[] { flower };
            RelicTracker.StartNewRunSession("delayed flowers");
            Task Grant()
            {
                delayedEnergy = new TaskCompletionSource();
                for (int turn = 0; turn < 3; turn++)
                {
                    flower.BeforeSideTurnStart(null!, CombatSide.Player, new[] { c }, st).GetAwaiter().GetResult();
                    var hook = flower.AfterPlayerTurnStartEarly(null!, p);
                    if (!hook.IsCompleted) return hook;
                    hook.GetAwaiter().GetResult();
                }
                throw new Exception("No delayed flower grant");
            }
            var granted = Grant();
            p.PlayerCombatState!.GainEnergy(2m);
            delayedEnergy!.SetResult();
            if (!granted.IsCompletedSuccessfully) throw new Exception("Delayed grant did not complete");
            var cancelled = Grant();
            delayedEnergy!.SetCanceled();
            if (!cancelled.IsCanceled) throw new Exception("Cancellation was not preserved");
            GD.Print("CHECK delayed and cancelled=" + RelicTracker.GetCounter(flower, "Energy Gained"));
            var stale = Grant();
            RelicTracker.StartNewRunSession("replacement run");
            p.PlayerCombatState.GainEnergy(1m);
            delayedEnergy!.SetResult();
            if (!stale.IsCompletedSuccessfully) throw new Exception("Stale grant did not complete");
            GD.Print("CHECK stale flower=" + RelicTracker.GetCounter(flower, "Energy Gained"));
            delayedEnergy = null;
        }

        var f = Owned<Fiddle>();
        GD.Print("CHECK draw=" + f.ModifyHandDraw(p, 5) + " extra=" + RelicTracker.GetCounter(f, "Extra Draws"));
        ((CombatProxy)(object)st).Models = new AbstractModel[] { f };
        CardPileCmd.Draw(null!, 3m, p, false).GetAwaiter().GetResult();
        GD.Print("CHECK blocked=" + RelicTracker.GetCounter(f, "Draws Prevented"));
        f.AfterPreventingDraw().GetAwaiter().GetResult();
        f.ShouldDraw(p, false);
        CardPileCmd.Draw(null!, 0m, p, false).GetAwaiter().GetResult();
        CardPileCmd.Draw(null!, 1.2m, p, false).GetAwaiter().GetResult();
        GD.Print("CHECK blocked + queries, zero, fractional=" + RelicTracker.GetCounter(f, "Draws Prevented"));

        ModelDb.Inject(typeof(NoDrawPower));
        var noDraw = ModelDb.Power<NoDrawPower>().ToMutable();
        AccessTools.Field(typeof(PowerModel), "_owner").SetValue(noDraw, c);
        ((CombatProxy)(object)st).Models = new AbstractModel[] { noDraw, f };
        CardPileCmd.Draw(null!, 4m, p, false).GetAwaiter().GetResult();
        GD.Print("CHECK blocked after other blocker=" + RelicTracker.GetCounter(f, "Draws Prevented"));

        // A has a rod and B does not. Keep hovering A after loading B.
        var persistence = asm.GetType("StatTheRelics.RelicStats.RelicStatsPersistence")!;
        object? P(string name, params object?[] args) => AccessTools.Method(persistence, name).Invoke(null, args);
        RelicTracker.StartNewRunSession("A");
        RelicTracker.AddAmount(rod, "HP Loss Prevented", 16);
        P("SaveSnapshot", "A.run", null);
        RelicTracker.StartNewRunSession("B");
        RelicTracker.AddAmount(f, "Extra Draws", 2);
        P("SaveSnapshot", "B.run", null);
        if (persistence.GetMethod("StageHistorySnapshot") != null)
        {
            P("StageHistorySnapshot", "A.run", null);
            GD.Print("CHECK history A " + RelicTracker.FormatTooltipAppend(rod).Split('\n').Last());
            P("StageHistorySnapshot", "B.run", null);
            GD.Print("CHECK history A after B " + RelicTracker.FormatTooltipAppend(rod).Split('\n').Last());
        }
        else
        {
            var a = P("LoadHistorySnapshot", "A.run", null);
            P("LoadHistorySnapshot", "B.run", null);
            var s = (string)AccessTools.Method(typeof(RelicTracker), "FormatHistoryTooltipAppend").Invoke(null, new[] { rod, a })!;
            GD.Print("CHECK history A after B " + s.Split('\n').Last());
            var other = Empty<Player>();
            AccessTools.Field(typeof(Player), "<NetId>k__BackingField").SetValue(other, 77UL);
            var otherRod = (TungstenRod)ModelDb.Relic<TungstenRod>().ToMutable();
            otherRod.Owner = other;
            string Hover(object? snapshot) => (string)AccessTools.Method(typeof(RelicTracker), "FormatHistoryTooltipAppend")
                .Invoke(null, new[] { otherRod, snapshot })!;
            GD.Print("CHECK absent player hidden=" + string.IsNullOrEmpty(Hover(a)));
            RelicTracker.StartNewRunSession("zero");
            RelicTracker.GetOrCreate(otherRod);
            P("SaveSnapshot", "zero.run", null);
            GD.Print("CHECK stored zero " + Hover(P("LoadHistorySnapshot", "zero.run", null)).Split('\n').Last());
            var key = rod.GetType().FullName!;
            var counters = (Dictionary<string, Dictionary<string, int>>)a!.GetType().GetProperty("Counters")!.GetValue(a)!;
            counters[key] = new() { ["HP Loss Prevented"] = 9 };
            GD.Print("CHECK mixed missing hidden=" + string.IsNullOrEmpty(Hover(a)));
            counters.Remove(key + "|player:" + p.NetId);
            a.GetType().GetProperty("TextStats")!.SetValue(a, new Dictionary<string, Dictionary<string, string>>());
            GD.Print("CHECK legacy " + Hover(a).Split('\n').Last());

            if (AccessTools.Method(persistence, "RestoreRunSnapshot") != null)
                CheckArchivedTooltips(asm, harmony, Owned<Pear>(), f, Owned<SmallCapsule>(), Owned<FakeSneckoEye>(), Owned<PreciseScissors>());

            // Switch the real history node between two loaded records while reusing a holder.
            // Keep the nodes off the scene tree to avoid starting the rest of the game's UI.
            var historyStore = DispatchProxy.Create<ISaveStore, Store>();
            var hs = (Store)(object)historyStore;
            hs.Files = new();
            var historyManager = new RunHistorySaveManager(1, historyStore, null!);
            var saveHooks = asm.GetType("StatTheRelics.Patches.RelicStatsSavePatches")!;
            var focusHooks = asm.GetType("StatTheRelics.Patches.RunHistoryRelicTooltipPatch")!;
            RunHistory SaveHistory(string file, int prevented)
            {
                RelicTracker.StartNewRunSession(file);
                RelicTracker.AddAmount(rod, "HP Loss Prevented", prevented);
                P("SaveSnapshot", Path.Combine(RunHistorySaveManager.GetHistoryPath(1), file), historyStore);
                var history = Empty<RunHistory>();
                AccessTools.Method(saveHooks, "AfterLoadHistory").Invoke(null, new object[]
                    { historyManager, file, new ReadSaveResult<RunHistory>(history) });
                return history;
            }
            var first = SaveHistory("1001.run", 16);
            var secondHistory = SaveHistory("1002.run", 4);
            var screen = new NRunHistory();
            var holder = new MegaCrit.Sts2.Core.Nodes.Relics.NRelicBasicHolder();
            screen.AddChild(holder);
            string Focus(RunHistory history)
            {
                AccessTools.Field(typeof(NRunHistory), "_history").SetValue(screen, history);
                object?[] args = { holder, null };
                AccessTools.Method(focusHooks, "Prefix").Invoke(null, args);
                try
                {
                    var found = AccessTools.Field(focusHooks, "CurrentScreen").GetValue(null);
                    if (!ReferenceEquals(found, screen)) throw new Exception("Wrong history screen");
                    var selected = AccessTools.Method(saveHooks, "GetHistorySnapshot").Invoke(null, new[] { found });
                    return ((string)AccessTools.Method(typeof(RelicTracker), "FormatHistoryTooltipAppend")
                        .Invoke(null, new[] { rod, selected })!).Split(' ').Last();
                }
                finally { AccessTools.Method(focusHooks, "Finalizer").Invoke(null, new[] { args[1] }); }
            }
            try
            {
                GD.Print($"CHECK selection initialReads={hs.Reads} values={Focus(first)}/{Focus(secondHistory)}/{Focus(first)} reads={hs.Reads}");
                if (AccessTools.Field(focusHooks, "CurrentScreen").GetValue(null) != null)
                    throw new Exception("History context leaked out of focus");
            }
            finally { screen.Free(); }
        }

        // The in-memory store has no access to live profiles or cloud saves.
        var patches = asm.GetType("StatTheRelics.Patches.RelicStatsSavePatches")!;
        var load = AccessTools.Method(patches, "AfterLoadRunSave");
        var init = AccessTools.Method(patches, "AfterInitializeSavedRun");
        var saved = Empty<SerializableRun>();
        var store = DispatchProxy.Create<ISaveStore, Store>();
        var impl = (Store)(object)store;
        var manager = new RunSaveManager(1, store, null!);
        RelicTracker.StartNewRunSession("memory");
        RelicTracker.AddAmount(rod, "HP Loss Prevented", 17);
        P("SaveSnapshot", "current_run.save", store);
        var resultSave = new ReadSaveResult<SerializableRun>(saved);
        for (int i = 0; i < 90; i++) load.Invoke(null, load.GetParameters().Length == 1 ? new object[] { manager } : new object[] { manager, resultSave });
        GD.Print("CHECK polls=90 reads=" + impl.Reads);
        RelicTracker.StartNewRunSession("test-load");
        if (load.GetParameters().Length != 1) init.Invoke(null, new[] { Empty<SerializableRun>() });
        GD.Print("CHECK unselected=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
        init.Invoke(null, new object?[] { load.GetParameters().Length == 1 ? null : saved });
        GD.Print("CHECK restored=" + RelicTracker.GetCounter(rod, "HP Loss Prevented") + " reads=" + impl.Reads);
        if (load.GetParameters().Length == 2)
        {
            // A second profile can have the same logical path. Load both, choose the first.
            var second = DispatchProxy.Create<ISaveStore, Store>();
            var manager2 = new RunSaveManager(1, second, null!);
            var saved2 = Empty<SerializableRun>();
            RelicTracker.StartNewRunSession("second");
            RelicTracker.AddAmount(rod, "HP Loss Prevented", 23);
            P("SaveSnapshot", "current_run.save", second);
            load.Invoke(null, new object[] { manager, resultSave });
            load.Invoke(null, new object[] { manager2, new ReadSaveResult<SerializableRun>(saved2) });
            RelicTracker.StartNewRunSession("choose-first");
            init.Invoke(null, new object[] { saved });
            init.Invoke(null, new object[] { saved });
            GD.Print("CHECK first store=" + RelicTracker.GetCounter(rod, "HP Loss Prevented") +
                " reads=" + impl.Reads + "/" + ((Store)(object)second).Reads);
            RelicTracker.StartNewRunSession("choose-second");
            init.Invoke(null, new object[] { saved2 });
            GD.Print("CHECK second store=" + RelicTracker.GetCounter(rod, "HP Loss Prevented") +
                " reads=" + impl.Reads + "/" + ((Store)(object)second).Reads);
            // A save that predates the mod has no sidecar. It must not inherit the previous run.
            var noStats = DispatchProxy.Create<ISaveStore, Store>();
            ((Store)(object)noStats).Exists = false;
            var noStatsSave = Empty<SerializableRun>();
            load.Invoke(null, new object[] { new RunSaveManager(3, noStats, null!), new ReadSaveResult<SerializableRun>(noStatsSave) });
            init.Invoke(null, new object[] { noStatsSave });
            GD.Print("CHECK missing sidecar=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
            RelicTracker.AddAmount(rod, "HP Loss Prevented", 11);
            init.Invoke(null, new object[] { noStatsSave });
            GD.Print("CHECK same save retained=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
            init.Invoke(null, new object[] { Empty<SerializableRun>() });
            GD.Print("CHECK unregistered save=" + RelicTracker.GetCounter(rod, "HP Loss Prevented"));
        }
    }
}
