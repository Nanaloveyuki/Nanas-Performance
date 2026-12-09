using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class SarielShieldLookup
{
    internal const string PackageId = "Ariandel.MiliraImperium";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string SarielHarmonyId = "PLAMiliraSariel.Harmony";
    private const string AssemblyName = "PLAMiliraSariel";
    private const string PrefixType = "PLAMiliraSariel.PLAMilira_Pawn_HealthTracker_PreApplyDamage_Sariel_Patch";
    private const string ShieldType = "PLAMiliraSariel.HediffWithComps_HardenedShield";
    private const int WarningKey = 0x5B3928C1;
    private static readonly Guid AuditedMvid = new("4df08efb-20cf-4069-bac9-75d86124d8b7");
    private static readonly MethodInfo OfType = OpenLinq(nameof(Enumerable.OfType));
    private static readonly MethodInfo ToList = OpenLinq(nameof(Enumerable.ToList));
    private static readonly MethodInfo KnownMiss = AccessTools.DeclaredMethod(typeof(SarielShieldLookup), nameof(IsKnownMiss));
    private static readonly MethodInfo DamageParent = AccessTools.DeclaredMethod(typeof(Pawn_HealthTracker),
        nameof(Pawn_HealthTracker.PreApplyDamage), [typeof(DamageInfo), typeof(bool).MakeByRefType()]);
    private static bool replacementApplied;

    internal static bool HasPayload(ModContentPack imperium) => imperium.assemblies.loadedAssemblies
        .Any(assembly => assembly.GetName().Name == AssemblyName);

    internal static bool TryInstall(ModContentPack imperium)
    {
        string payload = "loaded Milira Imperium assemblies";
        try
        {
            var assemblies = imperium.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == AssemblyName)
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique PLAMiliraSariel assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var prefix = assembly.GetType(PrefixType);
            var shield = assembly.GetType(ShieldType);
            var target = prefix?.Assembly == assembly ? AccessTools.DeclaredMethod(prefix, "Prefix",
                [typeof(Pawn_HealthTracker), typeof(DamageInfo).MakeByRefType(), typeof(bool).MakeByRefType()]) : null;
            if (target == null || !target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(bool)
                || shield?.Assembly != assembly || !shield.IsSubclassOf(typeof(Hediff))
                || FindLookup(target, shield, PatchProcessor.GetOriginalInstructions(target)) < 0)
                return Skip(payload, "the shield lookup no longer matches the audited IL");
            if (!HasRegisteredPrefix(target))
                return Skip(payload, "the original Sariel damage prefix is not registered");
            if (HasPatches(target) || HasPatchedLookups(shield))
                return Skip(payload, "another mod already patches the Sariel prefix or its collection lookups");

            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(SarielShieldLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] SI-01 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the Sariel shield lookup: {exception}");
        }
    }

    private static bool HasRegisteredPrefix(MethodBase target)
    {
        if (DamageParent == null || DamageParent.IsStatic || DamageParent.ReturnType != typeof(void)
            || !DamageParent.GetParameters()[1].IsOut)
            return false;
        return Harmony.GetPatchInfo(DamageParent)?.Prefixes
            .Count(patch => patch.PatchMethod == target && patch.owner == SarielHarmonyId) == 1;
    }

    private static int FindLookup(MethodBase target, Type shield, IReadOnlyList<CodeInstruction> body)
    {
        var clauses = target.GetMethodBody()?.ExceptionHandlingClauses;
        if (target.Module.ModuleVersionId != AuditedMvid || clauses?.Count != 1
            || clauses[0].Flags != ExceptionHandlingClauseOptions.Finally || clauses[0].TryOffset != 0x51
            || clauses[0].HandlerOffset != 0x84 || clauses[0].HandlerOffset + clauses[0].HandlerLength != 0x93)
            return -1;

        var ofType = OfType.MakeGenericMethod(shield);
        var toList = ToList.MakeGenericMethod(shield);
        var health = AccessTools.DeclaredField(typeof(Pawn), nameof(Pawn.health));
        var hediffSet = AccessTools.DeclaredField(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.hediffSet));
        var hediffs = AccessTools.DeclaredField(typeof(HediffSet), nameof(HediffSet.hediffs));
        int index = -1;
        int end = body.Count;
        for (int i = 0; i < end; i++)
        {
            if (!body[i].Calls(ofType))
                continue;
            if (index >= 0 || i < 9 || i + 2 >= end - 5
                || body[i - 9].opcode != OpCodes.Br_S || body[i - 9].operand is not Label returnLabel
                || !body[end - 2].labels.Contains(returnLabel)
                || body[i - 4].opcode != OpCodes.Ldloc_0 || !LoadsField(i - 3, health)
                || !LoadsField(i - 2, hediffSet) || !LoadsField(i - 1, hediffs)
                || body[i].opcode != OpCodes.Call || body[i + 1].opcode != OpCodes.Call || !body[i + 1].Calls(toList)
                || body[i + 2].opcode != OpCodes.Stloc_1
                || body[end - 5].opcode != OpCodes.Ldc_I4_1 || body[end - 4].opcode != OpCodes.Stloc_3
                || body[end - 3].opcode != OpCodes.Br_S || body[end - 3].operand is not Label emptyReturn
                || !body[end - 2].labels.Contains(emptyReturn)
                || body[end - 2].opcode != OpCodes.Ldloc_3 || body[end - 1].opcode != OpCodes.Ret)
                return -1;
            if (body.Take(i + 3).Any(instruction => instruction.blocks.Count != 0))
                return -1;
            for (int j = i - 4; j <= i + 2; j++)
                if (body[j].labels.Count != 0)
                    return -1;
            if (body[i - 5].opcode.OpCodeType == OpCodeType.Prefix)
                return -1;
            index = i;
        }
        return index;

        bool LoadsField(int i, FieldInfo field) => field != null && body[i].opcode == OpCodes.Ldfld && body[i].LoadsField(field);
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var shield = __originalMethod.DeclaringType.Assembly.GetType(ShieldType);
        int index = shield == null ? -1 : FindLookup(__originalMethod, shield, body);
        replacementApplied = index >= 0 && HasRegisteredPrefix(__originalMethod) && !HasPatchedLookups(shield);
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the Sariel shield lookup is no longer compatible");
            return body;
        }

        // Preserve the snapshot on hits; a shield callback can change the live health list.
        Label makeSnapshot = generator.DefineLabel();
        body[index].labels.Add(makeSnapshot);
        body[index - 9].opcode = OpCodes.Br;
        body.InsertRange(index,
        [
            new CodeInstruction(OpCodes.Dup),
            new CodeInstruction(OpCodes.Call, KnownMiss.MakeGenericMethod(shield)),
            new CodeInstruction(OpCodes.Brfalse, makeSnapshot),
            new CodeInstruction(OpCodes.Pop),
            new CodeInstruction(OpCodes.Ldc_I4_1),
            new CodeInstruction(OpCodes.Ret),
        ]);
        return body;
    }

    private static bool IsKnownMiss<TShield>(List<Hediff> hediffs) where TShield : Hediff
    {
        if (hediffs == null || hediffs.GetType() != typeof(List<Hediff>))
            return false;
        foreach (Hediff hediff in hediffs)
            if (hediff is TShield)
                return false;
        return true;
    }

    private static MethodInfo OpenLinq(string name) => typeof(Enumerable).GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(method => method.Name == name && method.IsGenericMethodDefinition && method.GetParameters().Length == 1);

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedLookups(Type shield)
    {
        var source = typeof(List<Hediff>);
        var sourceEnumerable = typeof(IEnumerable<Hediff>);
        var result = typeof(List<>).MakeGenericType(shield);
        var resultEnumerable = typeof(IEnumerable<>).MakeGenericType(shield);
        var sourceEnumerator = typeof(List<Hediff>.Enumerator);
        var sourceEnumeratorMap = sourceEnumerator.GetInterfaceMap(typeof(IEnumerator));
        var boxedCurrent = typeof(IEnumerator).GetProperty(nameof(IEnumerator.Current)).GetMethod;
        var resultGetEnumerator = result.GetMethod(nameof(List<Hediff>.GetEnumerator), Type.EmptyTypes);
        var resultEnumerator = resultGetEnumerator.ReturnType;
        MethodBase[] lookups =
        [
            OfType.MakeGenericMethod(shield),
            ToList.MakeGenericMethod(shield),
            source.GetInterfaceMap(typeof(IEnumerable)).TargetMethods.Single(),
            source.GetInterfaceMap(sourceEnumerable).TargetMethods.Single(),
            source.GetProperty(nameof(List<Hediff>.Count)).GetMethod,
            source.GetMethod(nameof(List<Hediff>.GetEnumerator), Type.EmptyTypes),
            sourceEnumerator.GetMethod(nameof(IEnumerator.MoveNext), Type.EmptyTypes),
            sourceEnumerator.GetProperty(nameof(List<Hediff>.Enumerator.Current)).GetMethod,
            sourceEnumeratorMap.TargetMethods[Array.IndexOf(sourceEnumeratorMap.InterfaceMethods, boxedCurrent)],
            sourceEnumerator.GetMethod(nameof(IDisposable.Dispose), Type.EmptyTypes),
            result.GetConstructor([resultEnumerable]),
            resultGetEnumerator,
            resultEnumerator.GetMethod(nameof(IEnumerator.MoveNext), Type.EmptyTypes),
            resultEnumerator.GetMethod(nameof(IDisposable.Dispose), Type.EmptyTypes),
        ];
        return lookups.Any(method => method == null || HasPatches(method) || HasPatches(method.Module.ResolveMethod(method.MetadataToken)));
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] SI-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
