using System;
using HarmonyLib;
using IrisMenus;
using NanasPerformance.Outerrealm;
using NanasPerformance.Storage;
using Verse;

namespace NanasPerformance;

public sealed class NanasPerformanceMod : Mod
{
    private const string PerformancePageId = "optimizations";
    private const string DiagnosticsPageId = "diagnostics";
    private readonly PerformanceSettings settings;
    private bool wolfeinLoaded;
    private bool wolfeinPatchUnavailable;
    private bool miliraLoaded;
    private bool miliraPatchUnavailable;
    private bool sarielLoaded;
    private bool sarielShieldPatchUnavailable;
    private bool kiiroAnimationLoaded;
    private bool kiiroAnimationPatchUnavailable;
    private bool kiiroGumLoaded;
    private bool kiiroGumJobPatchUnavailable;
    private bool harLoaded;
    private bool harAddonPatchUnavailable;
    private bool harAddonVisibilityPatchUnavailable;
    private bool harRacePatchUnavailable;
    private bool harConditionalAddonLoaded;
    private bool harConditionalAddonPatchUnavailable;
    private bool facialAnimationLoaded;
    private bool facialFramePatchUnavailable;
    private bool facialThoughtMatchPatchUnavailable;
    private bool facialAnimationInitPatchUnavailable;
    private bool ancotHarLoaded;
    private bool ancotAddonRegenerationPatchUnavailable;
    private bool toddlersCarriedTickLoaded;
    private bool toddlersCarriedTickPatchUnavailable;
    private bool legacyStorageLoaded;
    private CoreStorageStatus storage;
    private bool outerrealmLoaded;
    private bool outerrealmUnavailable;

    public NanasPerformanceMod(ModContentPack content) : base(content)
    {
        settings = GetSettings<PerformanceSettings>();
        var traceState = SaveLoadTrace.Configure(settings.TraceMode);

        MenuRegistry.Register(this, PerformancePageId,
            static () => "NanasPerformance_PerformanceOptions".Translate(), static _ => { }, WriteSettings);
        MenuRegistry.RegisterPresentation(this, PerformancePageId,
            new MenuPresentation(ui => new PerformanceSettingsPage(ui, settings,
                wolfeinLoaded, wolfeinPatchUnavailable, miliraLoaded, miliraPatchUnavailable,
                sarielLoaded, sarielShieldPatchUnavailable,
                kiiroAnimationLoaded, kiiroAnimationPatchUnavailable, kiiroGumLoaded, kiiroGumJobPatchUnavailable, harLoaded,
                harAddonPatchUnavailable, harAddonVisibilityPatchUnavailable, harRacePatchUnavailable,
                harConditionalAddonLoaded, harConditionalAddonPatchUnavailable,
                facialAnimationLoaded, facialFramePatchUnavailable, facialThoughtMatchPatchUnavailable, facialAnimationInitPatchUnavailable,
                ancotHarLoaded, ancotAddonRegenerationPatchUnavailable,
                toddlersCarriedTickLoaded, toddlersCarriedTickPatchUnavailable,
                legacyStorageLoaded, storage, outerrealmLoaded, outerrealmUnavailable)));
        MenuRegistry.RegisterSubItem(this, DiagnosticsPageId,
            static () => "NanasPerformance_DiagnosticsPage".Translate(), static _ => { }, WriteSettings);
        MenuRegistry.RegisterPresentation(this, DiagnosticsPageId,
            new MenuPresentation(ui => new DiagnosticsSettingsPage(ui, settings, traceState)));
    }

    public override string SettingsCategory() => Content.Name;

