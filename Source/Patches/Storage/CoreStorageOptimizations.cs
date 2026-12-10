using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NanasPerformance.Storage;

internal readonly record struct CoreStorageStatus(
    bool DenseUnavailable, bool ScanUnavailable, bool MergeUnavailable, bool IndexUnavailable, bool CompactUnavailable);

internal static class CoreStorageOptimizations
{
    internal const string LegacyPackageId = "Nanaloveyuki.SaveYourStorageAndTickEveryMinute";
    internal static int MinimumItems { get; private set; } = 12;

    internal static CoreStorageStatus Install(Harmony harmony, PerformanceSettings settings, bool legacyLoaded)
    {
        CompactStorageDisplay.MinimumStacks = settings.CompactStorageMinimumStacks;
        bool compactUnavailable = settings.CompactStorageDraw
            && (!ListVersionAccessor.IsAvailable || !TryInstallCompactDisplay(harmony));
        if (legacyLoaded)
        {
            if (compactUnavailable)
                Log.Warning("[Nanas Performance] Compact storage drawing was unavailable.");
            return new CoreStorageStatus(CompactUnavailable: compactUnavailable, DenseUnavailable: false,
                ScanUnavailable: false, MergeUnavailable: false, IndexUnavailable: false);
        }

        MinimumItems = settings.DenseStorageMinimumItems;

        var getCount = AccessTools.DeclaredMethod(typeof(GridsUtility), nameof(GridsUtility.GetItemCount), [typeof(IntVec3), typeof(Map)]);
        var itemCenter = AccessTools.DeclaredMethod(typeof(GenThing), "ItemCenterAt", [typeof(Thing)]);
        var noBlockers = AccessTools.DeclaredMethod(typeof(StoreUtility), "NoStorageBlockersIn", [typeof(IntVec3), typeof(Map), typeof(Thing)]);
        var mergeJob = AccessTools.DeclaredMethod(typeof(WorkGiver_Merge), nameof(WorkGiver_Merge.JobOnThing), [typeof(Pawn), typeof(Thing), typeof(bool)]);
        var contains = AccessTools.DeclaredMethod(typeof(ListerThings), nameof(ListerThings.Contains), [typeof(Thing)]);

        var gridHooks = new (MethodBase, Type)[]
        {
            (AccessTools.DeclaredMethod(typeof(ThingGrid), nameof(ThingGrid.Register), [typeof(Thing)]),
                typeof(Patch_ThingGrid_Register_DenseThingCaches)),
            (AccessTools.DeclaredMethod(typeof(ThingGrid), nameof(ThingGrid.Deregister), [typeof(Thing), typeof(bool)]),
                typeof(Patch_ThingGrid_Deregister_DenseThingCaches))
        };

        bool denseReady = settings.DenseStorageDraw && ListVersionAccessor.IsAvailable && OwnOrUnpatched(harmony, getCount, itemCenter);
        bool mergeReady = settings.StorageMergeCandidates && ListVersionAccessor.IsAvailable && OwnOrUnpatched(harmony, mergeJob);
        bool track = (denseReady || mergeReady) && TryInstall(harmony, "storage grid tracking", gridHooks);
        bool dense = denseReady && track && TryInstall(harmony, "dense storage drawing",
            (getCount, typeof(Patch_GridsUtility_GetItemCount)), (itemCenter, typeof(Patch_GenThing_ItemCenterAt)));
        bool merge = mergeReady && track && TryInstall(harmony, "storage merge candidates",
            (mergeJob, typeof(Patch_WorkGiver_Merge_JobOnThing)),
            (AccessTools.DeclaredMethod(typeof(ListerMergeables), nameof(ListerMergeables.Notify_SlotGroupChanged), [typeof(SlotGroup)]),
                typeof(Patch_ListerMergeables_NotifySlotGroupChanged_DenseThingCaches)));
        if (track && !dense && !merge)
            Unpatch(harmony, gridHooks);

        bool scan = settings.StorageSinglePass && OwnOrUnpatched(harmony, getCount, noBlockers)
            && TryInstall(harmony, "storage blocker scan", (noBlockers, typeof(Patch_StoreUtility_NoStorageBlockersIn)));
        bool index = settings.GlobalThingMembership && ListVersionAccessor.IsAvailable && OwnOrUnpatched(harmony, contains)
            && TryInstall(harmony, "global object membership",
                (AccessTools.DeclaredMethod(typeof(ListerThings), nameof(ListerThings.Add), [typeof(Thing)]), typeof(Patch_ListerThings_Add)),
                (AccessTools.DeclaredMethod(typeof(ListerThings), nameof(ListerThings.Remove), [typeof(Thing)]), typeof(Patch_ListerThings_Remove)),
                (AccessTools.DeclaredMethod(typeof(ListerThings), nameof(ListerThings.Clear), Type.EmptyTypes), typeof(Patch_ListerThings_Clear)),
                (contains, typeof(Patch_ListerThings_Contains)));

        var status = new CoreStorageStatus(settings.DenseStorageDraw && !dense, settings.StorageSinglePass && !scan,
            settings.StorageMergeCandidates && !merge, settings.GlobalThingMembership && !index, compactUnavailable);
        if (status.DenseUnavailable || status.ScanUnavailable || status.MergeUnavailable || status.IndexUnavailable || status.CompactUnavailable)
            Log.Warning($"[Nanas Performance] Some storage optimizations were unavailable: {status}.");
        return status;
    }

