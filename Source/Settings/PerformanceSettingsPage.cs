using System;
using System.Collections.Generic;
using System.Linq;
using IrisMenus;
using IrisMenus.UI;
using NanasPerformance.Storage;
using UnityEngine;
using UnityStubs.Gui;
using Verse;

namespace NanasPerformance;

internal sealed class PerformanceSettingsPage : MenuNativePage
{
    private const float ScrollGutter = 20f;
    private const float Padding = 12f;
    private const float FocusMargin = 12f;
    private readonly UiContext ui;
    private readonly UiScrollView scroll;
    private readonly Row hoverHint;
    private readonly RestartTooltip restartTooltip;
    private readonly Section[] sections;
    private readonly MenuChapter[] chapters;
    private readonly Action<Rect> drawContent;

    internal PerformanceSettingsPage(UiContext ui, PerformanceSettings settings,
        bool wolfeinLoaded, bool wolfeinPatchUnavailable, bool miliraLoaded, bool miliraPatchUnavailable,
        bool sarielLoaded, bool sarielShieldPatchUnavailable,
        bool kiiroAnimationLoaded, bool kiiroAnimationPatchUnavailable, bool kiiroGumLoaded, bool kiiroGumJobPatchUnavailable, bool harLoaded,
        bool harAddonPatchUnavailable, bool harAddonVisibilityPatchUnavailable, bool harRacePatchUnavailable,
        bool harConditionalAddonLoaded, bool harConditionalAddonPatchUnavailable,
        bool facialAnimationLoaded, bool facialFramePatchUnavailable, bool facialThoughtMatchPatchUnavailable, bool facialAnimationInitPatchUnavailable,
        bool ancotHarLoaded, bool ancotAddonRegenerationPatchUnavailable,
        bool toddlersCarriedTickLoaded, bool toddlersCarriedTickPatchUnavailable,
        bool legacyStorageLoaded, CoreStorageStatus storage, bool outerrealmLoaded, bool outerrealmUnavailable)
    {
        this.ui = ui;
        restartTooltip = new RestartTooltip(ui);
        hoverHint = Notice("HoverForDetails");
        var groups = new List<Section>();
        if (wolfeinLoaded)
            groups.Add(new("wolfein", "WolfeinRace", Toggle("WolfeinCorpseFaceLookup", () => ref settings.WolfeinCorpseFaceLookup, wolfeinPatchUnavailable)));
        if (miliraLoaded)
            groups.Add(new("milira", "MiliraRace", Toggle("MiliraWingLookup", () => ref settings.MiliraWingLookup, miliraPatchUnavailable)));
        if (sarielLoaded)
            groups.Add(new("milira-imperium", "MiliraImperium", Toggle("SarielShieldLookup", () => ref settings.SarielShieldLookup, sarielShieldPatchUnavailable)));
        if (kiiroAnimationLoaded)
            groups.Add(new("kiiro-animation", "KiiroEarTailAnimation", Toggle("KiiroCycleLookup", () => ref settings.KiiroCycleLookup, kiiroAnimationPatchUnavailable)));
        if (kiiroGumLoaded)
            groups.Add(new("kiiro-gum", "KiiroSchizonepetaGum", Toggle("KiiroGumJobLookup", () => ref settings.KiiroGumJobLookup, kiiroGumJobPatchUnavailable)));
        if (harLoaded)
        {
            var har = new List<Row>
            {
                Toggle("HarAddonOffsetLookup", () => ref settings.HarAddonOffsetLookup, harAddonPatchUnavailable),
                Toggle("HarAddonVisibilityLookup", () => ref settings.HarAddonVisibilityLookup, harAddonVisibilityPatchUnavailable),
                Toggle("HarRaceLookup", () => ref settings.HarRaceLookup, harRacePatchUnavailable)
            };
            if (harConditionalAddonLoaded)
                har.Add(Toggle("HarConditionalAddonLookup", () => ref settings.HarConditionalAddonLookup, harConditionalAddonPatchUnavailable));
            groups.Add(new("humanoid-alien-races", "HumanoidAlienRaces", har.ToArray()));
        }
        if (facialAnimationLoaded)
        {
            groups.Add(new("facial-animation", "FacialAnimation",
                Toggle("FacialFrameLookup", () => ref settings.FacialFrameLookup, facialFramePatchUnavailable),
                Toggle("FacialThoughtMatchLookup", () => ref settings.FacialThoughtMatchLookup, facialThoughtMatchPatchUnavailable),
                Toggle("FacialAnimationInitLookup", () => ref settings.FacialAnimationInitLookup, facialAnimationInitPatchUnavailable)));
        }
        if (ancotHarLoaded)
            groups.Add(new("ancot", "AncotLibrary", Toggle("AncotAddonRegenerationLookup", () => ref settings.AncotAddonRegenerationLookup, ancotAddonRegenerationPatchUnavailable)));
        if (toddlersCarriedTickLoaded)
            groups.Add(new("toddlers", "ToddlersAddon", Toggle("ToddlersCarriedTickGate", () => ref settings.ToddlersCarriedTickGate, toddlersCarriedTickPatchUnavailable)));

        var storageRows = new List<Row>();
        if (legacyStorageLoaded)
        {
            storageRows.Add(Notice("LegacyStorageActive"));
        }
        else
        {
            storageRows.Add(Toggle("DenseStorageDraw", () => ref settings.DenseStorageDraw, storage.DenseUnavailable));
            storageRows.Add(Toggle("StorageScan", () => ref settings.StorageSinglePass, storage.ScanUnavailable));
            storageRows.Add(Slider("DenseStorageMinimumItems", 6, 64, 1, () => settings.DenseStorageMinimumItems,
                value => settings.DenseStorageMinimumItems = (int)value));
        }
        storageRows.Add(Toggle("CompactStorageDraw", () => ref settings.CompactStorageDraw, storage.CompactUnavailable));
        storageRows.Add(Slider("CompactStorageMinimumStacks", 2, 64, 1, () => settings.CompactStorageMinimumStacks,
            value => settings.CompactStorageMinimumStacks = (int)value));
        if (!legacyStorageLoaded)
        {
            storageRows.Add(Toggle("StorageMerge", () => ref settings.StorageMergeCandidates, storage.MergeUnavailable));
            storageRows.Add(Toggle("GlobalThingMembership", () => ref settings.GlobalThingMembership, storage.IndexUnavailable));
        }
        groups.Add(new("storage", "CoreStorage", storageRows.ToArray()));

        if (!legacyStorageLoaded && outerrealmLoaded)
        {
            groups.Add(new("outerrealm", "Outerrealm",
                Toggle("OuterrealmThrottle", () => ref settings.OuterrealmLeaseThrottle, outerrealmUnavailable),
                Slider("OuterrealmReturnsPerTick", 1, 64, 1, () => settings.OuterrealmReturnsPerTick,
                    value => settings.OuterrealmReturnsPerTick = (int)value),
                Slider("OuterrealmMillisecondsPerTick", 0.05f, 5f, 0.05f, () => settings.OuterrealmMillisecondsPerTick,
                    value => settings.OuterrealmMillisecondsPerTick = value, "0.00")));
        }

        sections = groups.ToArray();
        chapters = sections.Select(section => section.Chapter).ToArray();
        scroll = new UiScrollView(ui, sections.Length);
        drawContent = DrawContent;
    }

