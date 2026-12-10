using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NanasPerformance.Storage;

internal static class CompactStorageDisplay
{
    internal const int DefaultMinimumStacks = 24;
    internal static int MinimumStacks { get; set; } = DefaultMinimumStacks;

    private sealed class CellPreview
    {
        internal int Version;
        internal bool Initialized;
        internal int ItemCount;
        internal int ImageIndex = -1;
        internal int LabelIndex = -1;
        internal int? ImageId;
        internal string CountLabel;
    }

    private static readonly ConditionalWeakTable<List<Thing>, CellPreview> Previews = new();
    private static readonly Dictionary<ThingDef, bool> SupportedDefs = new();
    private static readonly (string Name, Type[] Arguments)[] CompDrawMethods =
    [
        (nameof(ThingComp.DontDrawParent), Type.EmptyTypes),
        (nameof(ThingComp.PostPrintOnto), [typeof(SectionLayer)]),
        (nameof(ThingComp.DrawGUIOverlay), Type.EmptyTypes)
    ];

    internal static bool ShouldPrint(Thing thing)
        => !TryGetPreview(thing, out var source, out var preview) || ReferenceEquals(thing, source[preview.ImageIndex]);

    internal static void DrawOverlay(Thing thing)
    {
        if (!TryGetPreview(thing, out var source, out var preview))
        {
            thing.DrawGUIOverlay();
            return;
        }

        if (preview.LabelIndex < 0 || !ReferenceEquals(thing, source[preview.LabelIndex])
            || Find.CameraDriver.CurrentZoom != CameraZoomRange.Closest)
            return;

        preview.CountLabel ??= "NanasPerformance_CompactStorageStackCount".Translate(preview.ItemCount).ToString();
        GenMapUI.DrawThingLabel(GenMapUI.LabelDrawPosFor(thing.Position), preview.CountLabel, GenMapUI.DefaultThingLabelColor);
    }

    private static bool TryGetPreview(Thing thing, out List<Thing> source, out CellPreview preview)
    {
        source = null;
        preview = null;
        if (thing.def.category != ThingCategory.Item || !thing.Spawned)
            return false;

        var map = thing.Map;
        var cell = thing.Position;
        if (!cell.InBounds(map))
            return false;

        source = map.thingGrid.ThingsListAtFast(cell);
        if (source.Count < MinimumStacks || cell.GetEdifice(map) is not Building_Storage shelf
            || shelf.GetType() != typeof(Building_Storage) || shelf.MaxItemsInCell < MinimumStacks
            || !ListVersionAccessor.TryGet(source, out int version))
            return false;

        preview = Previews.GetOrCreateValue(source);
        if (!preview.Initialized || preview.Version != version)
            Rebuild(source, preview, version);
        return preview.ImageIndex >= 0;
    }

    private static void Rebuild(List<Thing> source, CellPreview preview, int version)
    {
        preview.Version = version;
        preview.Initialized = true;
        preview.ImageIndex = -1;
        preview.LabelIndex = -1;

        int firstIndex = -1;
        int retainedIndex = -1;
        int firstLabelIndex = -1;
        int itemCount = 0;
        for (int i = 0; i < source.Count; i++)
        {
            var item = source[i];
            if (item.def.category != ThingCategory.Item)
                continue;
            if (!SupportsPreview(item.def) || item.GetType() != item.def.thingClass)
                return;

            itemCount++;
            if (firstIndex < 0 || item.thingIDNumber < source[firstIndex].thingIDNumber)
                firstIndex = i;
            if (item.thingIDNumber == preview.ImageId)
                retainedIndex = i;
            if (firstLabelIndex < 0 && item.def.drawGUIOverlay)
                firstLabelIndex = i;
        }

        if (itemCount < MinimumStacks)
        {
            preview.ImageId = null;
            return;
        }

        int imageIndex = retainedIndex >= 0 ? retainedIndex : firstIndex;
        if (preview.ItemCount != itemCount)
            preview.CountLabel = null;
        preview.ItemCount = itemCount;
        preview.ImageIndex = imageIndex;
        preview.ImageId = source[imageIndex].thingIDNumber;
        preview.LabelIndex = source[imageIndex].def.drawGUIOverlay ? imageIndex : firstLabelIndex;
    }

    private static bool SupportsPreview(ThingDef def)
    {
        if (SupportedDefs.TryGetValue(def, out bool supported))
            return supported;

        supported = (def.thingClass == typeof(Thing) || def.thingClass == typeof(ThingWithComps))
            && def.drawerType == DrawerType.MapMeshOnly && !def.dontPrint && !def.seeThroughFog
            && def.hideAtSnowOrSandDepth >= 1f && def.size.x == 1 && def.size.z == 1
            && def.graphicData?.graphicClass?.Assembly == typeof(Graphic).Assembly;
        if (supported && def.comps != null)
        {
            foreach (var comp in def.comps)
            {
                foreach (var (name, arguments) in CompDrawMethods)
                {
                    if (comp.compClass?.GetMethod(name, arguments)?.DeclaringType != typeof(ThingComp))
                    {
                        supported = false;
                        break;
                    }
                }
                if (!supported)
                    break;
            }
        }
        SupportedDefs[def] = supported;
        return supported;
    }
}

[HarmonyPatch(typeof(SectionLayer_ThingsGeneral), "TakePrintFrom", new[] { typeof(Thing) })]
internal static class Patch_SectionLayer_ThingsGeneral_TakePrintFrom
{
    private static bool Prefix(Thing t) => CompactStorageDisplay.ShouldPrint(t);
}

[HarmonyPatch(typeof(ThingOverlays), nameof(ThingOverlays.ThingOverlaysOnGUI))]
internal static class Patch_ThingOverlays_CompactStorage
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var original = AccessTools.DeclaredMethod(typeof(Thing), nameof(Thing.DrawGUIOverlay), Type.EmptyTypes);
        var replacement = AccessTools.DeclaredMethod(typeof(CompactStorageDisplay), nameof(CompactStorageDisplay.DrawOverlay), [typeof(Thing)]);
        var code = new List<CodeInstruction>(instructions);
        int index = -1;
        for (int i = 0; i < code.Count; ++i)
        {
            if (!code[i].Calls(original))
                continue;
            if (index >= 0)
                throw new InvalidOperationException("Multiple item overlay call sites.");
            index = i;
        }

        if (index < 0 || replacement == null)
            throw new InvalidOperationException("Could not resolve the item overlay call site.");
        code[index].opcode = OpCodes.Call;
        code[index].operand = replacement;
        return code;
    }
}
