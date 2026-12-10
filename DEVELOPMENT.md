# Development guide

This guide covers building, deploying, and validating Nana's Performance. See the [maintainer handoff](docs/agents/handoff.md) for current work and [ADR 0001](docs/adr/0001-architecture.md) for architecture and IrisMenus integration.

## Build and deploy

Use the .NET 10 SDK and Python 3.9 or newer. Point the build at a RimWorld 1.7 installation whose root contains `Assembly-CSharp.dll` and `UnityStubs.dll`. The local validation baseline is `1.7.5028 rev893`. A target mod's 1.6 payload is in scope only if it actually loads and works in RimWorld 1.7.

```sh
bash scripts/deploy.sh --build-only --rimworld-dir "/path/to/RimWorld"
```

On Windows, use `python scripts/deploy.py` with the same arguments. The script also accepts `RimWorldDir` or `RIMWORLD_DIR` instead of `--rimworld-dir`. To override reference discovery, use `--iris-menus-assembly-path` and `--harmony-assembly-path`, or set `IrisMenusAssemblyPath` and `HarmonyAssemblyPath`.

The build stages an installable mod in `artifacts/nanas_performance/`. It includes the mod's own metadata, localization, license, and assembly, but not game or dependency DLLs. To update a local installation, close RimWorld and run the command with `--deploy` instead of `--build-only`. Deployment writes to `Mods/nanas_performance/`, preserves existing files such as `PublishedFileId.txt`, and does not change the active mod list or write to the Workshop directory.

## Maintain a patch

1. Investigate one to three mods at a time and implement changes for one or two. Start with a measured entry point, then confirm the active package, DLC-dependent load folders, assembly identity, and existing Harmony owners. Use Workshop targets by default and only investigate local variants agreed on by the maintainer.
2. Check existing feature switches and all consumers before removing work. A setting that relaxes a requirement may leave the underlying feature in use. Preserve the original behavior when the audited version, signature, or patch assumptions no longer match.
3. Keep targets optional and expose independent switches through native IrisMenus controls. Keep persistent keys stable and English and Simplified Chinese strings in sync. Changes to a patch apply after restart. Hide entries for missing targets or required companions without clearing saved values.
4. Build and inspect the package, then test both the idle case and a real use of the feature in an isolated profile. Check that a missing target hides its setting and that saving and restarting apply the selected option. Ask a reviewer who did not implement the change to check the diff and the evidence before recording it as complete.

For runtime profiling, use the isolated RimCarbon14 setup with the exact load order and a repeatable save or scenario. Keep tracing scope and depth consistent, report absolute time as well as share, and separate cold spikes from recurring work. `-NoFileLog` avoids rotating the main game's startup log in headless 1.7 tests. A headless tick share is not an FPS measurement. Remove temporary builds, probes, and profiles once their results have been recorded.

## Test the storage ports in RimCarbon14

Use an isolated game and profile. Enable Harmony, IrisMenus, RimCarbon14, Nana's Performance and, for the lease test, Outerrealm Tech. Leave the old S.Y.S.T.E.M. mod disabled. Build the test-only probe against the same game and Harmony DLLs as the mod:

```sh
dotnet build tests/StorageRuntime/StorageRuntime.csproj -c Release \
  -p:RimWorldDir="/path/to/RimWorld" -p:HarmonyAssemblyPath="/path/to/0Harmony.dll"
```

Create a test mod under the isolated game's `Mods` directory using the probe's `About/About.xml` and put its output DLL under `Assemblies/`. Enable the probe, turn on the five storage options in Nana's Performance, set the Outerrealm return limit to 1, and start from the main menu. Run the scenario with the 1.7-capable RimCarbon14 agent:

```text
RimCarbon14.Agent run tests/StorageRuntime/storage-enabled.json --profile <profile> --game-root <game>
```

The probe checks installed Harmony owners, native count and layout behavior, storage blockers, ordered merge candidates, the index after a same-size list replacement, and the real Outerrealm lease tick with controlled entries. It also repeats the core checks after a save/load. For a default or coexistence smoke test, use RimCarbon14 to call the probe's `CheckOwners` with `"off"` when all five settings are off or `"legacy"` when both mods are enabled. The probe does not belong in a published package. These are correctness checks, not TPS or FPS measurements.

### Compact storage display

Run StorageRuntime.CheckCompactStorage with only the compact display option enabled and a paused colony loaded. It checks patch ownership, one visible stack, search, representative stability and the return to the normal drawing path below the configured threshold. For timing, use the same crowded-shelf saves in three separate startups with all storage options off, only dense drawing enabled, and only compact drawing enabled. Warm the same viewport and compare actual section regenerations and overlay repaint time. The fixture should install its observational Harmony patches after Nana's startup checks.

## Historical records

The [settings validation](docs/agents/archive/settings-validation.md), [first profiling round](docs/agents/archive/profiler-round-01.md), and [phase-one performance check](docs/agents/archive/phase1-carbon-gate.md) are archived snapshots, not current instructions.

Batch reports are kept only in Git history. The pre-cleanup commit `d996f74` contains all 43 reports. To list them or read one without altering the worktree:

```sh
git ls-tree --name-only d996f74:docs/agents
git show d996f74:docs/agents/batch-42.md
```
