using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NanasPerformance.StorageRuntime;

public static class StorageChecks
{
    private const string PerformanceOwner = "Nanaloveyuki.NanasPerformance";
    private const string LegacyOwner = "Nanaloveyuki.SaveYourStorageAndTickEveryMinute";
    private const string RoutingType = "FullyAutomaticOmniCrafter.OuterrealmStorage.OuterrealmIdentityRouting";
    private static readonly MethodInfo Center = AccessTools.DeclaredMethod(typeof(GenThing), "ItemCenterAt", [typeof(Thing)]);
    private static readonly MethodInfo NoBlockers = AccessTools.DeclaredMethod(typeof(StoreUtility), "NoStorageBlockersIn",
        [typeof(IntVec3), typeof(Map), typeof(Thing)]);
    private static readonly MethodInfo MergeJob = AccessTools.DeclaredMethod(typeof(WorkGiver_Merge), nameof(WorkGiver_Merge.JobOnThing),
        [typeof(Pawn), typeof(Thing), typeof(bool)]);
    private static readonly MethodInfo ItemCount = AccessTools.DeclaredMethod(typeof(GridsUtility), nameof(GridsUtility.GetItemCount),
        [typeof(IntVec3), typeof(Map)]);
    private static readonly MethodInfo Contains = AccessTools.DeclaredMethod(typeof(ListerThings), nameof(ListerThings.Contains),
        [typeof(Thing)]);

    public static string CheckOwners(string expected)
    {
        var tick = AccessTools.TypeByName(RoutingType) is { } routing ? AccessTools.DeclaredMethod(routing, "Tick") : null;
        foreach (var method in new[] { Center, NoBlockers, MergeJob, ItemCount, Contains, tick })
        {
            if (method == null)
                continue;
            var owners = Harmony.GetPatchInfo(method)?.Owners;
            Check((owners?.Contains(PerformanceOwner) == true) == (expected == "nana"), $"Nana owner on {method.Name}");
            if (method != tick)
                Check((owners?.Contains(LegacyOwner) == true) == (expected == "legacy"), $"legacy owner on {method.Name}");
        }
        return "ok";
    }

    public static string CheckCore()
    {
        CheckOwners("nana");
        ReversePatch(Center, nameof(OriginalCenter));
        ReversePatch(NoBlockers, nameof(OriginalNoBlockers));
        var currentCenter = Center.CreateDelegate<Func<Thing, Vector3>>();
        var currentBlockers = NoBlockers.CreateDelegate<Func<IntVec3, Map, Thing, bool>>();
        var map = Find.CurrentMap;
        var pawn = map.mapPawns.FreeColonistsSpawned.First();
        var cell = GenRadial.RadialCellsAround(pawn.Position, 20, false)
            .First(candidate => IsOpen(candidate, map) && IsOpen(candidate + IntVec3.West, map));
        var west = cell + IntVec3.West;
        var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
        map.zoneManager.RegisterZone(zone);
        zone.AddCell(cell);
        zone.AddCell(west);
        var dense = new List<Thing>();
        var westStacks = new List<Thing>();
        var steel = ThingDefOf.Steel;
        var wood = ThingDefOf.WoodLog;
        var gun = DefDatabase<ThingDef>.GetNamed("Gun_Autopistol");
        var blockerProbe = ThingMaker.MakeThing(steel);

        try
        {
            for (int i = 0; i < 14; i++)
                dense.Add(Spawn(steel, cell, map));
            CheckDraw();
            Check(currentBlockers(cell, map, blockerProbe) && OriginalNoBlockers(cell, map, blockerProbe), "mergeable dense tile");
            foreach (var thing in dense)
                thing.stackCount = steel.stackLimit;
            Check(!currentBlockers(cell, map, blockerProbe) && !OriginalNoBlockers(cell, map, blockerProbe), "full dense tile");
            dense.ForEach(thing => thing.stackCount = 1);
            var candidates = AccessTools.DeclaredMethod(AccessTools.TypeByName("NanasPerformance.Storage.MergeableCandidateCache"), "GetCandidates");
            westStacks.Add(Spawn(wood, west, map));
            CheckMerge(dense[0], dense);
            dense[1].DeSpawn();
            CheckMerge(dense[0], dense.Where(thing => thing.Spawned));

            dense.Add(Spawn(wood, cell, map));
            CheckDraw();
            dense.Add(Spawn(gun, cell, map));
            CheckDraw();
            Vector3 oldPosition = currentCenter(dense[^1]);
            westStacks.Add(Spawn(wood, west, map));
            westStacks.Add(Spawn(wood, west, map));
            CheckDraw();
            Check(oldPosition != currentCenter(dense[^1]), "west-side weapon offset invalidated");

            var lister = new ListerThings(ListerThingsUse.Global);
            for (int i = 0; i < 65; i++)
                lister.Add(ThingMaker.MakeThing(steel));
            var removed = lister.AllThings[0];
            Check(lister.Contains(removed), "initial lister hit");
            var replacement = ThingMaker.MakeThing(steel);
            lister.AllThings[0] = replacement;
            var added = ThingMaker.MakeThing(steel);
            lister.Add(added);
            Check(!lister.Contains(removed) && lister.Contains(replacement) && lister.Contains(added), "replacement then Add");
            lister.Remove(added);
            Check(!lister.Contains(added), "ListerThings.Remove");
            lister.Clear();
            Check(!lister.Contains(replacement), "ListerThings.Clear");
            return "ok";

            void CheckDraw()
            {
                Check(cell.GetItemCount(map) == dense.Count(thing => thing.Spawned), "dense count");
                foreach (var thing in dense.Where(thing => thing.Spawned))
                    Check(currentCenter(thing) == OriginalCenter(thing), $"draw position {thing.ThingID}");
            }

            void CheckMerge(Thing source, IEnumerable<Thing> expected)
            {
                var actual = (IEnumerable<Thing>)candidates.Invoke(null, [zone.slotGroup, source]);
                Check(actual.SequenceEqual(expected), "merge subset or order");
            }
        }
        finally
        {
            foreach (var thing in dense.Concat(westStacks).Where(thing => thing.Spawned))
                thing.Destroy();
            zone.Delete();
        }
    }

