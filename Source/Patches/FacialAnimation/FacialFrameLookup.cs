using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class FacialFrameLookup
{
    internal const string PackageId = "Nals.FacialAnimation";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string TargetType = "FacialAnimation.AnimationFrameAccumulator";
    private const string FrameType = "FacialAnimation.FaceAnimationDef+AnimationFrame";
    private const int WarningKey = 0x5B3928BC;
    private const int ShapeCount = 7;
    private static readonly Guid AuditedMvid = new("bac52dbf-6824-413b-9b97-7d898faae3fd");
    private static bool replacementApplied;

    internal static bool TryInstall(ModContentPack facialAnimation)
    {
        string payload = "loaded Facial Animation assemblies";
        try
        {
            var assemblies = facialAnimation.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == "FacialAnimation")
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique FacialAnimation assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var type = assembly.GetType(TargetType);
            var frame = assembly.GetType(FrameType);
            var target = type?.Assembly == assembly
                ? AccessTools.DeclaredMethod(type, "AccumResultFrameAndClear", Type.EmptyTypes)
                : null;
            if (target == null || !target.IsPublic || target.IsStatic || target.IsGenericMethod
                || frame?.Assembly != assembly || target.ReturnType != frame)
                return Skip(payload, "the frame accumulator signature has changed");

            var lookup = FindLookups(target, PatchProcessor.GetOriginalInstructions(target));
            if (lookup == null)
                return Skip(payload, "expected seven compatible shape lookups in the accumulator");
            if (HasPatches(target) || HasPatchedCalls(lookup))
                return Skip(payload, "another mod already patches the accumulator or a lookup it uses");

            var transpiler = AccessTools.DeclaredMethod(typeof(FacialFrameLookup), nameof(Transpile));
            var harmony = new Harmony(HarmonyId);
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
                Log.Message($"[Nanas Performance] FA-01 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the frame lookup: {exception}");
        }
    }

    private sealed record Lookups(int[] Sites, MethodInfo[] Predicates, MethodInfo Where, MethodInfo Last, MethodInfo Fused);

    private static Lookups FindLookups(MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        if (target is not MethodInfo method || target.Module.ModuleVersionId != AuditedMvid)
            return null;
        var frame = method.ReturnType;
        var source = typeof(IEnumerable<>).MakeGenericType(frame);
        var predicateType = typeof(Func<,>).MakeGenericType(frame, typeof(bool));
        var where = CloseLinq(nameof(Enumerable.Where), frame, source, predicateType);
        var last = CloseLinq(nameof(Enumerable.LastOrDefault), frame, source);
        var fused = CloseLinq(nameof(Enumerable.LastOrDefault), frame, source, predicateType);
        if (where?.ReturnType != source || last?.ReturnType != frame || fused?.ReturnType != frame
            || body.Count(instruction => Equals(instruction.operand, last)) != ShapeCount)
            return null;

        var frames = AccessTools.DeclaredField(target.DeclaringType, "accumFrames");
        var predicateConstructor = predicateType.GetConstructor([typeof(object), typeof(IntPtr)]);
        if (frames?.FieldType != typeof(List<>).MakeGenericType(frame) || frames.IsStatic || predicateConstructor == null)
            return null;

        var sites = new List<int>(ShapeCount);
        var predicates = new List<MethodInfo>(ShapeCount);
        for (int i = 0; i < body.Count; i++)
        {
            if (!Equals(body[i].operand, where))
                continue;
            if (sites.Count == ShapeCount || i + 1 >= body.Count || body[i].opcode != OpCodes.Call
                || body[i + 1].opcode != OpCodes.Call || !Equals(body[i + 1].operand, last))
                return null;

            var predicate = ReadPredicate(body, i, frames, predicateConstructor);
            if (predicate == null || predicates.Contains(predicate))
                return null;
            sites.Add(i);
            predicates.Add(predicate);
        }

        return sites.Count == ShapeCount ? new Lookups(sites.ToArray(), predicates.ToArray(), where, last, fused) : null;
    }

    private static MethodInfo ReadPredicate(IReadOnlyList<CodeInstruction> body, int index, FieldInfo frames, ConstructorInfo constructor)
    {
        const int PreludeLength = 11;
        int start = index - PreludeLength;
        if (start < 0 || (start > 0 && body[start - 1].opcode.OpCodeType == OpCodeType.Prefix)
            || body[index + 1].labels.Count != 0 || body[index].labels.Count != 1)
            return null;
        for (int i = start; i <= index + 1; i++)
            if (body[i].blocks.Count != 0 || (i != index && body[i].labels.Count != 0))
                return null;

        // Both delegate paths must leave the live list and the original predicate on the stack.
        var branch = body[start + 4];
        if (body[start].opcode != OpCodes.Ldarg_0 || !body[start + 1].LoadsField(frames)
            || body[start + 2].opcode != OpCodes.Ldsfld || body[start + 2].operand is not FieldInfo cached
            || cached.FieldType != constructor.DeclaringType || body[start + 3].opcode != OpCodes.Dup
            || (branch.opcode != OpCodes.Brtrue && branch.opcode != OpCodes.Brtrue_S)
            || !Equals(branch.operand, body[index].labels[0]) || body[start + 5].opcode != OpCodes.Pop
            || body[start + 6].opcode != OpCodes.Ldsfld || body[start + 6].operand is not FieldInfo singleton
            || body[start + 7].opcode != OpCodes.Ldftn || body[start + 7].operand is not MethodInfo predicate
            || predicate.DeclaringType != singleton.FieldType || predicate.DeclaringType != cached.DeclaringType
            || predicate.DeclaringType.DeclaringType != frames.DeclaringType || predicate.IsStatic || predicate.ReturnType != typeof(bool)
            || !predicate.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(frames.FieldType.GetGenericArguments())
            || body[start + 8].opcode != OpCodes.Newobj || !Equals(body[start + 8].operand, constructor)
            || body[start + 9].opcode != OpCodes.Dup || body[start + 10].opcode != OpCodes.Stsfld
            || !Equals(body[start + 10].operand, cached))
            return null;
        return predicate;
    }

    private static MethodInfo CloseLinq(string name, Type frame, params Type[] parameters) => typeof(Enumerable).GetMethods()
        .Where(method => method.Name == name && method.IsStatic && method.IsGenericMethodDefinition
            && method.GetGenericArguments().Length == 1 && method.GetParameters().Length == parameters.Length)
        .Select(method => method.MakeGenericMethod(frame))
        .SingleOrDefault(method => method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameters));

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedLinq(MethodInfo method) => HasPatches(method) || HasPatches(method.GetGenericMethodDefinition());

    private static bool HasPatchedCalls(Lookups lookup) => lookup.Predicates.Any(HasPatches)
        || HasPatchedLinq(lookup.Where) || HasPatchedLinq(lookup.Last) || HasPatchedLinq(lookup.Fused);

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var lookup = FindLookups(__originalMethod, body);
        replacementApplied = lookup != null && !HasPatchedCalls(lookup);
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the shape lookups are no longer compatible");
            return body;
        }

        foreach (int index in lookup.Sites)
        {
            body[index].opcode = OpCodes.Nop;
            body[index].operand = null;
            body[index + 1].operand = lookup.Fused;
        }
        return body;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] FA-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
