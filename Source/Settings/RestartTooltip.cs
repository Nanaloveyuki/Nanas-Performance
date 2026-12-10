using IrisMenus.UI;
using UnityEngine;
using UnityStubs.Gui;
using Verse;

namespace NanasPerformance;

internal sealed class RestartTooltip(UiContext ui)
{
    private readonly string heading = "[!] " + "NanasPerformance_RestartRequired".Translate();
    private Target candidate;
    private Target active;
    private Rect workspace;
    private double hoveredAt;
    private bool dismissed;

    internal void BeginPass(Rect rect)
    {
        candidate = default;
        workspace = new Rect(rect.position + GroupOrigin(), rect.size);
    }

    internal void Consider(Rect rect, UiId id, string details = "")
    {
        if (id == default || !ui.IsRectVisible(rect) || candidate.Pointer)
            return;

        bool pointer = ui.Hit(rect);
        bool keyboard = ui.IsKeyboardInputAllowed && ui.FocusVisible && ui.IsFocused(id);
        if (pointer || keyboard)
            candidate = new Target(id, new Rect(rect.position + GroupOrigin(), rect.size), details, pointer);
    }

    internal void Draw(Rect bounds)
    {
        if (candidate.Id != active.Id || candidate.Anchor != active.Anchor || candidate.Pointer != active.Pointer)
        {
            hoveredAt = ui.Time;
            dismissed = false;
        }
        active = candidate;
        var input = ui.Event;
        if (input != null && (input.rawType == EventType.MouseDown || input.rawType == EventType.ScrollWheel ||
                             input.rawType == EventType.KeyDown && input.keyCode == KeyCode.Escape))
        {
            hoveredAt = ui.Time;
            dismissed = input.rawType != EventType.ScrollWheel;
        }
        if (!ui.IsRepaint || !ui.IsInputAllowed || active.Id == default || dismissed ||
            (active.Pointer && ui.Time - hoveredAt < 0.3))
            return;

        Vector2 origin = GroupOrigin();
        var page = new Rect(workspace.position - origin, workspace.size);
        bounds = Rect.MinMaxRect(Mathf.Max(bounds.xMin, page.xMin), Mathf.Max(bounds.yMin, page.yMin),
            Mathf.Min(bounds.xMax, page.xMax), Mathf.Min(bounds.yMax, page.yMax));
        if (bounds.width <= 0f || bounds.height <= 0f)
            return;

        string details = active.Details;
        float scale = ui.Scale;
        float width = Mathf.Min(420f * scale, bounds.width);
        float textWidth = Mathf.Max(1f, width - 20f * scale);
        float headingHeight = Measure(heading, textWidth);
        float detailsHeight = details.Length == 0 ? 0f : Measure(details, textWidth);
        float gap = detailsHeight > 0f ? 8f * scale : 0f;
        float height = Mathf.Min(headingHeight + detailsHeight + gap + 16f * scale, bounds.height);
        var local = new Rect(active.Anchor.position - origin, active.Anchor.size);
        float x = Mathf.Clamp(local.center.x - width / 2f, bounds.xMin, bounds.xMax - width);
        float y = local.yMin - height - 8f * scale;
        if (y < bounds.yMin)
            y = local.yMax + 8f * scale;

        var panel = new Rect(x, Mathf.Clamp(y, bounds.yMin, bounds.yMax - height), width, height);
        var palette = ui.Palette;
        ui.Fill(panel, palette.MenuSurface);
        ui.Border(panel, palette.MenuLine);
        using (ui.Clip(panel))
        {
            float textX = 10f * scale;
            float textY = 8f * scale;
            ui.Label(new Rect(textX, textY, textWidth, headingHeight), heading, palette.MenuDanger, TextAnchor.UpperLeft, wrap: true);
            if (detailsHeight > 0f)
                ui.Label(new Rect(textX, textY + headingHeight + gap, textWidth, detailsHeight),
                    details, palette.MenuInk, TextAnchor.UpperLeft, wrap: true);
        }
    }

    private float Measure(string text, float width)
        => Mathf.Max(ui.FontSize, GuiBackend.Current?.MeasureText(1, ui.FontSize, ui.FontStyle, text, width).y ?? 0f);

    private static Vector2 GroupOrigin()
    {
        var backend = GuiBackend.Current;
        if (backend == null || backend.GroupCount == 0)
            return Vector2.zero;
        backend.GetGroup(backend.GroupCount - 1, out _, out Vector2 origin);
        return origin;
    }

    private readonly record struct Target(UiId Id, Rect Anchor, string Details, bool Pointer);
}
