using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class WolfeinCorpseFaceLookup
{
    internal const string PackageId = "MelonDove.WolfeinRace";
    private const string TargetType = "Wolfein.MapComponent_SupplyStationMedic";
    private const string TargetMethod = "RefreshCorpseFaces";
    private const int WarningKey = 0x5B3928B7;
    private static readonly MethodInfo AllThings = AccessTools.PropertyGetter(typeof(ListerThings), nameof(ListerThings.AllThings));
    private static readonly MethodInfo ThingsInGroup = AccessTools.DeclaredMethod(typeof(ListerThings), nameof(ListerThings.ThingsInGroup), [typeof(ThingRequestGroup)]);
    private static bool replacementApplied;

    internal static bool TryInstall(ModContentPack wolfein)
    {
        try
        {
            var types = wolfein.assemblies.loadedAssemblies.Select(assembly => assembly.GetType(TargetType))
                .OfType<Type>().Distinct().ToArray();
            if (types.Length != 1 || !types[0].IsSubclassOf(typeof(MapComponent)))
                return Skip("could not resolve a unique supply station component in the loaded Wolfein assemblies");

            var target = types[0].GetMethod(TargetMethod, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null);
            if (target == null || !target.IsPrivate || target.ReturnType != typeof(int) || target.ContainsGenericParameters
                || AllThings == null || AllThings.ReturnType != typeof(List<Thing>)
                || ThingsInGroup == null || ThingsInGroup.IsStatic || ThingsInGroup.ReturnType != AllThings.ReturnType)
                return Skip("the corpse face method or lister signature has changed");

            if (FindLookup(PatchProcessor.GetOriginalInstructions(target)) < 0)
                return Skip("expected one replaceable AllThings call in the original corpse face method");

            var transpiler = AccessTools.DeclaredMethod(typeof(WolfeinCorpseFaceLookup), nameof(Transpile));
            var harmony = new Harmony("Nanaloveyuki.NanasPerformance");
            replacementApplied = false;
            harmony.Patch(target, transpiler: new HarmonyMethod(transpiler) { priority = Priority.Last });
            if (!replacementApplied)
                harmony.Unpatch(target, transpiler);
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip($"could not patch the corpse face method: {exception}");
        }
    }

    private static int FindLookup(IReadOnlyList<CodeInstruction> instructions)
    {
        int match = -1;
        for (int i = 0; i < instructions.Count; i++)
        {
            var instruction = instructions[i];
            if (!instruction.Calls(AllThings))
                continue;
            if (match >= 0 || instruction.opcode != OpCodes.Callvirt || instruction.blocks.Count != 0
                || (i > 0 && instructions[i - 1].opcode.OpCodeType == OpCodeType.Prefix))
                return -1;
            match = i;
        }
        return match;
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions)
    {
        var body = instructions.ToList();
        int index = FindLookup(body);
        replacementApplied = index >= 0;
        if (!replacementApplied)
        {
            Skip("the patched corpse face method no longer contains exactly one replaceable AllThings call");
            return body;
        }

        var lookup = body[index];
        var corpseGroup = new CodeInstruction(OpCodes.Ldc_I4, (int)ThingRequestGroup.Corpse);
        corpseGroup.labels.AddRange(lookup.labels);
        lookup.labels.Clear();
        lookup.operand = ThingsInGroup;
        body.Insert(index, corpseGroup);
        return body;
    }

    private static bool Skip(string reason)
    {
        Log.WarningOnce($"[Nanas Performance] WF-01 not applied: {reason}.", WarningKey);
        return false;
    }
}
