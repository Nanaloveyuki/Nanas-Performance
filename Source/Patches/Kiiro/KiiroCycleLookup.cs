using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class KiiroCycleLookup
{
    internal const string PackageId = "aota.kiiro.ear.tail.animation.plus";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string TargetType = "KiiroEarTailAnimation.KiiroAnimationCycleState";
    private const int WarningKey = 0x5B3928B9;
    private static bool replacementApplied;

    internal static bool TryInstall(ModContentPack animation)
    {
        string payload = "loaded Kiiro Ear and Tail Animation+ assemblies";
        try
        {
            var types = animation.assemblies.loadedAssemblies.Select(assembly => assembly.GetType(TargetType))
                .OfType<Type>().Distinct().ToArray();
            if (types.Length != 1)
                return Skip(payload, "could not locate a unique animation cycle type");

            var type = types[0];
            payload = $"{type.Assembly.Location} (MVID {type.Module.ModuleVersionId})";
            var part = type.Assembly.GetType("KiiroEarTailAnimation.KiiroAnimatedPart");
            var settings = type.Assembly.GetType("KiiroEarTailAnimation.KiiroEarTailAnimationSettingsDef");
            if (part?.IsEnum != true || settings == null || !settings.IsSubclassOf(typeof(Def)))
                return Skip(payload, "the cycle inputs no longer match the audited types");

            var target = AccessTools.DeclaredMethod(type, "TryGetCycleTick", [typeof(Pawn), part, typeof(int), settings, typeof(int).MakeByRefType()]);
            if (target == null || !target.IsStatic || target.ReturnType != typeof(bool) || target.ContainsGenericParameters
                || !target.GetParameters()[4].IsOut)
                return Skip(payload, "the cycle method signature has changed");

            var lookup = FindLookup(target, PatchProcessor.GetOriginalInstructions(target));
            if (lookup == null)
                return Skip(payload, "the cycle state lookup no longer matches the audited IL");
            if (HasPatches(target) || HasDictionaryPatches(lookup.Value.GetOrAdd) || HasDictionaryPatches(lookup.Value.TryGetValue))
                return Skip(payload, "another mod already patches the cycle method or a dictionary lookup it uses");

            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(KiiroCycleLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] KA-01 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the animation lookup: {exception}");
        }
    }

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasDictionaryPatches(MethodInfo method)
    {
        var definition = method.Module.ResolveMethod(method.MetadataToken);
        return definition == null || HasPatches(method) || HasPatches(definition);
    }

    private static (int Start, FieldInfo States, MethodInfo GetOrAdd, MethodInfo TryGetValue)? FindLookup(
        MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        var cycle = target.DeclaringType;
        var state = cycle.GetNestedType("PartCycleState", BindingFlags.NonPublic);
        var locals = target.GetMethodBody()?.LocalVariables;
        if (state == null || locals == null || locals.Count < 4 || locals[2].LocalType != typeof(int) || locals[3].LocalType != state)
            return null;

        var states = AccessTools.DeclaredField(cycle, "PartStates");
        var dictionary = typeof(ConcurrentDictionary<,>).MakeGenericType(typeof(int), state);
        if (states?.FieldType != dictionary || !states.IsStatic)
            return null;

        var capture = locals[0].LocalType;
        var factory = AccessTools.DeclaredMethod(capture, "<TryGetCycleTick>b__0", [typeof(int)]);
        var syncRoot = AccessTools.DeclaredField(state, "SyncRoot");
        if (capture.DeclaringType != cycle || factory == null || factory.IsStatic || factory.ReturnType != state
            || syncRoot?.FieldType != typeof(object) || syncRoot.IsStatic)
            return null;

        var func = typeof(Func<,>).MakeGenericType(typeof(int), state);
        var getOrAdd = AccessTools.DeclaredMethod(dictionary, "GetOrAdd", [typeof(int), func]);
        var tryGetValue = AccessTools.DeclaredMethod(dictionary, "TryGetValue", [typeof(int), state.MakeByRefType()]);
        var closureConstructor = func.GetConstructor([typeof(object), typeof(IntPtr)]);
        if (getOrAdd?.ReturnType != state || tryGetValue?.ReturnType != typeof(bool) || closureConstructor == null)
            return null;

        int index = -1;
        for (int i = 0; i < body.Count; i++)
        {
            if (!body[i].Calls(getOrAdd))
                continue;
            if (index >= 0 || i < 5 || i + 3 >= body.Count || body[i].opcode != OpCodes.Callvirt
                || (i > 5 && body[i - 6].opcode.OpCodeType == OpCodeType.Prefix)
                || !body[i - 5].LoadsField(states) || body[i - 4].opcode != OpCodes.Ldloc_2 || body[i - 3].opcode != OpCodes.Ldloc_0
                || body[i - 2].opcode != OpCodes.Ldftn || !Equals(body[i - 2].operand, factory)
                || body[i - 1].opcode != OpCodes.Newobj || !Equals(body[i - 1].operand, closureConstructor)
                || body[i + 1].opcode != OpCodes.Stloc_3 || body[i + 2].opcode != OpCodes.Ldloc_3 || !body[i + 3].LoadsField(syncRoot))
                return null;

            for (int j = i - 5; j <= i + 3; j++)
                if (body[j].blocks.Count != 0 || body[j].labels.Count != 0)
                    return null;
            index = i - 5;
        }
        return index < 0 ? null : (index, states, getOrAdd, tryGetValue);
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var lookup = FindLookup(__originalMethod, body);
        replacementApplied = lookup != null;
        if (lookup is not { } match)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the patched IL no longer has one compatible cycle lookup");
            return body;
        }

        // Continue at the original state lock on hit; retain the upstream factory and GetOrAdd on miss.
        Label found = generator.DefineLabel();
        body[match.Start + 7].labels.Add(found);
        body.InsertRange(match.Start,
        [
            new CodeInstruction(OpCodes.Ldsfld, match.States),
            new CodeInstruction(OpCodes.Ldloc_2),
            CodeInstruction.LoadLocal(3, useAddress: true),
            new CodeInstruction(OpCodes.Callvirt, match.TryGetValue),
            new CodeInstruction(OpCodes.Brtrue, found),
        ]);
        return body;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] KA-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
