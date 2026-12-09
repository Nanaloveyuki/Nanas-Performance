using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class MilianOverlayLookup
{
    internal const string PackageId = "Ancot.MilianModification";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string AssemblyName = "MilianModification";
    private const string TargetType = "MilianModification.CompModification";
    private const int WarningKey = 0x5B3928C3;
    private static readonly Guid AuditedMvid = new("24df83ad-eeee-44d9-adf5-4b0f0c96f49c");
    private static readonly MethodInfo Any = typeof(Enumerable).GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(method => method.Name == nameof(Enumerable.Any) && method.IsGenericMethodDefinition && method.GetParameters().Length == 2);
    private static readonly MethodInfo TryGetSpan = AccessTools.DeclaredMethod(typeof(Enumerable), "TryGetSpan");
    private static readonly MethodInfo AnyValues = AccessTools.DeclaredMethod(typeof(MilianOverlayLookup), nameof(AnyInstalledComponent));
    private static bool replacementApplied;

    private sealed record Lookup(int Index, Type[] Arguments, MethodInfo Original, MethodInfo Values);

    internal static bool HasPayload(ModContentPack modification) => modification.assemblies.loadedAssemblies
        .Any(assembly => assembly.GetName().Name == AssemblyName);

    internal static bool TryInstall(ModContentPack modification)
    {
        string payload = "loaded Milian Modification assemblies";
        try
        {
            var assemblies = modification.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == AssemblyName)
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique MilianModification assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var comp = assembly.GetType(TargetType);
            var target = comp?.Assembly == assembly ? AccessTools.DeclaredMethod(comp, nameof(ThingComp.PostDraw), Type.EmptyTypes) : null;
            if (target?.IsPublic != true || target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(void)
                || !Equals(target.GetBaseDefinition(), AccessTools.DeclaredMethod(typeof(ThingComp), nameof(ThingComp.PostDraw), Type.EmptyTypes)))
                return Skip(payload, "the attachment drawing method signature has changed");

            var lookup = FindLookup(target, PatchProcessor.GetOriginalInstructions(target));
            if (lookup == null)
                return Skip(payload, "the attachment lookup no longer matches the audited IL");
            if (HasPatches(target) || HasPatchedLookups(lookup))
                return Skip(payload, "another mod already patches attachment drawing or its collection lookup");

            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(MilianOverlayLookup), nameof(Transpile));
            replacementApplied = false;
            try
            {
                harmony.Patch(target, transpiler: new HarmonyMethod(transpiler) { priority = Priority.Last });
                if (!replacementApplied)
                    harmony.Unpatch(target, transpiler);
            }
            catch
            {
                if (Harmony.GetPatchInfo(target)?.Transpilers.Any(patch => patch.PatchMethod == transpiler) == true)
                    harmony.Unpatch(target, transpiler);
                throw;
            }

            if (replacementApplied)
                Log.Message($"[Nanas Performance] MM-01 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the Milian attachment lookup: {exception}");
        }
    }

    private static Lookup FindLookup(MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        if (target.Module.ModuleVersionId != AuditedMvid)
            return null;
        var comp = target.DeclaringType;
        var assembly = comp.Assembly;
        var slot = assembly.GetType("MilianModification.ComponentSlot");
        var def = assembly.GetType("MilianModification.MilianComponentDef");
        if (slot?.Assembly != assembly || !slot.IsEnum || def?.Assembly != assembly || !def.IsSubclassOf(typeof(ThingDef)))
            return null;

        Type[] arguments = [slot, def];
        var field = AccessTools.DeclaredField(comp, "componentSlotInstalled");
        var dictionary = typeof(Dictionary<,>).MakeGenericType(arguments);
        var values = dictionary.GetProperty(nameof(Dictionary<int, ThingDef>.Values)).GetMethod;
        var any = Any.MakeGenericMethod(def);
        var predicateType = typeof(Func<,>).MakeGenericType(def, typeof(bool));
        var constructor = predicateType.GetConstructor([typeof(object), typeof(IntPtr)]);
        var closure = comp.GetNestedType("<>c", BindingFlags.NonPublic);
        if (field?.FieldType != dictionary || field.IsStatic || closure == null)
            return null;

        var singleton = AccessTools.DeclaredField(closure, "<>9");
        var cache = AccessTools.DeclaredField(closure, "<>9__16_0");
        var predicate = AccessTools.DeclaredMethod(closure, "<PostDraw>b__16_0", [def]);
        if (singleton?.FieldType != closure || !singleton.IsStatic || cache?.FieldType != predicateType || !cache.IsStatic
            || predicate?.ReturnType != typeof(bool) || predicate.IsStatic || predicate.IsGenericMethod)
            return null;

        int match = -1;
        for (int i = 0; i < body.Count; i++)
        {
            if (!body[i].Calls(any))
                continue;
            if (match >= 0 || i < 12 || i + 1 >= body.Count || body[i].opcode != OpCodes.Call || body[i].labels.Count != 1
                || body[i - 12].opcode != OpCodes.Ldarg_0 || body[i - 11].opcode != OpCodes.Ldfld || !body[i - 11].LoadsField(field)
                || body[i - 10].opcode != OpCodes.Callvirt || !body[i - 10].Calls(values)
                || !IsInstruction(i - 9, OpCodes.Ldsfld, cache) || body[i - 8].opcode != OpCodes.Dup
                || body[i - 7].opcode != OpCodes.Brtrue_S || !Equals(body[i - 7].operand, body[i].labels[0])
                || body[i - 6].opcode != OpCodes.Pop || !IsInstruction(i - 5, OpCodes.Ldsfld, singleton)
                || !IsInstruction(i - 4, OpCodes.Ldftn, predicate) || !IsInstruction(i - 3, OpCodes.Newobj, constructor)
                || body[i - 2].opcode != OpCodes.Dup || !IsInstruction(i - 1, OpCodes.Stsfld, cache)
                || body[i + 1].opcode != OpCodes.Brfalse_S || (i > 12 && body[i - 13].opcode.OpCodeType == OpCodeType.Prefix))
                return null;
            for (int j = i - 12; j <= i + 1; j++)
                if (body[j].blocks.Count != 0 || (j != i && body[j].labels.Count != 0))
                    return null;
            match = i;
        }
        return match < 0 ? null : new Lookup(match, arguments, any, values);

        bool IsInstruction(int index, OpCode opcode, object operand)
            => body[index].opcode == opcode && Equals(body[index].operand, operand);
    }

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedLookups(Lookup lookup)
    {
        var collection = lookup.Values.ReturnType;
        var source = typeof(IEnumerable<>).MakeGenericType(lookup.Arguments[1]);
        var getEnumerator = collection.GetMethod(nameof(Dictionary<int, ThingDef>.ValueCollection.GetEnumerator), Type.EmptyTypes);
        var enumerator = getEnumerator.ReturnType;
        MethodBase[] lookups =
        [
            lookup.Original, lookup.Values, collection.GetProperty(nameof(Dictionary<int, ThingDef>.ValueCollection.Count)).GetMethod,
            collection.GetInterfaceMap(source).TargetMethods.Single(), getEnumerator,
            enumerator.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, [lookup.Values.DeclaringType]),
            enumerator.GetMethod(nameof(Dictionary<int, ThingDef>.ValueCollection.Enumerator.MoveNext), Type.EmptyTypes),
            enumerator.GetProperty(nameof(Dictionary<int, ThingDef>.ValueCollection.Enumerator.Current)).GetMethod,
            enumerator.GetMethod(nameof(IDisposable.Dispose), Type.EmptyTypes),
        ];
        return (TryGetSpan != null && HasPatchedDefinition(TryGetSpan.MakeGenericMethod(lookup.Arguments[1])))
            || lookups.Any(method => method == null || HasPatchedDefinition(method));
    }

    private static bool HasPatchedDefinition(MethodBase method)
        => HasPatches(method) || HasPatches(method.Module.ResolveMethod(method.MetadataToken));

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var lookup = FindLookup(__originalMethod, body);
        replacementApplied = false;
        if (lookup == null || HasPatchedLookups(lookup))
        {
            Skip(__originalMethod.DeclaringType.FullName, "the attachment lookup is no longer compatible");
            return body;
        }
        body[lookup.Index].operand = AnyValues.MakeGenericMethod(lookup.Arguments);
        replacementApplied = true;
        return body;
    }

    private static bool AnyInstalledComponent<TSlot, TDef>(Dictionary<TSlot, TDef>.ValueCollection values, Func<TDef, bool> predicate)
    {
        // The original empty enumerator skips all the free slots in a previously used dictionary.
        if (values == null || predicate == null || values.Count == 0)
            return values.Any(predicate);
        foreach (TDef def in values)
            if (predicate(def))
                return true;
        return false;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] MM-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
