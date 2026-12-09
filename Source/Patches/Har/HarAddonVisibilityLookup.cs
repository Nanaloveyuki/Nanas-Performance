using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NanasPerformance;

internal static class HarAddonVisibilityLookup
{
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string WorkerType = "AlienRace.AlienPawnRenderNodeWorker_BodyAddon";
    private const string AddonType = "AlienRace.AlienPartGenerator+BodyAddon";
    private const int WarningKey = 0x5B3928BD;
    private const int Rejected = 29;
    private const int EmptyFlags = 27;
    private const int AnyCall = 23;
    private static readonly Guid AuditedMvid = new("d73c75f3-a94e-45ae-ac61-1266bbd0f6a7");
    private static readonly FieldInfo PawnField = AccessTools.DeclaredField(typeof(PawnDrawParms), nameof(PawnDrawParms.pawn));
    private static readonly FieldInfo SkipFlags = AccessTools.DeclaredField(typeof(PawnDrawParms), nameof(PawnDrawParms.skipFlags));
    private static readonly ConstructorInfo ObjectConstructor = typeof(object).GetConstructor(Type.EmptyTypes);
    private static readonly MethodInfo HasFlag = AccessTools.DeclaredMethod(typeof(FlagDefUtility), nameof(FlagDefUtility.HasFlag), [typeof(ulong), typeof(RenderSkipFlagDef)]);
    private static readonly MethodInfo FlagMask = AccessTools.DeclaredMethod(typeof(RenderSkipFlagDef), "op_Implicit", [typeof(RenderSkipFlagDef)]);
    private static readonly MethodInfo FindIndex = AccessTools.DeclaredMethod(typeof(List<RenderSkipFlagDef>), nameof(List<RenderSkipFlagDef>.FindIndex), [typeof(Predicate<RenderSkipFlagDef>)]);
    private static readonly MethodInfo FindIndexRange = AccessTools.DeclaredMethod(typeof(List<RenderSkipFlagDef>), nameof(List<RenderSkipFlagDef>.FindIndex), [typeof(int), typeof(int), typeof(Predicate<RenderSkipFlagDef>)]);
    private static readonly MethodInfo ListCount = AccessTools.DeclaredPropertyGetter(typeof(List<RenderSkipFlagDef>), nameof(List<RenderSkipFlagDef>.Count));
    private static readonly MethodInfo ListItem = AccessTools.DeclaredPropertyGetter(typeof(List<RenderSkipFlagDef>), "Item");

    private static readonly OpCode[] Shape =
    [
        OpCodes.Newobj, OpCodes.Stloc_0, OpCodes.Ldloc_0, OpCodes.Ldarg_2, OpCodes.Stfld,
        OpCodes.Ldarg_1, OpCodes.Call, OpCodes.Stloc_1, OpCodes.Ldloc_1, OpCodes.Ldloc_0, OpCodes.Ldflda, OpCodes.Ldfld,
        OpCodes.Callvirt, OpCodes.Brfalse_S, OpCodes.Ldloc_1, OpCodes.Ldfld, OpCodes.Call, OpCodes.Brtrue_S,
        OpCodes.Ldloc_1, OpCodes.Ldfld, OpCodes.Ldloc_0, OpCodes.Ldftn, OpCodes.Newobj, OpCodes.Call,
        OpCodes.Ldc_I4_0, OpCodes.Ceq, OpCodes.Ret, OpCodes.Ldc_I4_1, OpCodes.Ret, OpCodes.Ldc_I4_0, OpCodes.Ret,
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
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var worker = assembly.GetType(WorkerType);
            Type[] parameters = [typeof(PawnRenderNode), typeof(PawnDrawParms)];
            var target = worker?.Assembly == assembly
                ? AccessTools.DeclaredMethod(worker, nameof(PawnRenderNodeWorker.CanDrawNow), parameters)
                : null;
            var baseMethod = AccessTools.DeclaredMethod(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.CanDrawNow), parameters);
            if (target == null || target.IsStatic || !target.IsVirtual || !target.IsPublic || target.IsGenericMethod
                || target.ReturnType != typeof(bool) || target.GetBaseDefinition() != baseMethod)
                return Skip(payload, "the addon visibility signature has changed");

