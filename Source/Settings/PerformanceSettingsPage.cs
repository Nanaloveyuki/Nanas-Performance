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
    private readonly UiSwitch corpseFaceLookup;
    private readonly Action<Rect> drawContent;
    private readonly string details;
    private readonly string status;
    private float detailsHeight;
    private float statusHeight;

    internal PerformanceSettingsPage(UiContext ui, PerformanceSettings settings, bool wolfeinLoaded, bool wolfeinPatchUnavailable)
    {
        this.ui = ui;
        if (!wolfeinLoaded)
            return;

        this.settings = settings;
        scroll = new UiScrollView(ui);
        corpseFaceLookup = new UiSwitch(ui);
        drawContent = DrawContent;
        details = "NanasPerformance_WolfeinCorpseFaceLookupDetails".Translate();
        status = (wolfeinPatchUnavailable ? "NanasPerformance_WolfeinPatchUnavailable" : "NanasPerformance_RestartRequired").Translate();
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
        detailsHeight = MeasureWrappedLabel(details, width);
        statusHeight = MeasureWrappedLabel(status, width);
        scroll.Draw(rect, 96f * scale + detailsHeight + statusHeight, drawContent);
    }

    private float MeasureWrappedLabel(string text, float width)
        => Mathf.Max(24f * ui.Scale, GuiBackend.Current?.MeasureText(1, ui.FontSize, ui.FontStyle, text, width).y ?? 0f);

    private void DrawContent(Rect rect)
    {
        float scale = ui.Scale;
        float x = rect.x + Padding * scale;
        float width = Mathf.Max(1f, rect.width - 2f * Padding * scale);
        ui.Label(new Rect(x, rect.y + 8f * scale, width, 28f * scale), "NanasPerformance_WolfeinRace".Translate(), ui.Palette.Muted);
        settings.WolfeinCorpseFaceLookup = corpseFaceLookup.Draw(new Rect(x, rect.y + 36f * scale, width, 40f * scale),
            settings.WolfeinCorpseFaceLookup, "NanasPerformance_WolfeinCorpseFaceLookup".Translate(), scale: scale);
        float detailsY = rect.y + 80f * scale;
        ui.Label(new Rect(x, detailsY, width, detailsHeight), details, ui.Palette.Ink, TextAnchor.UpperLeft, wrap: true);
        ui.Label(new Rect(x, detailsY + detailsHeight + 4f * scale, width, statusHeight), status, ui.Palette.Muted,
            TextAnchor.UpperLeft, wrap: true);
    }

    public override void Dispose()
    {
        if (scroll == null)
            return;

        scroll.Dispose();
        ui.Release(corpseFaceLookup.Id);
        if (ui.IsFocused(corpseFaceLookup.Id))
            ui.Focus(default);
    }
}
