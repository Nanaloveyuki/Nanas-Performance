using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NanasPerformance;

internal static class HarAddonOffsetLookup
{
    internal const string PackageId = "erdelf.HumanoidAlienRaces";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string TargetType = "AlienRace.AlienPartGenerator+RotationOffset";
    private const int WarningKey = 0x5B3928BA;
    private static readonly ConstructorInfo ObjectConstructor = typeof(object).GetConstructor(Type.EmptyTypes);
    private static bool replacementApplied;

    internal static bool TryInstall(ModContentPack har)
    {
        string payload = "loaded HAR assemblies";
        try
        {
            var assemblies = har.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == "AlienRace")
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique AlienRace assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            var rotation = assembly.GetType(TargetType);
            var target = rotation?.Assembly == assembly
                ? AccessTools.DeclaredMethod(rotation, "GetOffset", [typeof(bool), typeof(BodyTypeDef), typeof(HeadTypeDef)])
                : null;
            if (target == null || !target.IsPublic || target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(Vector3))
                return Skip(payload, "the addon offset signature has changed");

            var lookups = FindLookups(target, PatchProcessor.GetOriginalInstructions(target));
            if (lookups == null)
                return Skip(payload, "the addon offset lookups no longer match the audited IL");
            if (HasPatches(target) || HasPatchedDependencies(lookups))
                return Skip(payload, "another mod already patches the addon offset method or a lookup it uses");

            BindReader(lookups.Body.EntryKey);
            BindReader(lookups.Head.EntryKey);
            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(HarAddonOffsetLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] HA-01 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the addon offset lookup: {exception}");
        }
    }

    private sealed record Lookup(int Start, FieldInfo EntryKey, MethodInfo Predicate, MethodInfo Original, MethodInfo Fast);
    private sealed record Lookups(ConstructorInfo Capture, Lookup Body, Lookup Head);

    private static Lookups FindLookups(MethodBase target, IReadOnlyList<CodeInstruction> instructions)
    {
        var rotation = target.DeclaringType;
        var capture = target.GetMethodBody()?.LocalVariables.FirstOrDefault()?.LocalType;
        if (capture?.DeclaringType != rotation || capture.Name != "<>c__DisplayClass0_0" || capture.BaseType != typeof(object)
            || capture.TypeInitializer != null || AccessTools.DeclaredMethod(capture, "Finalize", Type.EmptyTypes) != null)
            return null;

        var constructor = capture.GetConstructor(Type.EmptyTypes);
        var bodyKey = AccessTools.DeclaredField(capture, "bodyType");
        var headKey = AccessTools.DeclaredField(capture, "headType");
        if (constructor == null || bodyKey?.FieldType != typeof(BodyTypeDef) || headKey?.FieldType != typeof(HeadTypeDef))
            return null;
        var construct = PatchProcessor.GetOriginalInstructions(constructor);
        if (construct.Count != 3 || !MatchesAt(construct, 0, false,
                (OpCodes.Ldarg_0, null), (OpCodes.Call, ObjectConstructor), (OpCodes.Ret, null))
            || !MatchesAt(instructions, 0, false, (OpCodes.Newobj, constructor), (OpCodes.Stloc_0, null),
                (OpCodes.Ldloc_0, null), (OpCodes.Ldarg_2, null), (OpCodes.Stfld, bodyKey),
                (OpCodes.Ldloc_0, null), (OpCodes.Ldarg_3, null), (OpCodes.Stfld, headKey)))
            return null;

        var body = FindLookup(instructions, capture, bodyKey, "BodyTypeOffset", "<GetOffset>b__0");
        var head = FindLookup(instructions, capture, headKey, "HeadTypeOffsets", "<GetOffset>b__1");
        if (body == null || head == null || body.Start >= head.Start
            || body.Original.GetGenericMethodDefinition() != head.Original.GetGenericMethodDefinition()
            || !MatchesVanillaLookup(body.Original))
            return null;

        for (int i = 8; i < instructions.Count; i++)
        {
            var instruction = instructions[i];
            if (instruction.blocks.Count != 0 || instruction.opcode == OpCodes.Starg || instruction.opcode == OpCodes.Starg_S
                || instruction.opcode == OpCodes.Ldarga || instruction.opcode == OpCodes.Ldarga_S)
                return null;
            if (i != body.Start && i != head.Start && (instruction.IsLdloc() || instruction.IsStloc())
                && instruction.LocalIndex() == 0)
                return null;
        }

        return new Lookups(constructor, body, head);
    }

    private static Lookup FindLookup(IReadOnlyList<CodeInstruction> instructions, Type capture, FieldInfo capturedKey,
        string entryTypeName, string predicateName)
    {
        var row = capture.DeclaringType.DeclaringType.GetNestedType(entryTypeName, BindingFlags.Public);
        if (row?.IsVisible != true || !row.IsClass)
            return null;
        var entryKey = AccessTools.DeclaredField(row, capturedKey.Name);
        var predicate = AccessTools.DeclaredMethod(capture, predicateName, [row]);
        if (entryKey?.FieldType != capturedKey.FieldType || !entryKey.IsPublic || entryKey.IsStatic
            || predicate == null || predicate.IsStatic || predicate.ReturnType != typeof(bool))
            return null;

        var comparison = PatchProcessor.GetOriginalInstructions(predicate);
        if (comparison.Count != 6 || !MatchesAt(comparison, 0, false,
            (OpCodes.Ldarg_1, null), (OpCodes.Ldfld, entryKey), (OpCodes.Ldarg_0, null), (OpCodes.Ldfld, capturedKey),
            (OpCodes.Ceq, null), (OpCodes.Ret, null)))
            return null;

        var predicateType = typeof(Predicate<>).MakeGenericType(row);
        var predicateConstructor = predicateType.GetConstructor([typeof(object), typeof(IntPtr)]);
        var list = typeof(List<>).MakeGenericType(row);
        Lookup match = null;
        for (int i = 8; i + 3 < instructions.Count; i++)
        {
            if (instructions[i + 1].opcode != OpCodes.Ldftn || !Equals(instructions[i + 1].operand, predicate))
                continue;
            if (match != null || instructions[i - 1].opcode.OpCodeType == OpCodeType.Prefix
                || instructions[i + 3].operand is not MethodInfo original || original.DeclaringType != typeof(GenCollection)
                || original.Name != nameof(GenCollection.FirstOrDefault) || !original.IsStatic || !original.IsGenericMethod
                || original.ReturnType != row || !original.GetGenericArguments().SequenceEqual([row])
                || !original.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual([list, predicateType])
                || !MatchesAt(instructions, i, true, (OpCodes.Ldloc_0, null), (OpCodes.Ldftn, predicate),
                    (OpCodes.Newobj, predicateConstructor), (OpCodes.Call, original)))
                return null;

            var fast = AccessTools.DeclaredMethod(typeof(HarAddonOffsetLookup), nameof(FindFirst))
                .MakeGenericMethod(row, entryKey.FieldType);
            match = new Lookup(i, entryKey, predicate, original, fast);
        }
        return match;
    }

    private static bool MatchesAt(IReadOnlyList<CodeInstruction> instructions, int start, bool allowFirstLabel,
        params (OpCode OpCode, object Operand)[] expected)
    {
        if (instructions.Count - start < expected.Length)
            return false;
        for (int i = 0; i < expected.Length; i++)
        {
            var instruction = instructions[start + i];
            if (instruction.opcode != expected[i].OpCode || !Equals(instruction.operand, expected[i].Operand)
                || instruction.blocks.Count != 0 || (!(i == 0 && allowFirstLabel) && instruction.labels.Count != 0))
                return false;
        }
        return true;
    }

    private static bool MatchesVanillaLookup(MethodInfo original)
    {
        // The replacement relies on List<T>'s enumerator and the first successful test returning immediately.
        var code = PatchProcessor.GetOriginalInstructions(original);
        OpCode[] expected =
        [
            OpCodes.Ldarg_0, OpCodes.Callvirt, OpCodes.Stloc_0, OpCodes.Br_S, OpCodes.Ldloca_S, OpCodes.Call,
            OpCodes.Stloc_1, OpCodes.Ldarg_1, OpCodes.Ldloc_1, OpCodes.Callvirt, OpCodes.Brfalse_S, OpCodes.Ldloc_1,
            OpCodes.Stloc_2, OpCodes.Leave_S, OpCodes.Ldloca_S, OpCodes.Call, OpCodes.Brtrue_S, OpCodes.Leave_S,
            OpCodes.Ldloca_S, OpCodes.Constrained, OpCodes.Callvirt, OpCodes.Endfinally, OpCodes.Ldloca_S,
            OpCodes.Initobj, OpCodes.Ldloc_3, OpCodes.Ret, OpCodes.Ldloc_2, OpCodes.Ret,
        ];
        if (!code.Select(instruction => instruction.opcode).SequenceEqual(expected))
            return false;

        var parameters = original.GetParameters();
        var getEnumerator = parameters[0].ParameterType.GetMethod(nameof(List<object>.GetEnumerator), Type.EmptyTypes);
        var enumerator = getEnumerator.ReturnType;
        return code[1].Calls(getEnumerator) && code[5].Calls(enumerator.GetProperty("Current").GetMethod)
            && code[9].Calls(parameters[1].ParameterType.GetMethod("Invoke"))
            && code[15].Calls(enumerator.GetMethod("MoveNext", Type.EmptyTypes))
            && Equals(code[19].operand, enumerator) && code[20].Calls(typeof(IDisposable).GetMethod(nameof(IDisposable.Dispose)))
            && Equals(code[23].operand, original.ReturnType)
            && code[4].LocalIndex() == 0 && code[14].LocalIndex() == 0 && code[18].LocalIndex() == 0 && code[22].LocalIndex() == 3
            && BranchesTo(3, 14) && BranchesTo(10, 14) && BranchesTo(13, 26) && BranchesTo(16, 4) && BranchesTo(17, 22)
            && code.Sum(instruction => instruction.blocks.Count) == 3
            && code[3].blocks.SingleOrDefault()?.blockType == ExceptionBlockType.BeginExceptionBlock
            && code[18].blocks.SingleOrDefault()?.blockType == ExceptionBlockType.BeginFinallyBlock
            && code[21].blocks.SingleOrDefault()?.blockType == ExceptionBlockType.EndExceptionBlock;

        bool BranchesTo(int from, int to) => code[from].operand is Label label && code[to].labels.Contains(label);
    }

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedDependencies(Lookups lookups) => HasPatches(lookups.Capture) || HasPatches(ObjectConstructor)
        || HasPatchedLookup(lookups.Body) || HasPatchedLookup(lookups.Head);

    private static bool HasPatchedLookup(Lookup lookup) => HasPatches(lookup.Predicate)
        || HasPatches(lookup.Original) || HasPatches(lookup.Original.GetGenericMethodDefinition());

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var lookups = FindLookups(__originalMethod, body);
        replacementApplied = lookups != null && !HasPatchedDependencies(lookups);
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the addon offset lookups are no longer compatible");
            return body;
        }

        // Keep HAR's list selection, null fallback, and Vector math in place.
        for (int i = 0; i < 8; i++)
            Replace(body[i], OpCodes.Nop);
        RewriteLookup(body, lookups.Body, OpCodes.Ldarg_2);
        RewriteLookup(body, lookups.Head, OpCodes.Ldarg_3);
        return body;
    }

    private static void RewriteLookup(IReadOnlyList<CodeInstruction> body, Lookup lookup, OpCode loadKey)
    {
        Replace(body[lookup.Start], loadKey);
        Replace(body[lookup.Start + 1], OpCodes.Nop);
        Replace(body[lookup.Start + 2], OpCodes.Nop);
        Replace(body[lookup.Start + 3], OpCodes.Call, lookup.Fast);
    }

    private static void Replace(CodeInstruction instruction, OpCode opcode, object operand = null)
    {
        instruction.opcode = opcode;
        instruction.operand = operand;
    }

    private static void BindReader(FieldInfo field) => AccessTools.DeclaredMethod(typeof(HarAddonOffsetLookup), nameof(BindTypedReader))
        .MakeGenericMethod(field.DeclaringType, field.FieldType).Invoke(null, [field]);

    private static void BindTypedReader<TEntry, TKey>(FieldInfo field) where TEntry : class where TKey : class
    {
        var method = new DynamicMethod("ReadHarAddonOffsetKey", typeof(TKey), [typeof(TEntry)], typeof(HarAddonOffsetLookup));
        var il = method.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldfld, field);
        il.Emit(OpCodes.Ret);
        EntryKeyReader<TEntry, TKey>.Read = method.CreateDelegate<Func<TEntry, TKey>>();
    }

    private static class EntryKeyReader<TEntry, TKey> where TEntry : class where TKey : class
    {
        internal static Func<TEntry, TKey> Read;
    }

    private static TEntry FindFirst<TEntry, TKey>(List<TEntry> entries, TKey key) where TEntry : class where TKey : class
    {
        var read = EntryKeyReader<TEntry, TKey>.Read;
        foreach (var entry in entries)
            if (ReferenceEquals(read(entry), key))
                return entry;
        return null;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] HA-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
