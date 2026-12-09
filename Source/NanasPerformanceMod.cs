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

    public NanasPerformanceMod(ModContentPack content) : base(content)
    {
        settings = GetSettings<PerformanceSettings>();

        MenuRegistry.Register(this, PerformancePageId,
            static () => "NanasPerformance_PerformanceOptions".Translate(), static _ => { }, WriteSettings);
        MenuRegistry.RegisterPresentation(this, PerformancePageId,
            new MenuPresentation(ui => new PerformanceSettingsPage(ui, settings, wolfeinLoaded, wolfeinPatchUnavailable)));
    }

    public override string SettingsCategory() => Content.Name;

    internal void ConfigurePatches()
    {
        var wolfein = LoadedModManager.RunningModsListForReading.Find(mod =>
            string.Equals(mod.PackageIdPlayerFacing, WolfeinCorpseFaceLookup.PackageId, StringComparison.OrdinalIgnoreCase));
        wolfeinLoaded = wolfein != null;
        wolfeinPatchUnavailable = wolfeinLoaded && settings.WolfeinCorpseFaceLookup
            && !WolfeinCorpseFaceLookup.TryInstall(wolfein);
    }
}

internal sealed class PerformanceSettings : ModSettings
{
    internal bool WolfeinCorpseFaceLookup;

    public override void ExposeData() => Scribe_Values.Look(ref WolfeinCorpseFaceLookup, "wolfeinCorpseFaceLookup", false);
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
