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
    private readonly OptionRow kiiroAnimation;
    private readonly Action<Rect> drawContent;

    internal PerformanceSettingsPage(UiContext ui, PerformanceSettings settings,
        bool wolfeinLoaded, bool wolfeinPatchUnavailable, bool miliraLoaded, bool miliraPatchUnavailable,
        bool kiiroAnimationLoaded, bool kiiroAnimationPatchUnavailable)
    {
        this.ui = ui;
        if (!wolfeinLoaded && !miliraLoaded && !kiiroAnimationLoaded)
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
        if (kiiroAnimationLoaded)
            kiiroAnimation = new OptionRow(ui, "NanasPerformance_KiiroEarTailAnimation", "NanasPerformance_KiiroCycleLookup",
                "NanasPerformance_KiiroCycleLookupDetails", kiiroAnimationPatchUnavailable);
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
        float height = (wolfein?.Measure(width) ?? 0f) + (milira?.Measure(width) ?? 0f) + (kiiroAnimation?.Measure(width) ?? 0f);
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
        if (kiiroAnimation != null)
            kiiroAnimation.Draw(x, y, width, ref settings.KiiroCycleLookup);
    }

    public override void Dispose()
    {
        scroll?.Dispose();
        wolfein?.Dispose();
        milira?.Dispose();
        kiiroAnimation?.Dispose();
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
        internal float Height => 96f * ui.Scale + detailsHeight + statusHeight;

        internal OptionRow(UiContext ui, string titleKey, string labelKey, string detailsKey, bool unavailable)
        {
            this.ui = ui;
            toggle = new UiSwitch(ui);
            title = titleKey.Translate();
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
            ui.Label(new Rect(x, y + 8f * scale, width, 28f * scale), title, ui.Palette.Muted);
            enabled = toggle.Draw(new Rect(x, y + 36f * scale, width, 40f * scale), enabled, label, scale: scale);
            float detailsY = y + 80f * scale;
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