    public static string CheckCompactStorage()
    {
        var print = AccessTools.DeclaredMethod(typeof(SectionLayer_ThingsGeneral), "TakePrintFrom", [typeof(Thing)]);
        var overlay = AccessTools.DeclaredMethod(typeof(ThingOverlays), nameof(ThingOverlays.ThingOverlaysOnGUI), Type.EmptyTypes);
        foreach (var method in new[] { print, overlay })
            Check(Harmony.GetPatchInfo(method)?.Owners.Contains(PerformanceOwner) == true, $"compact owner on {method.Name}");

        var compact = AccessTools.TypeByName("NanasPerformance.Storage.CompactStorageDisplay");
        var shouldPrint = AccessTools.DeclaredMethod(compact, "ShouldPrint").CreateDelegate<Func<Thing, bool>>();
        int minimum = (int)AccessTools.DeclaredProperty(compact, "MinimumStacks").GetValue(null);
        var map = Find.CurrentMap;
        var pawn = map.mapPawns.FreeColonistsSpawned.First();
        var cell = GenRadial.RadialCellsAround(pawn.Position, 20, false).First(candidate =>
            IsOpen(candidate, map) && IsOpen(candidate + IntVec3.West, map) && IsOpen(candidate + IntVec3.East, map));
        var shelfDef = DefDatabase<ThingDef>.GetNamed("ShelfSmall");
        int capacity = shelfDef.building.maxItemsInCell;
        var things = new List<Thing>();

        try
        {
            shelfDef.building.maxItemsInCell = Math.Max(minimum + 2, capacity);
            var shelf = ThingMaker.MakeThing(shelfDef, ThingDefOf.WoodLog);
            things.Add(GenSpawn.Spawn(shelf, cell, map));
            var older = Spawn(ThingDefOf.WoodLog, cell + IntVec3.West, map);
            things.Add(older);

            var items = new List<Thing>();
            for (int i = 0; i < minimum; i++)
                items.Add(Spawn(i == 0 ? ThingDefOf.Steel : ThingDefOf.WoodLog, cell, map));
            things.AddRange(items);

            var first = items[0];
            var hidden = items[1];
            Check(items.Where(shouldPrint).SequenceEqual([first]), "exactly one visible stack");
            Check(cell.GetItemCount(map) == minimum && shelf is Building_Storage storage
                && storage.GetSlotGroup().HeldThings.Count() == minimum, "storage contents unchanged");
            Check(map.listerThings.Contains(hidden), "hidden stack remains registered");
            var search = new Dialog_MapSearch(map);
            search.CommonSearchWidget.filter.Text = hidden.def.label;
            var canAdd = AccessTools.DeclaredMethod(typeof(Dialog_MapSearch), "CanAddThing").CreateDelegate<Func<Thing, bool>>(search);
            Check(canAdd(hidden), "hidden stack remains searchable by its own name");
            Check(shouldPrint(older), "nearby ground stack not affected");

            older.DeSpawn();
            older.Position = cell;
            older.SpawnSetup(map, respawningAfterLoad: false);
            Check(shouldPrint(first) && !shouldPrint(older), "incoming older stack does not replace the representative");
            first.DeSpawn();
            Check(items.Skip(1).Append(older).Where(shouldPrint).SequenceEqual([older]), "removed representative is replaced");
            items[1].DeSpawn();
            Check(items.Skip(2).Append(older).All(shouldPrint), "all remaining stacks draw below threshold");
            return "ok";
        }
        finally
        {
            for (int i = things.Count - 1; i >= 0; --i)
                if (!things[i].Destroyed)
                    things[i].Destroy();
            shelfDef.building.maxItemsInCell = capacity;
        }
    }

