using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class MiliraWingLookup
{
    internal const string PackageId = "Ancot.MiliraRace";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string TargetType = "Milira.CompFlightControl";
    private const int WarningKey = 0x5B3928B8;
    private static Func<CompProperties, BodyPartDef> readPartDef;

    internal static bool TryInstall(ModContentPack milira)
    {
        string payload = "loaded Milira assemblies";
        try
        {
            var types = milira.assemblies.loadedAssemblies.Select(assembly => assembly.GetType(TargetType))
                .OfType<Type>().Distinct().ToArray();
            if (types.Length != 1 || !types[0].IsSubclassOf(typeof(ThingComp)))
                return Skip(payload, "no unique flight component");

            Type type = types[0];
            payload = $"{type.Assembly.Location} (MVID {type.Module.ModuleVersionId})";
            var target = AccessTools.DeclaredPropertyGetter(type, "HasBodyPart");
            var predicate = AccessTools.DeclaredMethod(type, "<get_HasBodyPart>b__13_0", [typeof(BodyPartRecord)]);
            var pawn = AccessTools.DeclaredPropertyGetter(type, "Pawn");
            var props = AccessTools.DeclaredPropertyGetter(type, "Props");
            var partDef = props == null ? null : AccessTools.DeclaredField(props.ReturnType, "bodyPart");
            if (target == null || predicate == null || pawn == null || props == null || partDef?.FieldType != typeof(BodyPartDef)
                || !partDef.IsPublic || !partDef.DeclaringType.IsVisible
                || !MatchesFlightCheck(target, predicate, pawn, props, partDef, out MethodInfo any))
                return Skip(payload, "the wing check no longer matches the audited implementation");

            var partsWithDef = AccessTools.DeclaredMethod(typeof(BodyDef), nameof(BodyDef.GetPartsWithDef), [typeof(BodyPartDef)]);
            var allParts = AccessTools.PropertyGetter(typeof(BodyDef), nameof(BodyDef.AllParts));
            if (new[] { target, predicate, pawn, props, any, allParts, partsWithDef }.Any(HasPatches))
                return Skip(payload, "another mod already patches the wing lookup or a lookup it uses");

            readPartDef = CreatePartDefReader(partDef);
            var harmony = new Harmony(HarmonyId);
            var prefix = AccessTools.DeclaredMethod(typeof(MiliraWingLookup), nameof(Prefix));
            try
            {
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
            }
            catch
            {
                if (Harmony.GetPatchInfo(target)?.Prefixes.Any(patch => patch.PatchMethod == prefix) == true)
                    harmony.Unpatch(target, prefix);
                throw;
            }

            Log.Message($"[Nanas Performance] MI-01 applied to {payload}.");
            return true;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the wing lookup: {exception}");
        }
    }

    private static bool MatchesFlightCheck(MethodInfo target, MethodInfo predicate, MethodInfo pawn, MethodInfo props,
        FieldInfo partDef, out MethodInfo any)
    {
        any = null;
        if (target.IsStatic || !target.IsPrivate || target.ReturnType != typeof(bool) || target.GetParameters().Length != 0
            || predicate.IsStatic || predicate.ReturnType != typeof(bool) || pawn.IsStatic || props.IsStatic
            || pawn.ReturnType != typeof(Pawn) || !props.ReturnType.IsSubclassOf(typeof(CompProperties)) || partDef.IsStatic)
            return false;

        if (!Matches(PatchProcessor.GetOriginalInstructions(pawn),
                (OpCodes.Ldarg_0, null), (OpCodes.Ldfld, AccessTools.Field(typeof(ThingComp), nameof(ThingComp.parent))),
                (OpCodes.Isinst, typeof(Pawn)), (OpCodes.Ret, null))
            || !Matches(PatchProcessor.GetOriginalInstructions(props),
                (OpCodes.Ldarg_0, null), (OpCodes.Ldfld, AccessTools.Field(typeof(ThingComp), nameof(ThingComp.props))),
                (OpCodes.Castclass, props.ReturnType), (OpCodes.Ret, null)))
            return false;

        var check = PatchProcessor.GetOriginalInstructions(target);
        if (check.Count != 12 || check[8].operand is not MethodInfo anyMethod || anyMethod.DeclaringType != typeof(GenCollection)
            || anyMethod.Name != nameof(GenCollection.Any) || anyMethod.ReturnType != typeof(bool)
            || !anyMethod.IsStatic || !anyMethod.IsGenericMethod || anyMethod.GetGenericArguments().SingleOrDefault() != typeof(BodyPartRecord)
            || !anyMethod.GetParameters().Select(parameter => parameter.ParameterType)
                .SequenceEqual([typeof(List<BodyPartRecord>), typeof(Predicate<BodyPartRecord>)]))
            return false;

        if (!Matches(check, (OpCodes.Ldarg_0, null), (OpCodes.Call, pawn),
                (OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.RaceProps))),
                (OpCodes.Ldfld, AccessTools.Field(typeof(RaceProperties), nameof(RaceProperties.body))),
                (OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(BodyDef), nameof(BodyDef.AllParts))),
                (OpCodes.Ldarg_0, null), (OpCodes.Ldftn, predicate),
                (OpCodes.Newobj, typeof(Predicate<BodyPartRecord>).GetConstructor([typeof(object), typeof(IntPtr)])),
                (OpCodes.Call, anyMethod), (OpCodes.Ldc_I4_0, null), (OpCodes.Ceq, null), (OpCodes.Ret, null)))
            return false;

        var isMissing = PatchProcessor.GetOriginalInstructions(predicate);
        if (isMissing.Count != 15 || isMissing[5].operand is not Label mismatch || !isMissing[13].labels.Contains(mismatch)
            || isMissing[12].operand is not Label done || !isMissing[14].labels.Contains(done)
            || !Matches(isMissing, (OpCodes.Ldarg_1, null),
                (OpCodes.Ldfld, AccessTools.Field(typeof(BodyPartRecord), nameof(BodyPartRecord.def))),
                (OpCodes.Ldarg_0, null), (OpCodes.Call, props), (OpCodes.Ldfld, partDef), (OpCodes.Bne_Un_S, mismatch),
                (OpCodes.Ldarg_0, null), (OpCodes.Call, pawn), (OpCodes.Ldfld, AccessTools.Field(typeof(Pawn), nameof(Pawn.health))),
                (OpCodes.Ldfld, AccessTools.Field(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.hediffSet))),
                (OpCodes.Ldarg_1, null), (OpCodes.Callvirt, AccessTools.DeclaredMethod(typeof(HediffSet), nameof(HediffSet.PartIsMissing), [typeof(BodyPartRecord)])),
                (OpCodes.Br_S, done), (OpCodes.Ldc_I4_0, null), (OpCodes.Ret, null)))
            return false;

        any = anyMethod;
        return true;
    }

    private static bool Matches(IReadOnlyList<CodeInstruction> body, params (OpCode opcode, object operand)[] expected)
    {
        if (body.Count != expected.Length)
            return false;
        for (int i = 0; i < expected.Length; i++)
            if (body[i].opcode != expected[i].opcode || !Equals(body[i].operand, expected[i].operand) || body[i].blocks.Count != 0)
                return false;
        return true;
    }

    private static bool HasPatches(MethodBase method) => method == null || Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static Func<CompProperties, BodyPartDef> CreatePartDefReader(FieldInfo field)
    {
        var method = new DynamicMethod("ReadMiliraFlightPart", typeof(BodyPartDef), [typeof(CompProperties)], typeof(MiliraWingLookup));
        var il = method.GetILGenerator();
        Label correctType = il.DefineLabel();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Isinst, field.DeclaringType);
        il.Emit(OpCodes.Dup);
        il.Emit(OpCodes.Brtrue_S, correctType);
        il.Emit(OpCodes.Pop);
        il.Emit(OpCodes.Ldnull);
        il.Emit(OpCodes.Ret);
        il.MarkLabel(correctType);
        il.Emit(OpCodes.Ldfld, field);
        il.Emit(OpCodes.Ret);
        return method.CreateDelegate<Func<CompProperties, BodyPartDef>>();
    }

    private static bool Prefix(ThingComp __instance, ref bool __result)
    {
        if (__instance.parent is not Pawn pawn || pawn.RaceProps?.body is not BodyDef body
            || readPartDef(__instance.props) is not BodyPartDef partDef)
            return true;

        var parts = body.GetPartsWithDef(partDef);
        if (parts.Count != 0 && pawn.health?.hediffSet is not HediffSet)
            return true;

        for (int i = 0; i < parts.Count; i++)
        {
            if (!pawn.health.hediffSet.PartIsMissing(parts[i]))
                continue;
            __result = false;
            return false;
        }

        __result = true;
        return false;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] MI-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
