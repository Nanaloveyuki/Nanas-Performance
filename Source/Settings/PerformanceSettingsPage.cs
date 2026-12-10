using System;
using IrisMenus;
using IrisMenus.UI;
using UnityEngine;
using UnityStubs.Gui;
using Verse;

namespace NanasPerformance;

internal sealed class PerformanceSettingsPage : MenuNativePage
{
    // IrisMenus 2.0.3 reserves this width before invoking the scroll content callback.
    private const float ScrollGutter = 20f;
    private const float Padding = 12f;
    private readonly UiContext ui;
    private readonly PerformanceSettings settings;
    private readonly UiScrollView scroll;
    private readonly OptionRow wolfein;
    private readonly OptionRow milira;
    private readonly OptionRow sarielShield;
    private readonly OptionRow kiiroAnimation;
    private readonly OptionRow kiiroGumJob;
    private readonly OptionRow harAddon;
    private readonly OptionRow harAddonVisibility;
    private readonly OptionRow harRace;
    private readonly OptionRow harConditionalAddon;
    private readonly OptionRow facialAnimation;
    private readonly OptionRow facialThoughtMatch;
    private readonly OptionRow facialAnimationInit;
    private readonly OptionRow ancotAddonRegeneration;
    private readonly OptionRow toddlersCarriedTick;
    private readonly Action<Rect> drawContent;

    internal PerformanceSettingsPage(UiContext ui, PerformanceSettings settings,
        bool wolfeinLoaded, bool wolfeinPatchUnavailable, bool miliraLoaded, bool miliraPatchUnavailable,
        bool sarielLoaded, bool sarielShieldPatchUnavailable,
        bool kiiroAnimationLoaded, bool kiiroAnimationPatchUnavailable, bool kiiroGumLoaded, bool kiiroGumJobPatchUnavailable, bool harLoaded,
        bool harAddonPatchUnavailable, bool harAddonVisibilityPatchUnavailable, bool harRacePatchUnavailable,
        bool harConditionalAddonLoaded, bool harConditionalAddonPatchUnavailable,
        bool facialAnimationLoaded, bool facialFramePatchUnavailable, bool facialThoughtMatchPatchUnavailable, bool facialAnimationInitPatchUnavailable,
        bool ancotHarLoaded, bool ancotAddonRegenerationPatchUnavailable,
        bool toddlersCarriedTickLoaded, bool toddlersCarriedTickPatchUnavailable)
    {
        this.ui = ui;
        if (!wolfeinLoaded && !miliraLoaded && !sarielLoaded && !kiiroAnimationLoaded && !kiiroGumLoaded && !harLoaded
            && !facialAnimationLoaded && !ancotHarLoaded && !toddlersCarriedTickLoaded)
            return;

        this.settings = settings;
        scroll = new UiScrollView(ui);
        drawContent = DrawContent;
        if (wolfeinLoaded)
            wolfein = new OptionRow(ui, "NanasPerformance_WolfeinRace", "NanasPerformance_WolfeinCorpseFaceLookup",
                "NanasPerformance_WolfeinCorpseFaceLookupDetails", wolfeinPatchUnavailable);
        if (miliraLoaded)
            milira = new OptionRow(ui, "NanasPerformance_MiliraRace", "NanasPerformance_MiliraWingLookup",
                "NanasPerformance_MiliraWingLookupDetails", miliraPatchUnavailable);
        if (sarielLoaded)
            sarielShield = new OptionRow(ui, "NanasPerformance_MiliraImperium", "NanasPerformance_SarielShieldLookup",
                "NanasPerformance_SarielShieldLookupDetails", sarielShieldPatchUnavailable);
        if (kiiroAnimationLoaded)
            kiiroAnimation = new OptionRow(ui, "NanasPerformance_KiiroEarTailAnimation", "NanasPerformance_KiiroCycleLookup",
                "NanasPerformance_KiiroCycleLookupDetails", kiiroAnimationPatchUnavailable);
        if (kiiroGumLoaded)
            kiiroGumJob = new OptionRow(ui, "NanasPerformance_KiiroSchizonepetaGum", "NanasPerformance_KiiroGumJobLookup",
                "NanasPerformance_KiiroGumJobLookupDetails", kiiroGumJobPatchUnavailable);
        if (harLoaded)
        {
            harAddon = new OptionRow(ui, "NanasPerformance_HumanoidAlienRaces", "NanasPerformance_HarAddonOffsetLookup",
                "NanasPerformance_HarAddonOffsetLookupDetails", harAddonPatchUnavailable);
            harAddonVisibility = new OptionRow(ui, null, "NanasPerformance_HarAddonVisibilityLookup",
                "NanasPerformance_HarAddonVisibilityLookupDetails", harAddonVisibilityPatchUnavailable);
            harRace = new OptionRow(ui, null, "NanasPerformance_HarRaceLookup",
                "NanasPerformance_HarRaceLookupDetails", harRacePatchUnavailable);
            if (harConditionalAddonLoaded)
                harConditionalAddon = new OptionRow(ui, null, "NanasPerformance_HarConditionalAddonLookup",
                    "NanasPerformance_HarConditionalAddonLookupDetails", harConditionalAddonPatchUnavailable);
        }
        if (facialAnimationLoaded)
        {
            facialAnimation = new OptionRow(ui, "NanasPerformance_FacialAnimation", "NanasPerformance_FacialFrameLookup",
                "NanasPerformance_FacialFrameLookupDetails", facialFramePatchUnavailable);
            facialThoughtMatch = new OptionRow(ui, null, "NanasPerformance_FacialThoughtMatchLookup",
                "NanasPerformance_FacialThoughtMatchLookupDetails", facialThoughtMatchPatchUnavailable);
            facialAnimationInit = new OptionRow(ui, null, "NanasPerformance_FacialAnimationInitLookup",
                "NanasPerformance_FacialAnimationInitLookupDetails", facialAnimationInitPatchUnavailable);
        }
        if (ancotHarLoaded)
            ancotAddonRegeneration = new OptionRow(ui, "NanasPerformance_AncotLibrary", "NanasPerformance_AncotAddonRegenerationLookup",
                "NanasPerformance_AncotAddonRegenerationLookupDetails", ancotAddonRegenerationPatchUnavailable);
        if (toddlersCarriedTickLoaded)
            toddlersCarriedTick = new OptionRow(ui, "NanasPerformance_ToddlersAddon", "NanasPerformance_ToddlersCarriedTickGate",
                "NanasPerformance_ToddlersCarriedTickGateDetails", toddlersCarriedTickPatchUnavailable);
    }