    internal void ConfigurePatches()
    {
        var wolfein = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, WolfeinCorpseFaceLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        wolfeinLoaded = wolfein != null;
        wolfeinPatchUnavailable = wolfeinLoaded && settings.WolfeinCorpseFaceLookup
            && !WolfeinCorpseFaceLookup.TryInstall(wolfein);

        var milira = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, MiliraWingLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        miliraLoaded = milira != null;
        miliraPatchUnavailable = miliraLoaded && settings.MiliraWingLookup && !MiliraWingLookup.TryInstall(milira);

        var imperium = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, SarielShieldLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        sarielLoaded = imperium != null && SarielShieldLookup.HasPayload(imperium);
        sarielShieldPatchUnavailable = sarielLoaded && settings.SarielShieldLookup && !SarielShieldLookup.TryInstall(imperium);

        var kiiroAnimation = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, KiiroCycleLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        kiiroAnimationLoaded = kiiroAnimation != null;
        kiiroAnimationPatchUnavailable = kiiroAnimationLoaded && settings.KiiroCycleLookup && !KiiroCycleLookup.TryInstall(kiiroAnimation);

        var kiiroGum = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, KiiroGumJobLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        kiiroGumLoaded = kiiroGum != null && KiiroGumJobLookup.HasPayload(kiiroGum);
        kiiroGumJobPatchUnavailable = kiiroGumLoaded && settings.KiiroGumJobLookup && !KiiroGumJobLookup.TryInstall(kiiroGum);

        var har = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, HarAddonOffsetLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        harLoaded = har != null;
        harAddonPatchUnavailable = harLoaded && settings.HarAddonOffsetLookup && !HarAddonOffsetLookup.TryInstall(har);
        harAddonVisibilityPatchUnavailable = harLoaded && settings.HarAddonVisibilityLookup && !HarAddonVisibilityLookup.TryInstall(har);
        harRacePatchUnavailable = harLoaded && settings.HarRaceLookup && !HarRaceLookup.TryInstall(har);
        harConditionalAddonLoaded = harLoaded && HarConditionalAddonLookup.HasPayload(har);
        harConditionalAddonPatchUnavailable = harConditionalAddonLoaded && settings.HarConditionalAddonLookup
            && !HarConditionalAddonLookup.TryInstall(har);

        var ancot = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, AncotAddonRegenerationLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        ancotHarLoaded = harLoaded && ancot != null && AncotAddonRegenerationLookup.HasPayloads(ancot, har);
        ancotAddonRegenerationPatchUnavailable = ancotHarLoaded && settings.AncotAddonRegenerationLookup
            && !AncotAddonRegenerationLookup.TryInstall(ancot, har);

        var facialAnimation = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, FacialFrameLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        facialAnimationLoaded = facialAnimation != null && FacialThoughtMatchLookup.HasPayload(facialAnimation);
        facialFramePatchUnavailable = facialAnimationLoaded && settings.FacialFrameLookup && !FacialFrameLookup.TryInstall(facialAnimation);
        facialThoughtMatchPatchUnavailable = facialAnimationLoaded && settings.FacialThoughtMatchLookup
            && !FacialThoughtMatchLookup.TryInstall(facialAnimation);
        facialAnimationInitPatchUnavailable = facialAnimationLoaded && settings.FacialAnimationInitLookup
            && !FacialAnimationInitLookup.TryInstall(facialAnimation);

        var toddlersAddon = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, ToddlersCarriedTickGate.PackageId, StringComparison.OrdinalIgnoreCase));
        var rimTalkToddlersExpansion = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, ToddlersCarriedTickGate.RtePackageId, StringComparison.OrdinalIgnoreCase));
        toddlersCarriedTickLoaded = toddlersAddon != null && rimTalkToddlersExpansion != null
            && ToddlersCarriedTickGate.HasPayloads(toddlersAddon, rimTalkToddlersExpansion);
        toddlersCarriedTickPatchUnavailable = toddlersCarriedTickLoaded && settings.ToddlersCarriedTickGate
            && !ToddlersCarriedTickGate.TryInstall(toddlersAddon, rimTalkToddlersExpansion);

        legacyStorageLoaded = FindLoaded(CoreStorageOptimizations.LegacyPackageId) != null;
        var outerrealm = FindLoaded(OuterrealmTechAdapter.PackageId);
        outerrealmLoaded = outerrealm != null;
        var harmony = new Harmony("Nanaloveyuki.NanasPerformance");
        storage = CoreStorageOptimizations.Install(harmony, settings, legacyStorageLoaded);
        if (legacyStorageLoaded)
        {
            Log.Message("[Nanas Performance] S.Y.S.T.E.M. is enabled and owns the overlapping storage optimizations.");
            return;
        }

        outerrealmUnavailable = outerrealmLoaded && settings.OuterrealmLeaseThrottle
            && !OuterrealmTechAdapter.TryInstall(harmony, outerrealm, settings);
    }

    private static ModContentPack FindLoaded(string packageId)
        => LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, packageId, StringComparison.OrdinalIgnoreCase));
}

