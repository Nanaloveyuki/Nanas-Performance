using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class FacialThoughtMatchLookup
{
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const int WarningKey = 0x5B3928BF;
    private const string AssemblyName = "FacialAnimation";
    private const string HelperType = "FacialAnimation.FAHelper";
    private const string CaptureType = "<>c__DisplayClass6_0";
    private const string PredicateName = "<FilterAnimationListWithCurrentStatus>b__3";
    private const int InlineCapacity = 24;
    private static readonly Guid AuditedMvid = new("bac52dbf-6824-413b-9b97-7d898faae3fd");
    private static readonly MethodInfo Intersect = CloseLinq(nameof(Enumerable.Intersect), 2);
    private static readonly MethodInfo Any = CloseLinq(nameof(Enumerable.Any), 1);
    private static readonly MethodInfo Match = AccessTools.DeclaredMethod(typeof(FacialThoughtMatchLookup), nameof(AnyThoughtMatches));
    private static bool replacementApplied;

    internal static bool HasPayload(ModContentPack facialAnimation) => facialAnimation.assemblies.loadedAssemblies
        .Any(assembly => assembly.GetName().Name == AssemblyName);

    internal static bool TryInstall(ModContentPack facialAnimation)
    {
        string payload = "loaded Facial Animation assemblies";
        try
        {
            var assemblies = facialAnimation.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == AssemblyName)
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique Facial Animation assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var capture = assembly.GetType(HelperType)?.GetNestedType(CaptureType, BindingFlags.NonPublic);
            var animation = assembly.GetType("FacialAnimation.FaceAnimation");
            var target = capture?.Assembly == assembly && animation?.Assembly == assembly
                ? AccessTools.DeclaredMethod(capture, PredicateName, [animation])
                : null;
            if (target == null || target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(bool)
                || !MatchesPredicate(target, PatchProcessor.GetOriginalInstructions(target)))
                return Skip(payload, "the thought condition no longer matches the audited IL");
            if (HasPatches(target) || HasPatchedLookups())
                return Skip(payload, "another mod already patches the thought condition or a lookup it uses");

            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(FacialThoughtMatchLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] FA-02 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the thought lookup: {exception}");
        }
    }

    private static bool MatchesPredicate(MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        const int ThoughtConditionLength = 15;
        if (target.Module.ModuleVersionId != AuditedMvid || body.Count != ThoughtConditionLength
            || body.Any(instruction => instruction.blocks.Count != 0)
            || body.Sum(instruction => instruction.labels.Count) != 1)
            return false;

        var animationDef = AccessTools.DeclaredField(target.GetParameters()[0].ParameterType, "animationDef");
        if (animationDef?.FieldType.FullName != "FacialAnimation.FaceAnimationDef" || animationDef.FieldType.Assembly != target.Module.Assembly)
            return false;
        var thoughtNames = AccessTools.DeclaredField(animationDef.FieldType, "targetThoughtDefs");
        var hashedNames = AccessTools.DeclaredPropertyGetter(animationDef.FieldType, "hashedTargetThoughtDefs");
        var thoughts = AccessTools.DeclaredField(target.DeclaringType, "thoughtDefs");
        if (thoughtNames?.FieldType != typeof(List<string>) || hashedNames?.ReturnType != typeof(HashSet<string>)
            || thoughts?.FieldType != typeof(IEnumerable<string>))
            return false;

        return body[0].opcode == OpCodes.Ldarg_1 && body[1].LoadsField(animationDef) && body[2].LoadsField(thoughtNames)
            && body[3].opcode == OpCodes.Call && body[3].operand is MethodInfo hasConditions
            && hasConditions.DeclaringType == typeof(GenCollection) && hasConditions.Name == nameof(GenCollection.Any)
            && hasConditions.IsStatic && hasConditions.ReturnType == typeof(bool) && hasConditions.IsGenericMethod
            && hasConditions.GetGenericArguments().SequenceEqual([typeof(string)])
            && hasConditions.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual([typeof(List<string>)])
            && body[4].opcode == OpCodes.Brfalse_S && body[4].operand is Label uncheckedCondition
            && body[13].labels.Contains(uncheckedCondition)
            && body[5].opcode == OpCodes.Ldarg_1 && body[6].LoadsField(animationDef) && body[7].Calls(hashedNames)
            && body[8].opcode == OpCodes.Ldarg_0 && body[9].LoadsField(thoughts)
            && body[10].opcode == OpCodes.Call && body[10].Calls(Intersect)
            && body[11].opcode == OpCodes.Call && body[11].Calls(Any)
            && body[12].opcode == OpCodes.Ret && body[13].opcode == OpCodes.Ldc_I4_1 && body[14].opcode == OpCodes.Ret;
    }

    private static MethodInfo CloseLinq(string name, int parameterCount) => typeof(Enumerable)
        .GetMethods(BindingFlags.Public | BindingFlags.Static).Single(method => method.Name == name
            && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1 && method.GetParameters().Length == parameterCount)
        .MakeGenericMethod(typeof(string));

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedLookups()
    {
        if (HasPatchedLinq(Intersect) || HasPatchedLinq(CloseLinq(nameof(Enumerable.Intersect), 3)) || HasPatchedLinq(Any))
            return true;

        var contains = typeof(MemoryExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.Name == nameof(MemoryExtensions.Contains) && method.IsGenericMethodDefinition
                && method.GetGenericArguments().Length == 1 && method.GetParameters().Length == 2)
            .Select(method => method.MakeGenericMethod(typeof(string)))
            .Single(method => method.GetParameters().Select(parameter => parameter.ParameterType)
                .SequenceEqual([typeof(ReadOnlySpan<string>), typeof(string)]));
        if (HasPatchedLinq(contains))
            return true;

        var set = typeof(HashSet<string>);
        MethodBase[] lookups =
        [
            set.GetConstructor([typeof(IEnumerable<string>), typeof(IEqualityComparer<string>)]),
            set.GetMethod(nameof(HashSet<string>.UnionWith), [typeof(IEnumerable<string>)]),
            set.GetMethod(nameof(HashSet<string>.Remove), [typeof(string)]),
            set.GetConstructor([typeof(int)]),
            set.GetMethod(nameof(HashSet<string>.Add), [typeof(string)]),
        ];
        return lookups.Any(method => method == null || HasPatches(method) || HasPatches(method.Module.ResolveMethod(method.MetadataToken)));
    }

    private static bool HasPatchedLinq(MethodInfo method) => HasPatches(method) || HasPatches(method.GetGenericMethodDefinition());

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        replacementApplied = MatchesPredicate(__originalMethod, body) && !HasPatchedLookups();
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the thought condition is no longer compatible");
            return body;
        }

        body[10].operand = Match;
        body[11].opcode = OpCodes.Nop;
        body[11].operand = null;
        return body;
    }

    [InlineArray(InlineCapacity)]
    private struct ThoughtNames
    {
        private string name;
    }

    private static bool AnyThoughtMatches(IEnumerable<string> targets, IEnumerable<string> thoughts)
    {
        if (targets == null || thoughts == null || thoughts is ICollection<string>)
            return targets.Intersect(thoughts).Any();

        // Finish reading and disposing the thought sequence before visiting any target.
        ThoughtNames names = default;
        Span<string> buffer = names;
        int count = 0;
        HashSet<string> overflow = null;
        foreach (string thought in thoughts)
        {
            if (overflow != null)
                overflow.Add(thought);
            else if (count < InlineCapacity)
                buffer[count++] = thought;
            else
            {
                overflow = new HashSet<string>(InlineCapacity + 1);
                foreach (string remembered in buffer)
                    overflow.Add(remembered);
                overflow.Add(thought);
            }
        }

        foreach (string target in targets)
            if (overflow == null ? buffer[..count].Contains(target) : overflow.Remove(target))
                return true;
        return false;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] FA-02 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