    public override void Draw(Rect rect)
    {
        if (scroll == null)
        {
            ui.Label(rect, "NanasPerformance_NoAvailableOptions".Translate(), ui.Palette.Muted,
                TextAnchor.MiddleCenter, wrap: true);
            return;
        }

        float scale = ui.Scale;
        float width = Mathf.Max(1f, rect.width - ScrollGutter - 2f * Padding * scale);
        float height = (wolfein?.Measure(width) ?? 0f) + (milira?.Measure(width) ?? 0f)
            + (sarielShield?.Measure(width) ?? 0f) + (kiiroAnimation?.Measure(width) ?? 0f)
            + (kiiroGumJob?.Measure(width) ?? 0f)
            + (harAddon?.Measure(width) ?? 0f) + (harAddonVisibility?.Measure(width) ?? 0f)
            + (harRace?.Measure(width) ?? 0f) + (harConditionalAddon?.Measure(width) ?? 0f)
            + (facialAnimation?.Measure(width) ?? 0f) + (facialThoughtMatch?.Measure(width) ?? 0f)
            + (facialAnimationInit?.Measure(width) ?? 0f)
            + (ancotAddonRegeneration?.Measure(width) ?? 0f) + (toddlersCarriedTick?.Measure(width) ?? 0f);
        scroll.Draw(rect, height, drawContent);
    }

