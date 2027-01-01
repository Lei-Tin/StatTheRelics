# Regression checks for Slay the Spire 2 v0.115.0

Use PowerShell 7 on Windows with a local game install, .NET 9 SDK/runtime and Godot 4.5.1 .NET. Set STS2GamePath and GodotExePath in local.props as described in the repository README. Use the normal Godot executable path with its console executable next to it.

Run from the checkout being tested.

```powershell
.\Compatibility\Regression115\Run.ps1
```

To run the same checks against a local package built from this checkout, use the following command. The runner isolates each ZIP by its digest and verifies the DLL copied into the test project against the extracted DLL.

```powershell
.\Compatibility\Regression115\Run.ps1 -ModZip .\StatTheRelics_v1.0.12.zip
```

For comparison, supply a checkout that has local.props and the unchanged GitHub release ZIP at its root or in obj/release-v<version>. The script verifies the release digest before loading the DLL. The anchor case expects a checkout of the separate Anchor experiment based on 1.0.11.

```powershell
$runner = Resolve-Path .\Compatibility\Regression115\Run.ps1
foreach ($version in '1.0.9','1.0.10','1.0.11') {
    & $runner -SourceRoot $releaseCheckout -Case $version
}
& $runner -SourceRoot $anchorCheckout -Case anchor
```

Source cases use the Compile target to avoid mod installation and packaging. Generated fixtures, snapshots, results.log and a local .NET 9 runtime for Godot are in obj/regression115 under the selected checkout. The ZIP checks validate the manifest ID, project version and assembly version. Each baseline passes when the corresponding published behavior is reproduced, including the known defects.

## Coverage and limits

- Run the actual StrikeRegent card through AttackCommand with a priority-first Harmony replacement for the damage task. This simulates missing patch state. It does not install RegentFX or render animations.
- Compare repeated preview and settlement calls with the game’s GetDamageResultsPreview, GetDamageResults and ApplyDamageResults methods. Use LoseHpInternal in dry-run mode to check whole HP differences for the Boot and Beating Remnant with fractional inputs. Reverse the order of two active relics and insert an unrelated preview before applying a hit. The 1,384-preview stress case is synthetic.
- Exercise both flower turn hooks for 15 turns, then test suppressed, doubled, delayed and cancelled gains and a grant that completes in another run. Test explicit and delegated Flash calls and an immutable hover model. Verify Fiddle counts only draws it prevents, including a case where NoDrawPower blocks first. Fake combat and run interfaces provide players and hook listeners to the installed game methods.
- Reuse a relic holder on an off-tree NRunHistory node. Invoke the focus patches with two synthetic histories selected in sequence A, B, A, checking the formatted values and read counts. Cover missing owner entries, stored zeros, legacy type keys and mixed records.
- Load synthetic older saves for history and resumed runs. Check English and Chinese tooltips, rich text parsing, independent mod and game updates, builds sharing a version, missing versions, custom layouts, retired fields, text and zero values, and records with only Flashes. Verify that a resumed run keeps the original versions when saved again. Check that hovering preserves old counters and new exports omit redundant Flashes.
- Call the run-load postfix 90 times, restore only the selected save, then check two in-memory stores sharing a path. Check saves without a statistics file and repeated initialization of the same save. The fixtures do not render a full UI or exercise multiplayer synchronization or cloud storage.
- The experimental Anchor case spends other block first. With 10 Anchor block and 5 other block, a hit of 8 attributes 3 to Anchor. Damage previews, expiration and later replacement block must contribute zero more.
