using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NanasPerformance.Storage;

internal static class MergeableCandidateCache
{
    private struct StackKey : IEquatable<StackKey>
    {
        public readonly ThingDef Def;
        public readonly ThingDef Stuff;

        public StackKey(Thing thing)
        {
            Def = thing.def;
            Stuff = thing.Stuff;
        }

        public bool Equals(StackKey other)
        {
            return ReferenceEquals(Def, other.Def) && ReferenceEquals(Stuff, other.Stuff);
        }

        public override bool Equals(object obj)
        {
            return obj is StackKey && Equals((StackKey)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (RuntimeHelpers.GetHashCode(Def) * 397)
                    ^ (Stuff == null ? 0 : RuntimeHelpers.GetHashCode(Stuff));
            }
        }
    }

    private sealed class GroupCache
    {
        public readonly Dictionary<StackKey, List<Thing>> Buckets =
            new Dictionary<StackKey, List<Thing>>();
        public int[] CellIndices = Array.Empty<int>();
        public (List<Thing> Source, int Version)[] Lists = [];
        public int MapRevision;
        public int ValidatedTick = -1;
        public bool Initialized;
        public bool Eligible;

        public bool Matches(ISlotGroup group, Map map)
        {
            List<IntVec3> cells = group.CellsList;
            if (cells.Count != CellIndices.Length)
                return false;

            for (int i = 0; i < cells.Count; i++)
            {
                IntVec3 cell = cells[i];
                if (!cell.InBounds(map)
                    || map.cellIndices.CellToIndex(cell) != CellIndices[i])
                {
                    return false;
                }

                var source = map.thingGrid.ThingsListAtFast(cell);
                if (!ReferenceEquals(source, Lists[i].Source)
                    || !TryGetVersion(source, out int version)
                    || version != Lists[i].Version)
                {
                    return false;
                }
            }

            return true;
        }

        public bool Rebuild(ISlotGroup group, Map map, int mapRevision, int tick)
        {
            foreach (List<Thing> bucket in Buckets.Values)
                bucket.Clear();
            List<IntVec3> cells = group.CellsList;
            if (CellIndices.Length != cells.Count)
            {
                CellIndices = new int[cells.Count];
                Lists = new (List<Thing>, int)[cells.Count];
            }
            for (int i = 0; i < cells.Count; i++)
            {
                IntVec3 cell = cells[i];
                var source = cell.InBounds(map) ? map.thingGrid.ThingsListAtFast(cell) : null;
                if (!TryGetVersion(source, out int version))
                {
                    Initialized = false;
                    return false;
                }

                CellIndices[i] = map.cellIndices.CellToIndex(cell);
                Lists[i] = (source, version);
            }

            Eligible = true;
            foreach (Thing thing in group.HeldThings)
            {
                // The original calls CanStackWith on the candidate, not on the source.
                if (!HasVanillaStackContract(thing.GetType()))
                {
                    Eligible = false;
                    break;
                }
                var key = new StackKey(thing);
                List<Thing> bucket;
                if (!Buckets.TryGetValue(key, out bucket))
                {
                    bucket = new List<Thing>();
                    Buckets.Add(key, bucket);
                }
                bucket.Add(thing);
            }

            MapRevision = mapRevision;
            ValidatedTick = tick;
            Initialized = true;
            return true;
        }
    }

    private static readonly ConditionalWeakTable<object, GroupCache> Groups =
        new ConditionalWeakTable<object, GroupCache>();

    private static readonly Dictionary<Type, bool> StackContractByType =
        new Dictionary<Type, bool>();

    private static readonly Dictionary<Type, bool> SlotGroupContracts = new();

