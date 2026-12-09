using System;
using IrisMenus;
using Verse;

namespace NanasPerformance;

public sealed class NanasPerformanceMod : Mod
{
    private const string PerformancePageId = "optimizations";
    private readonly PerformanceSettings settings;
    private bool wolfeinLoaded;
    private bool wolfeinPatchUnavailable;
    private bool miliraLoaded;
    private bool miliraPatchUnavailable;
    private bool milianModificationLoaded;
    private bool milianOverlayPatchUnavailable;
    private bool sarielLoaded;
    private bool sarielShieldPatchUnavailable;
    private bool kiiroAnimationLoaded;
    private bool kiiroAnimationPatchUnavailable;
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

    public NanasPerformanceMod(ModContentPack content) : base(content)
    {
        settings = GetSettings<PerformanceSettings>();

        MenuRegistry.Register(this, PerformancePageId,
            static () => "NanasPerformance_PerformanceOptions".Translate(), static _ => { }, WriteSettings);
        MenuRegistry.RegisterPresentation(this, PerformancePageId,
            new MenuPresentation(ui => new PerformanceSettingsPage(ui, settings,
                wolfeinLoaded, wolfeinPatchUnavailable, miliraLoaded, miliraPatchUnavailable,
                milianModificationLoaded, milianOverlayPatchUnavailable,
                sarielLoaded, sarielShieldPatchUnavailable,
                kiiroAnimationLoaded, kiiroAnimationPatchUnavailable, harLoaded,
                harAddonPatchUnavailable, harAddonVisibilityPatchUnavailable, harRacePatchUnavailable,
                harConditionalAddonLoaded, harConditionalAddonPatchUnavailable,
                facialAnimationLoaded, facialFramePatchUnavailable, facialThoughtMatchPatchUnavailable, facialAnimationInitPatchUnavailable,
                ancotHarLoaded, ancotAddonRegenerationPatchUnavailable)));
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

        var milianModification = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, MilianOverlayLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        milianModificationLoaded = milianModification != null && MilianOverlayLookup.HasPayload(milianModification);
        milianOverlayPatchUnavailable = milianModificationLoaded && settings.MilianOverlayLookup && !MilianOverlayLookup.TryInstall(milianModification);

        var imperium = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, SarielShieldLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        sarielLoaded = imperium != null && SarielShieldLookup.HasPayload(imperium);
        sarielShieldPatchUnavailable = sarielLoaded && settings.SarielShieldLookup && !SarielShieldLookup.TryInstall(imperium);

        var kiiroAnimation = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, KiiroCycleLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        kiiroAnimationLoaded = kiiroAnimation != null;
        kiiroAnimationPatchUnavailable = kiiroAnimationLoaded && settings.KiiroCycleLookup && !KiiroCycleLookup.TryInstall(kiiroAnimation);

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
    }
}

internal sealed class PerformanceSettings : ModSettings
{
    internal bool WolfeinCorpseFaceLookup;
    internal bool MiliraWingLookup;
    internal bool MilianOverlayLookup;
    internal bool SarielShieldLookup;
    internal bool KiiroCycleLookup;
    internal bool HarAddonOffsetLookup;
    internal bool HarAddonVisibilityLookup;
    internal bool HarRaceLookup;
    internal bool HarConditionalAddonLookup;
    internal bool FacialFrameLookup;
    internal bool FacialThoughtMatchLookup;
    internal bool FacialAnimationInitLookup;
    internal bool AncotAddonRegenerationLookup;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref WolfeinCorpseFaceLookup, "wolfeinCorpseFaceLookup", false);
        Scribe_Values.Look(ref MiliraWingLookup, "miliraWingLookup", false);
        Scribe_Values.Look(ref MilianOverlayLookup, "milianOverlayLookup", false);
        Scribe_Values.Look(ref SarielShieldLookup, "sarielShieldLookup", false);
        Scribe_Values.Look(ref KiiroCycleLookup, "kiiroCycleLookup", false);
        Scribe_Values.Look(ref HarAddonOffsetLookup, "harAddonOffsetLookup", false);
        Scribe_Values.Look(ref HarAddonVisibilityLookup, "harAddonVisibilityLookup", false);
        Scribe_Values.Look(ref HarRaceLookup, "harRaceLookup", false);
        Scribe_Values.Look(ref HarConditionalAddonLookup, "harConditionalAddonLookup", false);
        Scribe_Values.Look(ref FacialFrameLookup, "facialFrameLookup", false);
        Scribe_Values.Look(ref FacialThoughtMatchLookup, "facialThoughtMatchLookup", false);
        Scribe_Values.Look(ref FacialAnimationInitLookup, "facialAnimationInitLookup", false);
        Scribe_Values.Look(ref AncotAddonRegenerationLookup, "ancotAddonRegenerationLookup", false);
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
