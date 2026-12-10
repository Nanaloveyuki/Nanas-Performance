using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;

namespace NanasPerformance.Storage;

internal static class ListerThingsMembershipIndex
{
    private const int MinimumIndexedCount = 64;

    private sealed class State
    {
        internal readonly HashSet<Thing> Things = new();
        internal Snapshot Snapshot;
        internal bool Exact;

        internal void Rebuild(Snapshot snapshot)
        {
            Things.Clear();
            Exact = true;
            foreach (Thing thing in snapshot.Source)
            {
                if (thing == null || !Things.Add(thing))
                    Exact = false;
            }
            Snapshot = snapshot;
        }
    }

    internal readonly record struct Snapshot(List<Thing> Source, int Count, int Version)
    {
        internal static Snapshot Read(ListerThings lister)
        {
            var source = lister.AllThings;
            return ListVersionAccessor.TryGet(source, out int version) ? new(source, source.Count, version) : default;
        }
    }

    private static readonly ConditionalWeakTable<ListerThings, State> States = new();

    internal static bool TryContains(ListerThings lister, Thing thing, out bool contains)
    {
        contains = false;
        if (lister.use != ListerThingsUse.Global || lister.AllThings.Count < MinimumIndexedCount)
            return false;

        var snapshot = Snapshot.Read(lister);
        if (snapshot.Source == null)
            return false;

        var state = States.GetOrCreateValue(lister);
        if (state.Snapshot != snapshot)
            state.Rebuild(snapshot);

        if (!state.Exact)
            return false;

        contains = thing != null && state.Things.Contains(thing);
        return true;
    }

    internal static void Forget(ListerThings lister) => States.Remove(lister);

    internal static Snapshot BeforeMutation(ListerThings lister)
        => lister.use == ListerThingsUse.Global && States.TryGetValue(lister, out _) ? Snapshot.Read(lister) : default;

    internal static void AfterMutation(ListerThings lister, Thing thing, Snapshot before, bool adding)
    {
        if (before.Source == null || !States.TryGetValue(lister, out var state))
            return;

        var after = Snapshot.Read(lister);
        if (state.Snapshot != before || !state.Exact || !ReferenceEquals(before.Source, after.Source)
            || after.Count != before.Count + (adding ? 1 : -1)
            || after.Version != unchecked(before.Version + (adding ? 1 : 2)))
            return;

        // RemoveSwap writes the tail into the removed slot before calling RemoveAt.
        if (thing != null && (adding ? state.Things.Add(thing) : state.Things.Remove(thing)))
            state.Snapshot = after;
    }
}

[HarmonyPatch(typeof(ListerThings), nameof(ListerThings.Add), new[] { typeof(Thing) })]
internal static class Patch_ListerThings_Add
{
    [HarmonyPriority(Priority.Last)]
    private static void Prefix(ListerThings __instance, out ListerThingsMembershipIndex.Snapshot __state)
        => __state = ListerThingsMembershipIndex.BeforeMutation(__instance);

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(ListerThings __instance, Thing t, ListerThingsMembershipIndex.Snapshot __state)
        => ListerThingsMembershipIndex.AfterMutation(__instance, t, __state, adding: true);
}

[HarmonyPatch(typeof(ListerThings), nameof(ListerThings.Remove), new[] { typeof(Thing) })]
internal static class Patch_ListerThings_Remove
{
    [HarmonyPriority(Priority.Last)]
    private static void Prefix(ListerThings __instance, out ListerThingsMembershipIndex.Snapshot __state)
        => __state = ListerThingsMembershipIndex.BeforeMutation(__instance);

    [HarmonyPriority(Priority.Last)]
    private static void Postfix(ListerThings __instance, Thing t, ListerThingsMembershipIndex.Snapshot __state)
        => ListerThingsMembershipIndex.AfterMutation(__instance, t, __state, adding: false);
}

[HarmonyPatch(typeof(ListerThings), nameof(ListerThings.Contains), new[] { typeof(Thing) })]
internal static class Patch_ListerThings_Contains
{
    [HarmonyPriority(Priority.Last)]
    private static bool Prefix(ListerThings __instance, Thing t, ref bool __result)
        => !ListerThingsMembershipIndex.TryContains(__instance, t, out __result);
}

[HarmonyPatch(typeof(ListerThings), nameof(ListerThings.Clear))]
internal static class Patch_ListerThings_Clear
{
    private static void Postfix(ListerThings __instance)
        => ListerThingsMembershipIndex.Forget(__instance);
}
