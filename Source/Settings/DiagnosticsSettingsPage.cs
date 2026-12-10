using System;
using IrisMenus;
using IrisMenus.UI;
using UnityEngine;
using UnityStubs.Gui;
using Verse;

namespace NanasPerformance;

internal sealed class DiagnosticsSettingsPage : MenuNativePage
{
    private const float ScrollGutter = 20f;
    private const float Padding = 12f;
    private const float HeaderHeight = 30f;
    private const float PickerHeight = 42f;
    private const float Gap = 8f;
    private readonly UiContext ui;
    private readonly PerformanceSettings settings;
    private readonly bool standalone;
    private readonly string title;
    private readonly string details;
    private readonly string status;
    private readonly UiScrollView scroll;
    private readonly UiSegments level;
    private readonly RestartTooltip restartTooltip;
    private readonly Action<Rect> drawContent;
    private float detailsHeight, statusHeight;

    internal DiagnosticsSettingsPage(UiContext ui, PerformanceSettings settings, SaveLoadTraceState state)
    {
        this.ui = ui;
        this.settings = settings;
        standalone = state == SaveLoadTraceState.Standalone;
        title = Text("TraceLevel");
        details = Text("TraceDetails");
        status = state switch
        {
            SaveLoadTraceState.Standalone => Text("TraceStandalone"),
            SaveLoadTraceState.Unavailable => Text("PatchUnavailable"),
            _ => null
        };
        restartTooltip = standalone ? null : new RestartTooltip(ui);
        scroll = new UiScrollView(ui);
        level = new UiSegments(ui, [Text("TraceOff"), Text("TraceTimings"), Text("TraceDetailed")]);
        drawContent = DrawContent;
    }

    public override void Draw(Rect rect)
    {
        restartTooltip?.BeginPass(rect);
        float scale = ui.Scale;
        float width = Mathf.Max(1f, rect.width - ScrollGutter - 2f * Padding * scale);
        detailsHeight = Measure(details, width);
        statusHeight = status == null ? 0f : Measure(status, width);
        float noticeSpace = status == null ? 0f : Gap * scale + statusHeight;
        bool changed = GUI.changed;
        try { scroll.Draw(rect, (2f * Padding + HeaderHeight + PickerHeight + Gap) * scale + detailsHeight + noticeSpace, drawContent); }
        finally { GUI.changed = changed; }
    }

    public override void DrawOverlay(Rect bounds) => restartTooltip?.Draw(bounds);

    private float Measure(string text, float width)
        => Mathf.Max(24f * ui.Scale, GuiBackend.Current?.MeasureText(1, ui.FontSize, ui.FontStyle, text, width).y ?? 0f);

    private void DrawContent(Rect rect)
    {
        float scale = ui.Scale;
        float width = Mathf.Max(1f, rect.width - 2f * Padding * scale);
        float x = rect.x + Padding * scale;
        float y = rect.y + Padding * scale;
        ui.Label(new Rect(x, y, width, HeaderHeight * scale), title, ui.Palette.Ink);
        y += HeaderHeight * scale;
        int current = (int)settings.TraceMode;
        var picker = new Rect(x, y, Mathf.Min(430f * scale, width), PickerHeight * scale);
        int next = level.Draw(picker, current, !standalone, scale);
        if (next != current)
            settings.TraceMode = (SaveLoadTraceMode)next;
        if (restartTooltip != null)
        {
            UiId target = level.GetItemId(next);
            for (int i = 0; i < level.Count; i++)
                if (ui.IsFocused(level.GetItemId(i)))
                {
                    target = ui.Focused;
                    break;
                }
            restartTooltip.Consider(picker, target);
        }
        y += (PickerHeight + Gap) * scale;
        ui.Label(new Rect(x, y, width, detailsHeight), details, ui.Palette.Ink, TextAnchor.UpperLeft, wrap: true);
        if (status != null)
            ui.Label(new Rect(x, y + detailsHeight + Gap * scale, width, statusHeight), status, ui.Palette.Muted,
                TextAnchor.UpperLeft, wrap: true);
    }

    public override void Dispose()
    {
        scroll.Dispose();
        for (int i = 0; i < level.Count; i++)
        {
            var id = level.GetItemId(i);
            ui.Release(id);
            if (ui.IsFocused(id))
                ui.Focus(default);
        }
    }

    private static string Text(string key) => ("NanasPerformance_" + key).Translate();
}