    public override IReadOnlyList<MenuChapter> Chapters => chapters;

    public override string ActiveChapterId
    {
        get
        {
            Rect visible = scroll.VisibleRect;
            int highlighted = scroll.HighlightedAnchor;
            if (highlighted >= 0 && sections[highlighted].Top >= visible.yMin - 1f
                && sections[highlighted].Top < visible.yMax)
                return chapters[highlighted].Id;

            float probe = visible.yMin + FocusMargin * ui.Scale + 1f;
            if (visible.height > 0f && sections[^1].Bottom > visible.height && visible.yMax >= sections[^1].Bottom - 1f)
                return chapters[^1].Id;

            for (int i = sections.Length - 1; i > 0; i--)
                if (sections[i].Top <= probe)
                    return chapters[i].Id;

            return chapters[0].Id;
        }
    }

    public override void Focus(string anchor)
    {
        for (int i = 0; i < chapters.Length; i++)
            if (chapters[i].Id == anchor)
            {
                scroll.FocusAnchor(i, FocusMargin * ui.Scale);
                return;
            }
    }

    public override void Draw(Rect rect)
    {
        restartTooltip.BeginPass(rect);
        float width = Mathf.Max(1f, rect.width - ScrollGutter - 2f * Padding * ui.Scale);
        hoverHint.Height = hoverHint.Measure(width);
        float top = hoverHint.Height;
        foreach (var section in sections)
        {
            section.Top = top;
            top += 28f * ui.Scale;
            foreach (var row in section.Rows)
            {
                row.Height = row.Measure(width);
                top += row.Height;
            }
            section.Bottom = top;
        }
        // The host's edit toast says changes apply immediately, but these settings are read at startup.
        bool changed = GUI.changed;
        try { scroll.Draw(rect, top, drawContent); }
        finally { GUI.changed = changed; }
    }