    public static string CheckOuterrealm()
    {
        var routing = AccessTools.TypeByName(RoutingType);
        var tick = AccessTools.DeclaredMethod(routing, "Tick").CreateDelegate<Action>();
        var runtime = AccessTools.DeclaredProperty(routing, "CurrentRuntime").GetValue(null);
        var states = (IDictionary)AccessTools.Field(runtime.GetType(), "States").GetValue(runtime);
        var schedule = AccessTools.DeclaredMethod(runtime.GetType(), "ScheduleLease");
        var types = states.GetType().GetGenericArguments();
        var currentVault = AccessTools.Field(types[1], "CurrentVault");
        var softClaimant = AccessTools.Field(types[1], "SoftClaimant");
        var softUntilTick = AccessTools.Field(types[1], "SoftUntilTick");
        var pawn = Find.CurrentMap.mapPawns.FreeColonistsSpawned.First();
        var now = GenTicks.TicksGame;
        var markerVault = Activator.CreateInstance(currentVault.FieldType);
        var entries = new List<(object Entry, object State)>();
        try
        {
            for (int i = 0; i < 3; i++)
            {
                var entry = Activator.CreateInstance(types[0], nonPublic: true);
                var state = Activator.CreateInstance(types[1], nonPublic: true);
                AccessTools.Field(types[0], "Proto").SetValue(entry, ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Gun_Autopistol")));
                currentVault.SetValue(state, markerVault);
                softClaimant.SetValue(state, pawn);
                softUntilTick.SetValue(state, now);
                states.Add(entry, state);
                entries.Add((entry, state));
                schedule.Invoke(runtime, [entry, now]);
            }
            tick();
            Check(Returned() == 1, "first tick observes the configured one-return cap");
            tick();
            Check(Returned() == 2, "lease backlog advances");
            tick();
            Check(Returned() == 3, "lease backlog drains");
            return "ok";
        }
        finally
        {
            foreach (var (entry, _) in entries)
                states.Remove(entry);
        }

        int Returned() => entries.Count(entry => currentVault.GetValue(entry.State) == null);
    }

    private static bool IsOpen(IntVec3 cell, Map map)
        => cell.InBounds(map) && cell.Standable(map) && !cell.Fogged(map) && cell.GetThingList(map).Count == 0
            && map.zoneManager.ZoneAt(cell) == null;

    private static Thing Spawn(ThingDef def, IntVec3 cell, Map map)
    {
        var thing = ThingMaker.MakeThing(def);
        thing.Position = cell;
        thing.SpawnSetup(map, respawningAfterLoad: false);
        return thing;
    }

    private static void ReversePatch(MethodInfo original, string stub)
        => new Harmony("Nanaloveyuki.NanasPerformance.StorageRuntime").CreateReversePatcher(original,
            new HarmonyMethod(AccessTools.DeclaredMethod(typeof(StorageChecks), stub))).Patch();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Vector3 OriginalCenter(Thing thing) => throw new NotImplementedException();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool OriginalNoBlockers(IntVec3 cell, Map map, Thing thing) => throw new NotImplementedException();

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