    private static bool TryInstallCompactDisplay(Harmony harmony)
    {
        var takePrint = AccessTools.DeclaredMethod(typeof(SectionLayer_ThingsGeneral), "TakePrintFrom", [typeof(Thing)]);
        var overlay = AccessTools.DeclaredMethod(typeof(ThingOverlays), nameof(ThingOverlays.ThingOverlaysOnGUI), Type.EmptyTypes);
        if (!OwnOrUnpatched(harmony, takePrint, overlay,
            AccessTools.DeclaredMethod(typeof(Thing), nameof(Thing.DrawGUIOverlay), Type.EmptyTypes),
            AccessTools.DeclaredMethod(typeof(ThingWithComps), nameof(Thing.DrawGUIOverlay), Type.EmptyTypes),
            AccessTools.DeclaredMethod(typeof(Thing), nameof(Thing.Print), [typeof(SectionLayer)]),
            AccessTools.DeclaredMethod(typeof(ThingWithComps), nameof(Thing.Print), [typeof(SectionLayer)])))
            return false;

        return TryInstall(harmony, "compact storage drawing",
            (takePrint, typeof(Patch_SectionLayer_ThingsGeneral_TakePrintFrom)),
            (overlay, typeof(Patch_ThingOverlays_CompactStorage)));
    }

    private static bool OwnOrUnpatched(Harmony harmony, params MethodBase[] targets)
        => targets.All(target => target != null
            && (Harmony.GetPatchInfo(target)?.Owners.All(owner => owner == harmony.Id) ?? true));

    private static bool TryInstall(Harmony harmony, string label, params (MethodBase Target, Type Patch)[] patches)
    {
        try
        {
            foreach (var (target, patch) in patches)
            {
                if (target == null)
                    throw new MissingMethodException(patch.Name);
                harmony.CreateClassProcessor(patch).Patch();
                if (!InstalledMethods(harmony, target, patch).Any())
                    throw new InvalidOperationException($"No patch applied to {target}.");
            }
        }
        catch (Exception exception)
        {
            Unpatch(harmony, patches);
            Log.Warning($"[Nanas Performance] Could not apply {label}: {exception}");
            return false;
        }

        Log.Message($"[Nanas Performance] Applied {label}.");
        return true;
    }

    private static void Unpatch(Harmony harmony, (MethodBase Target, Type Patch)[] patches)
    {
        foreach (var (target, patch) in patches)
        {
            if (target == null)
                continue;
            foreach (var method in InstalledMethods(harmony, target, patch).Distinct().ToArray())
                harmony.Unpatch(target, method);
        }
    }

    private static System.Collections.Generic.IEnumerable<MethodInfo> InstalledMethods(Harmony harmony, MethodBase target, Type patch)
    {
        var info = Harmony.GetPatchInfo(target);
        return info == null ? [] : info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers)
            .Where(entry => entry.owner == harmony.Id && entry.PatchMethod.DeclaringType == patch)
            .Select(entry => entry.PatchMethod);
    }
}