            var lookup = MatchLookup(target, PatchProcessor.GetOriginalInstructions(target));
            if (lookup == null)
                return Skip(payload, "the addon visibility lookup no longer matches the audited IL");
            if (HasPatches(target) || HasPatchedLookup(lookup))
                return Skip(payload, "another mod already patches the visibility lookup or a method it uses");

            var transpiler = AccessTools.DeclaredMethod(typeof(HarAddonVisibilityLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] HA-03 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the addon visibility lookup: {exception}");
        }
    }

    private sealed record Lookup(ConstructorInfo Constructor, MethodInfo Predicate, MethodInfo Any);

    private static Lookup MatchLookup(MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        var methodBody = target.GetMethodBody();
        if (target.Module.ModuleVersionId != AuditedMvid || methodBody?.LocalVariables.Count != 2
            || methodBody.ExceptionHandlingClauses.Count != 0 || methodBody.LocalVariables.Any(local => local.IsPinned)
            || !MatchesShape(body))
            return null;

        var worker = target.DeclaringType;
        var capture = methodBody.LocalVariables[0].LocalType;
        var addon = methodBody.LocalVariables[1].LocalType;
        if (capture.DeclaringType != worker || capture.Name != "<>c__DisplayClass2_0" || capture.BaseType != typeof(object)
            || capture.TypeInitializer != null || AccessTools.DeclaredMethod(capture, "Finalize", Type.EmptyTypes) != null
            || addon != worker.Assembly.GetType(AddonType))
            return null;

        var constructor = capture.GetConstructor(Type.EmptyTypes);
        var parms = AccessTools.DeclaredField(capture, "parms");
        var predicate = AccessTools.DeclaredMethod(capture, "<CanDrawNow>b__0", [typeof(RenderSkipFlagDef)]);
        var useSkipFlags = AccessTools.DeclaredField(addon, "useSkipFlags");
        var addonFromNode = AccessTools.DeclaredMethod(worker, "AddonFromNode", [typeof(PawnRenderNode)]);
        var canDrawAddon = AccessTools.DeclaredMethod(addon, "CanDrawAddon", [typeof(Pawn)]);
        if (constructor == null || parms?.FieldType != typeof(PawnDrawParms) || useSkipFlags?.FieldType != typeof(List<RenderSkipFlagDef>)
            || predicate == null || predicate.IsStatic || predicate.ReturnType != typeof(bool) || addonFromNode?.ReturnType != addon
            || canDrawAddon == null || !canDrawAddon.IsVirtual || canDrawAddon.ReturnType != typeof(bool))
            return null;

        if (!Equals(body[0].operand, constructor) || !Equals(body[4].operand, parms) || !body[6].Calls(addonFromNode)
            || !Equals(body[10].operand, parms) || !Equals(body[11].operand, PawnField) || !body[12].Calls(canDrawAddon)
            || !Equals(body[15].operand, useSkipFlags) || !Equals(body[19].operand, useSkipFlags)
            || !Equals(body[21].operand, predicate)
            || !Equals(body[22].operand, typeof(Predicate<RenderSkipFlagDef>).GetConstructor([typeof(object), typeof(IntPtr)]))
            || !IsFlagMethod(body[16].operand, typeof(GenList), nameof(GenList.NullOrEmpty), typeof(IList<RenderSkipFlagDef>))
            || !IsFlagMethod(body[AnyCall].operand, typeof(GenCollection), nameof(GenCollection.Any),
                typeof(List<RenderSkipFlagDef>), typeof(Predicate<RenderSkipFlagDef>)))
            return null;

        var any = (MethodInfo)body[AnyCall].operand;
        if (!MatchesBody(constructor, (OpCodes.Ldarg_0, null), (OpCodes.Call, ObjectConstructor), (OpCodes.Ret, null))
            || !MatchesBody(predicate, (OpCodes.Ldarg_0, null), (OpCodes.Ldflda, parms), (OpCodes.Ldfld, SkipFlags),
                (OpCodes.Ldarg_1, null), (OpCodes.Call, HasFlag), (OpCodes.Ret, null))
            || !MatchesBody(any, (OpCodes.Ldarg_0, null), (OpCodes.Ldarg_1, null), (OpCodes.Callvirt, FindIndex),
                (OpCodes.Ldc_I4_M1, null), (OpCodes.Ceq, null), (OpCodes.Ldc_I4_0, null), (OpCodes.Ceq, null), (OpCodes.Ret, null)))
            return null;
        return new Lookup(constructor, predicate, any);
    }

    private static bool MatchesShape(IReadOnlyList<CodeInstruction> body)
    {
        if (body.Count != Shape.Length)
            return false;
        for (int i = 0; i < body.Count; i++)
        {
            var instruction = body[i];
            if (instruction.opcode != Shape[i] && !(i == 13 && instruction.opcode == OpCodes.Brfalse)
                && !(i == 17 && instruction.opcode == OpCodes.Brtrue))
                return false;
            if (instruction.blocks.Count != 0 || instruction.labels.Count != (i == Rejected || i == EmptyFlags ? 1 : 0))
                return false;
        }
        return Equals(body[13].operand, body[Rejected].labels[0]) && Equals(body[17].operand, body[EmptyFlags].labels[0]);
    }

    private static bool IsFlagMethod(object operand, Type type, string name, params Type[] parameters)
        => operand is MethodInfo method && method.DeclaringType == type && method.Name == name && method.IsStatic
            && method.ReturnType == typeof(bool) && method.GetGenericArguments().SequenceEqual([typeof(RenderSkipFlagDef)])
            && method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameters);

    private static bool MatchesBody(MethodBase method, params (OpCode OpCode, object Operand)[] expected)
    {
        var body = PatchProcessor.GetOriginalInstructions(method);
        if (body.Count != expected.Length)
            return false;
        for (int i = 0; i < body.Count; i++)
            if (body[i].opcode != expected[i].OpCode || !Equals(body[i].operand, expected[i].Operand)
                || body[i].labels.Count != 0 || body[i].blocks.Count != 0)
                return false;
        return true;
    }

    private static bool HasPatches(MethodBase method) => method == null || Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedListMethod(MethodInfo method) => HasPatches(method)
        || HasPatches(method.Module.ResolveMethod(method.MetadataToken));

    private static bool HasPatchedLookup(Lookup lookup) => HasPatches(lookup.Constructor) || HasPatches(ObjectConstructor)
        || HasPatches(lookup.Predicate) || HasPatches(lookup.Any) || HasPatches(lookup.Any.GetGenericMethodDefinition())
        || HasPatches(HasFlag) || HasPatches(FlagMask) || HasPatchedListMethod(FindIndex) || HasPatchedListMethod(FindIndexRange)
        || HasPatchedListMethod(ListCount) || HasPatchedListMethod(ListItem);

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var lookup = MatchLookup(__originalMethod, body);
        replacementApplied = lookup != null && !HasPatchedLookup(lookup);
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the addon visibility lookup is no longer compatible");
            return body;
        }

        // Read the original argument without capturing it. The virtual gate and empty-list check remain in place.
        for (int i = 0; i < 5; i++)
            Replace(body[i], OpCodes.Nop);
        Replace(body[9], OpCodes.Ldarga_S, (byte)2);
        Replace(body[10], OpCodes.Nop);
        Replace(body[AnyCall - 3], OpCodes.Ldarga_S, (byte)2);
        Replace(body[AnyCall - 2], OpCodes.Ldfld, SkipFlags);
        Replace(body[AnyCall - 1], OpCodes.Nop);
        Replace(body[AnyCall], OpCodes.Call, AccessTools.DeclaredMethod(typeof(HarAddonVisibilityLookup), nameof(HasAnySkipFlag)));
        return body;
    }

    private static void Replace(CodeInstruction instruction, OpCode opCode, object operand = null)
    {
        instruction.opcode = opCode;
        instruction.operand = operand;
    }

    private static bool HasAnySkipFlag(List<RenderSkipFlagDef> flags, ulong mask)
    {
        int count = flags.Count;
        for (int i = 0; i < count; i++)
            if (FlagDefUtility.HasFlag(mask, flags[i]))
                return true;
        return false;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] HA-03 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