    private void DrawContent(Rect rect)
    {
        float inset = Padding * ui.Scale;
        float width = Mathf.Max(1f, rect.width - 2f * inset);
        float x = rect.x + inset;
        float y = rect.y;
        if (wolfein != null)
        {
            wolfein.Draw(x, y, width, ref settings.WolfeinCorpseFaceLookup);
            y += wolfein.Height;
        }
        if (milira != null)
        {
            milira.Draw(x, y, width, ref settings.MiliraWingLookup);
            y += milira.Height;
        }
        if (sarielShield != null)
        {
            sarielShield.Draw(x, y, width, ref settings.SarielShieldLookup);
            y += sarielShield.Height;
        }
        if (kiiroAnimation != null)
        {
            kiiroAnimation.Draw(x, y, width, ref settings.KiiroCycleLookup);
            y += kiiroAnimation.Height;
        }
        if (kiiroGumJob != null)
        {
            kiiroGumJob.Draw(x, y, width, ref settings.KiiroGumJobLookup);
            y += kiiroGumJob.Height;
        }
        if (harAddon != null)
        {
            harAddon.Draw(x, y, width, ref settings.HarAddonOffsetLookup);
            y += harAddon.Height;
        }
        if (harAddonVisibility != null)
        {
            harAddonVisibility.Draw(x, y, width, ref settings.HarAddonVisibilityLookup);
            y += harAddonVisibility.Height;
        }
        if (harRace != null)
        {
            harRace.Draw(x, y, width, ref settings.HarRaceLookup);
            y += harRace.Height;
        }
        if (harConditionalAddon != null)
        {
            harConditionalAddon.Draw(x, y, width, ref settings.HarConditionalAddonLookup);
            y += harConditionalAddon.Height;
        }
        if (facialAnimation != null)
        {
            facialAnimation.Draw(x, y, width, ref settings.FacialFrameLookup);
            y += facialAnimation.Height;
            facialThoughtMatch.Draw(x, y, width, ref settings.FacialThoughtMatchLookup);
            y += facialThoughtMatch.Height;
            facialAnimationInit.Draw(x, y, width, ref settings.FacialAnimationInitLookup);
            y += facialAnimationInit.Height;
        }
        if (ancotAddonRegeneration != null)
        {
            ancotAddonRegeneration.Draw(x, y, width, ref settings.AncotAddonRegenerationLookup);
            y += ancotAddonRegeneration.Height;
        }
        toddlersCarriedTick?.Draw(x, y, width, ref settings.ToddlersCarriedTickGate);
    }

    public override void Dispose()
    {
        scroll?.Dispose();
        wolfein?.Dispose();
        milira?.Dispose();
        sarielShield?.Dispose();
        kiiroAnimation?.Dispose();
        kiiroGumJob?.Dispose();
        harAddon?.Dispose();
        harAddonVisibility?.Dispose();
        harRace?.Dispose();
        harConditionalAddon?.Dispose();
        facialAnimation?.Dispose();
        facialThoughtMatch?.Dispose();
        facialAnimationInit?.Dispose();
        ancotAddonRegeneration?.Dispose();
        toddlersCarriedTick?.Dispose();
    }

    private sealed class OptionRow : IDisposable
    {
        private readonly UiContext ui;
        private readonly UiSwitch toggle;
        private readonly string title;
        private readonly string label;
        private readonly string details;
        private readonly string status;
        private float detailsHeight;
        private float statusHeight;
        private float HeaderHeight => title == null ? 0f : 28f * ui.Scale;
        internal float Height => HeaderHeight + 68f * ui.Scale + detailsHeight + statusHeight;

        internal OptionRow(UiContext ui, string titleKey, string labelKey, string detailsKey, bool unavailable)
        {
            this.ui = ui;
            toggle = new UiSwitch(ui);
            title = titleKey == null ? null : titleKey.Translate().ToString();
            label = labelKey.Translate();
            details = detailsKey.Translate();
            status = (unavailable ? "NanasPerformance_PatchUnavailable" : "NanasPerformance_RestartRequired").Translate();
        }

        internal float Measure(float width)
        {
            detailsHeight = MeasureWrappedLabel(details, width);
            statusHeight = MeasureWrappedLabel(status, width);
            return Height;
        }

        private float MeasureWrappedLabel(string text, float width)
            => Mathf.Max(24f * ui.Scale, GuiBackend.Current?.MeasureText(1, ui.FontSize, ui.FontStyle, text, width).y ?? 0f);

        internal void Draw(float x, float y, float width, ref bool enabled)
        {
            float scale = ui.Scale;
            if (title != null)
                ui.Label(new Rect(x, y + 8f * scale, width, HeaderHeight), title, ui.Palette.Muted);
            float controlsY = y + HeaderHeight;
            enabled = toggle.Draw(new Rect(x, controlsY + 8f * scale, width, 40f * scale), enabled, label, scale: scale);
            float detailsY = controlsY + 52f * scale;
            ui.Label(new Rect(x, detailsY, width, detailsHeight), details, ui.Palette.Ink, TextAnchor.UpperLeft, wrap: true);
            ui.Label(new Rect(x, detailsY + detailsHeight + 4f * scale, width, statusHeight), status, ui.Palette.Muted,
                TextAnchor.UpperLeft, wrap: true);
        }

        public void Dispose()
        {
            ui.Release(toggle.Id);
            if (ui.IsFocused(toggle.Id))
                ui.Focus(default);
        }
    }
}