internal sealed class PerformanceSettings : ModSettings
{
    internal SaveLoadTraceMode TraceMode;
    internal bool WolfeinCorpseFaceLookup;
    internal bool MiliraWingLookup;
    internal bool SarielShieldLookup;
    internal bool KiiroCycleLookup;
    internal bool KiiroGumJobLookup;
    internal bool HarAddonOffsetLookup;
    internal bool HarAddonVisibilityLookup;
    internal bool HarRaceLookup;
    internal bool HarConditionalAddonLookup;
    internal bool FacialFrameLookup;
    internal bool FacialThoughtMatchLookup;
    internal bool FacialAnimationInitLookup;
    internal bool AncotAddonRegenerationLookup;
    internal bool ToddlersCarriedTickGate;
    internal bool DenseStorageDraw;
    internal bool CompactStorageDraw;
    internal bool StorageSinglePass;
    internal bool StorageMergeCandidates;
    internal bool GlobalThingMembership;
    internal bool OuterrealmLeaseThrottle;
    internal int DenseStorageMinimumItems = 12;
    internal int CompactStorageMinimumStacks = CompactStorageDisplay.DefaultMinimumStacks;
    internal int OuterrealmReturnsPerTick = 8;
    internal float OuterrealmMillisecondsPerTick = 0.5f;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref TraceMode, "saveLoadTraceMode", SaveLoadTraceMode.Off);
        if (!Enum.IsDefined(TraceMode))
            TraceMode = SaveLoadTraceMode.Off;
        Scribe_Values.Look(ref WolfeinCorpseFaceLookup, "wolfeinCorpseFaceLookup", false);
        Scribe_Values.Look(ref MiliraWingLookup, "miliraWingLookup", false);
        Scribe_Values.Look(ref SarielShieldLookup, "sarielShieldLookup", false);
        Scribe_Values.Look(ref KiiroCycleLookup, "kiiroCycleLookup", false);
        Scribe_Values.Look(ref KiiroGumJobLookup, "kiiroGumJobLookup", false);
        Scribe_Values.Look(ref HarAddonOffsetLookup, "harAddonOffsetLookup", false);
        Scribe_Values.Look(ref HarAddonVisibilityLookup, "harAddonVisibilityLookup", false);
        Scribe_Values.Look(ref HarRaceLookup, "harRaceLookup", false);
        Scribe_Values.Look(ref HarConditionalAddonLookup, "harConditionalAddonLookup", false);
        Scribe_Values.Look(ref FacialFrameLookup, "facialFrameLookup", false);
        Scribe_Values.Look(ref FacialThoughtMatchLookup, "facialThoughtMatchLookup", false);
        Scribe_Values.Look(ref FacialAnimationInitLookup, "facialAnimationInitLookup", false);
        Scribe_Values.Look(ref AncotAddonRegenerationLookup, "ancotAddonRegenerationLookup", false);
        Scribe_Values.Look(ref ToddlersCarriedTickGate, "toddlersCarriedTickGate", false);
        Scribe_Values.Look(ref DenseStorageDraw, "denseStorageDraw", false);
        Scribe_Values.Look(ref CompactStorageDraw, "compactStorageDraw", false);
        Scribe_Values.Look(ref StorageSinglePass, "storageSinglePass", false);
        Scribe_Values.Look(ref StorageMergeCandidates, "storageMergeCandidates", false);
        Scribe_Values.Look(ref GlobalThingMembership, "globalThingMembership", false);
        Scribe_Values.Look(ref OuterrealmLeaseThrottle, "outerrealmLeaseThrottle", false);
        Scribe_Values.Look(ref DenseStorageMinimumItems, "denseStorageMinimumItems", 12);
        Scribe_Values.Look(ref CompactStorageMinimumStacks, "compactStorageMinimumStacks", CompactStorageDisplay.DefaultMinimumStacks);
        Scribe_Values.Look(ref OuterrealmReturnsPerTick, "outerrealmReturnsPerTick", 8);
        Scribe_Values.Look(ref OuterrealmMillisecondsPerTick, "outerrealmMillisecondsPerTick", 0.5f);
        DenseStorageMinimumItems = Math.Clamp(DenseStorageMinimumItems, 6, 64);
        CompactStorageMinimumStacks = Math.Clamp(CompactStorageMinimumStacks, 2, 64);
        OuterrealmReturnsPerTick = Math.Clamp(OuterrealmReturnsPerTick, 1, 64);
        OuterrealmMillisecondsPerTick = float.IsFinite(OuterrealmMillisecondsPerTick)
            ? Math.Clamp(OuterrealmMillisecondsPerTick, 0.05f, 5f) : 0.5f;
    }
}

[StaticConstructorOnStartup]
internal static class PatchStartup
{
    static PatchStartup()
    {
        // Run after the startup constructors that install upstream Harmony patches.
        LongEventHandler.ExecuteWhenFinished(static () => LoadedModManager.GetMod<NanasPerformanceMod>()?.ConfigurePatches());
    }
}