    public override void DrawOverlay(Rect bounds) => restartTooltip.Draw(bounds);

    private void DrawContent(Rect rect)
    {
        float scale = ui.Scale;
        float inset = Padding * scale;
        float width = Mathf.Max(1f, rect.width - 2f * inset);
        float x = rect.x + inset;
        hoverHint.Draw(new Rect(x, rect.y, width, hoverHint.Height));
        for (int i = 0; i < sections.Length; i++)
        {
            var section = sections[i];
            float y = rect.y + section.Top;
            var heading = new Rect(x, y, width, 28f * scale);
            scroll.Anchor(i, heading);
            ui.Label(heading, section.Chapter.Title(), ui.Palette.Muted);
            y += heading.height;
            foreach (var row in section.Rows)
            {
                row.Draw(new Rect(x, y, width, row.Height));
                y += row.Height;
            }
        }
    }

    public override void Dispose()
    {
        scroll.Dispose();
        foreach (var section in sections)
            foreach (var row in section.Rows)
                row.Release?.Invoke();
    }

    private Row Toggle(string key, GetSwitchValue value, bool unavailable)
    {
        var toggle = new UiSwitch(ui);
        string label = Text(key);
        string details = Text(key + "Details");
        string status = unavailable ? Text("PatchUnavailable") : null;
        float statusHeight = 0f;
        return new Row(width =>
        {
            statusHeight = status == null ? 0f : MeasureText(status, width);
            return 44f * ui.Scale + statusHeight;
        }, rect =>
        {
            float scale = ui.Scale;
            var control = new Rect(rect.x, rect.y, rect.width, 40f * scale);
            ref bool enabled = ref value();
            enabled = toggle.Draw(control, enabled, label, scale: scale);
            if (scroll.VisibleRect.Overlaps(control))
                restartTooltip.Consider(control, toggle.Id, details);
            if (status != null)
                ui.Label(new Rect(rect.x, control.yMax, rect.width, statusHeight), status, ui.Palette.Muted,
                    TextAnchor.UpperLeft, wrap: true);
        }, () => Release(toggle.Id));
    }

    private Row Slider(string key, float minimum, float maximum, float step,
        Func<float> getValue, Action<float> setValue, string format = "0")
    {
        var slider = new UiSlider(ui, minimum, maximum, step);
        return new Row(_ => 58f * ui.Scale, rect =>
        {
            float scale = ui.Scale;
            float value = getValue();
            ui.Label(new Rect(rect.x, rect.y + 4f * scale, rect.width, 22f * scale),
                ("NanasPerformance_" + key).Translate(value.ToString(format)), ui.Palette.Ink);
            float next = slider.Draw(new Rect(rect.x, rect.y + 26f * scale, rect.width, 26f * scale), value, scale: scale);
            if (next != value)
                setValue(next);
            if (scroll.VisibleRect.Overlaps(rect))
                restartTooltip.Consider(rect, slider.Id);
        }, () => Release(slider.Id));
    }

    private Row Notice(string key)
    {
        string label = Text(key);
        return new Row(width => MeasureText(label, width) + 16f * ui.Scale, rect =>
            ui.Label(new Rect(rect.x, rect.y + 8f * ui.Scale, rect.width, rect.height - 16f * ui.Scale),
                label, ui.Palette.Muted, TextAnchor.UpperLeft, wrap: true));
    }

    private float MeasureText(string text, float width)
        => Mathf.Max(24f * ui.Scale, GuiBackend.Current?.MeasureText(1, ui.FontSize, ui.FontStyle, text, width).y ?? 0f);

    private void Release(UiId id)
    {
        ui.Release(id);
        if (ui.IsFocused(id))
            ui.Focus(default);
    }

    private static string Text(string key) => ("NanasPerformance_" + key).Translate();

    private delegate ref bool GetSwitchValue();

    private sealed class Row(Func<float, float> measure, Action<Rect> draw, Action release = null)
    {
        internal readonly Func<float, float> Measure = measure;
        internal readonly Action<Rect> Draw = draw;
        internal readonly Action Release = release;
        internal float Height;
    }

    private sealed class Section(string id, string title, params Row[] rows)
    {
        internal readonly MenuChapter Chapter = new(id, () => Text(title));
        internal readonly Row[] Rows = rows;
        internal float Top;
        internal float Bottom;
    }
}
