using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class HarRaceLookup
{
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string TargetType = "AlienRace.CachedData";
    private const int WarningKey = 0x5B3928BB;
    private static readonly ConstructorInfo ObjectConstructor = typeof(object).GetConstructor(Type.EmptyTypes);

    private static readonly OpCode[] LookupShape =
    [
        OpCodes.Newobj, OpCodes.Stloc_0, OpCodes.Ldloc_0, OpCodes.Ldarg_0, OpCodes.Stfld,
        OpCodes.Ldsfld, OpCodes.Ldloc_0, OpCodes.Ldfld, OpCodes.Callvirt, OpCodes.Brtrue_S,
        OpCodes.Ldsfld, OpCodes.Ldloc_0, OpCodes.Ldfld,
        OpCodes.Call, OpCodes.Newobj, OpCodes.Call, OpCodes.Newobj, OpCodes.Call,
        OpCodes.Ldloc_0, OpCodes.Ldftn, OpCodes.Newobj, OpCodes.Call, OpCodes.Callvirt,
        OpCodes.Ldsfld, OpCodes.Ldloc_0, OpCodes.Ldfld, OpCodes.Callvirt, OpCodes.Ret,
    ];

    private static bool replacementApplied;

    internal static bool TryInstall(ModContentPack har)
    {
        string payload = "loaded Humanoid Alien Races assemblies";
        try
        {
            var assemblies = har.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == "AlienRace")
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique AlienRace assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            var type = assembly.GetType(TargetType);
            var target = type?.Assembly == assembly
                ? AccessTools.DeclaredMethod(type, "GetRaceFromRaceProps", [typeof(RaceProperties)])
                : null;
            if (target == null || !target.IsPublic || !target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(ThingDef))
                return Skip(payload, "the race lookup signature has changed");

            var shape = MatchLookup(target, PatchProcessor.GetOriginalInstructions(target));
            if (shape == null)
                return Skip(payload, "the race lookup no longer matches the audited IL");
            if (HasPatches(target) || HasPatchedCapture(shape))
                return Skip(payload, "another mod already patches the race lookup or its capture constructor");

            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(HarRaceLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] HA-02 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the race lookup: {exception}");
        }
    }

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedCapture(ConstructorInfo constructor) => HasPatches(constructor) || HasPatches(ObjectConstructor);

    private static ConstructorInfo MatchLookup(MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        const int hit = 23;
        var methodBody = target.GetMethodBody();
        if (body.Count != LookupShape.Length || methodBody?.InitLocals != true
            || methodBody.LocalVariables.Count != 1 || methodBody.LocalVariables[0].IsPinned
            || methodBody.ExceptionHandlingClauses.Count != 0)
            return null;

        for (int i = 0; i < body.Count; i++)
        {
            if ((body[i].opcode != LookupShape[i] && (i != 9 || body[i].opcode != OpCodes.Brtrue))
                || body[i].blocks.Count != 0 || body[i].labels.Count != (i == hit ? 1 : 0))
                return null;
        }

        if (!Equals(body[9].operand, body[hit].labels[0]))
            return null;

        var capture = methodBody.LocalVariables[0].LocalType;
        var props = AccessTools.DeclaredField(capture, "props");
        if (capture.DeclaringType != target.DeclaringType || capture.BaseType != typeof(object)
            || capture.TypeInitializer != null || capture.GetMethod("Finalize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) != null
            || props?.FieldType != typeof(RaceProperties) || props.IsStatic
            || body[0].operand is not ConstructorInfo constructor || constructor.DeclaringType != capture
            || constructor.GetParameters().Length != 0 || !IsTrivialConstructor(constructor)
            || !Equals(body[4].operand, props) || !Equals(body[7].operand, props)
            || !Equals(body[12].operand, props) || !Equals(body[25].operand, props))
            return null;

        var cache = AccessTools.DeclaredField(target.DeclaringType, "racePropsToRaceDict");
        var dictionary = typeof(Dictionary<RaceProperties, ThingDef>);
        if (cache?.FieldType != dictionary || !cache.IsStatic || !cache.IsInitOnly
            || !Equals(body[5].operand, cache) || !Equals(body[10].operand, cache) || !Equals(body[hit].operand, cache)
            || !body[8].Calls(AccessTools.DeclaredMethod(dictionary, "ContainsKey", [typeof(RaceProperties)]))
            || !body[22].Calls(AccessTools.DeclaredMethod(dictionary, "Add", [typeof(RaceProperties), typeof(ThingDef)]))
            || !body[26].Calls(AccessTools.DeclaredPropertyGetter(dictionary, "Item")))
            return null;

        return MatchesMiss(target.DeclaringType.Assembly, capture, body) ? constructor : null;
    }

    private static bool MatchesMiss(Assembly assembly, Type capture, IReadOnlyList<CodeInstruction> body)
    {
        var alienRace = assembly.GetType("AlienRace.ThingDef_AlienRace");
        var predicate = AccessTools.DeclaredMethod(capture, "<GetRaceFromRaceProps>b__0", [typeof(ThingDef)]);
        return alienRace?.IsSubclassOf(typeof(ThingDef)) == true
            && MatchesDefCopy(typeof(ThingDef), body[13], body[14])
            && MatchesDefCopy(alienRace, body[15], body[16])
            && IsEnumerableCall(body[17], "Concat")
            && predicate?.ReturnType == typeof(bool) && !predicate.IsStatic && Equals(body[19].operand, predicate)
            && Equals(body[20].operand, typeof(Func<ThingDef, bool>).GetConstructor([typeof(object), typeof(IntPtr)]))
            && IsEnumerableCall(body[21], "First");
    }

    private static bool MatchesDefCopy(Type def, CodeInstruction getter, CodeInstruction constructor)
        => getter.Calls(AccessTools.DeclaredPropertyGetter(typeof(DefDatabase<>).MakeGenericType(def), "AllDefsListForReading"))
            && Equals(constructor.operand, typeof(List<>).MakeGenericType(def).GetConstructor([typeof(IEnumerable<>).MakeGenericType(def)]));

    private static bool IsEnumerableCall(CodeInstruction instruction, string name)
        => instruction.operand is MethodInfo method && method.DeclaringType == typeof(Enumerable) && method.Name == name
            && method.GetGenericArguments().SequenceEqual([typeof(ThingDef)]) && method.GetParameters().Length == 2;

    private static bool IsTrivialConstructor(ConstructorInfo constructor)
    {
        var body = constructor.GetMethodBody();
        return body?.GetILAsByteArray() is { Length: 7 } il && body.LocalVariables.Count == 0
            && body.ExceptionHandlingClauses.Count == 0 && il[0] == (byte)OpCodes.Ldarg_0.Value
            && il[1] == (byte)OpCodes.Call.Value && il[6] == (byte)OpCodes.Ret.Value
            && Equals(constructor.Module.ResolveMethod(BinaryPrimitives.ReadInt32LittleEndian(il.AsSpan(2))), ObjectConstructor);
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var shape = MatchLookup(__originalMethod, body);
        replacementApplied = shape != null && !HasPatchedCapture(shape);
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the patched IL no longer matches the race lookup");
            return body;
        }

        // Keep the original miss tail since the predicate can change the captured key.
        var hit = new CodeInstruction(OpCodes.Ldsfld, body[23].operand);
        hit.labels.AddRange(body[23].labels);
        body[23].labels.Clear();
        body[9].opcode = OpCodes.Brtrue;
        return
        [
            body[5], new(OpCodes.Ldarg_0), body[8], body[9],
            .. body.Take(5),
            .. body.Skip(10),
            hit, new(OpCodes.Ldarg_0), new(OpCodes.Callvirt, body[26].operand), new(OpCodes.Ret),
        ];
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] HA-02 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
