using IrisMenus;
using Verse;

namespace NanasPerformance;

public sealed class NanasPerformanceMod : Mod
{
    private const string PerformancePageId = "optimizations";

    public NanasPerformanceMod(ModContentPack content) : base(content)
    {
        GetSettings<PerformanceSettings>();

        MenuRegistry.Register(this, PerformancePageId,
            static () => "NanasPerformance_PerformanceOptions".Translate(), static _ => { }, WriteSettings);
        MenuRegistry.RegisterPresentation(this, PerformancePageId,
            new MenuPresentation(static ui => new PerformanceSettingsPage(ui)));
    }

    public override string SettingsCategory() => Content.Name;
}

internal sealed class PerformanceSettings : ModSettings
{
}