    public static IEnumerable<Thing> GetCandidates(ISlotGroup group, Thing source)
    {
        Map map = source?.Map;
        if (group == null
            || map == null
            || !HasVanillaSlotGroupContract(group.GetType()))
        {
            return group == null ? Array.Empty<Thing>() : group.HeldThings;
        }

        if (Find.TickManager == null)
            return group.HeldThings;

        int tick = Find.TickManager.TicksGame;
        int mapRevision = ThingGridMutationTracker.RevisionFor(map);
        GroupCache cache = Groups.GetOrCreateValue(group);
        bool valid = cache.Initialized
            && cache.ValidatedTick == tick
            && cache.MapRevision == mapRevision;

        if (!valid)
        {
            if (!cache.Initialized || !cache.Matches(group, map))
            {
                if (!cache.Rebuild(group, map, mapRevision, tick))
                    return group.HeldThings;
            }
            else
            {
                cache.MapRevision = mapRevision;
                cache.ValidatedTick = tick;
            }
        }

        if (!cache.Eligible)
            return group.HeldThings;

        List<Thing> candidates;
        return cache.Buckets.TryGetValue(new StackKey(source), out candidates)
            ? candidates
            : Array.Empty<Thing>();
    }

    private static bool HasVanillaStackContract(Type type)
    {
        bool supported;
        if (StackContractByType.TryGetValue(type, out supported))
            return supported;

        MethodInfo method = type.GetMethod(
            nameof(Thing.CanStackWith),
            BindingFlags.Instance | BindingFlags.Public,
            null,
            new[] { typeof(Thing) },
            null);
        MethodInfo baseMethod = AccessTools.Method(
            typeof(Thing),
            nameof(Thing.CanStackWith),
            new[] { typeof(Thing) });
        supported = method != null
            && (method.DeclaringType == typeof(Thing) || method.DeclaringType == typeof(ThingWithComps))
            && !HasHarmonyPatches(method)
            && !HasHarmonyPatches(baseMethod);
        StackContractByType[type] = supported;
        return supported;
    }

    private static bool HasHarmonyPatches(MethodBase method)
    {
        Patches patches = method == null ? null : Harmony.GetPatchInfo(method);
        return patches != null && patches.Owners.Count > 0;
    }

    private static bool HasVanillaSlotGroupContract(Type type)
    {
        if (SlotGroupContracts.TryGetValue(type, out bool supported))
            return supported;

        supported = (type == typeof(SlotGroup) || type == typeof(StorageGroup))
            && !HasHarmonyPatches(AccessTools.PropertyGetter(type, nameof(ISlotGroup.HeldThings)))
            && !HasHarmonyPatches(AccessTools.PropertyGetter(type, nameof(ISlotGroup.CellsList)));
        if (supported && type == typeof(StorageGroup))
            supported = HasVanillaSlotGroupContract(typeof(SlotGroup));
        SlotGroupContracts[type] = supported;
        return supported;
    }

    private static bool TryGetVersion(List<Thing> things, out int version)
    {
        return ListVersionAccessor.TryGet(things, out version);
    }
}

[HarmonyPatch(typeof(WorkGiver_Merge), nameof(WorkGiver_Merge.JobOnThing), new[] { typeof(Pawn), typeof(Thing), typeof(bool) })]
internal static class Patch_WorkGiver_Merge_JobOnThing
{
    private static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions)
    {
        var original = new List<CodeInstruction>(instructions);
        MethodInfo getter = AccessTools.PropertyGetter(
            typeof(ISlotGroup),
            nameof(ISlotGroup.HeldThings));
        MethodInfo replacement = AccessTools.Method(
            typeof(MergeableCandidateCache),
            nameof(MergeableCandidateCache.GetCandidates));
        int callSite = -1;
        for (int i = 0; i < original.Count; i++)
        {
            if (getter == null || !original[i].Calls(getter))
                continue;
            if (callSite >= 0)
                throw new InvalidOperationException("Multiple merge candidate call sites.");
            callSite = i;
        }

        if (callSite < 0 || replacement == null)
            throw new InvalidOperationException("Could not resolve the merge candidate call site.");

        var loadSource = new CodeInstruction(OpCodes.Ldarg_2);
        loadSource.labels.AddRange(original[callSite].labels);
        loadSource.blocks.AddRange(original[callSite].blocks);
        original[callSite] = loadSource;
        original.Insert(callSite + 1, new CodeInstruction(OpCodes.Call, replacement));
        return original;
    }
}
