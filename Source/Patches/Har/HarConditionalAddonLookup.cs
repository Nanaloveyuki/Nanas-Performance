using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class HarConditionalAddonLookup
{
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const int WarningKey = 0x5B3928C0;
    private const string AssemblyName = "AlienRace";
    private const string CompType = "AlienRace.AlienPartGenerator+AlienComp";
    private const string AddonType = "AlienRace.AlienPartGenerator+BodyAddon";
    private const string CallbackName = "<RegenerateAddonGraphicsWithCondition>g__Update|46_0";
    private static readonly Guid AuditedMvid = new("d73c75f3-a94e-45ae-ac61-1266bbd0f6a7");
    private static readonly Type RuntimeType = typeof(Type).GetType();
    private static readonly MethodInfo Intersect = CloseLinq(nameof(Enumerable.Intersect), 2);
    private static readonly MethodInfo Any = CloseLinq(nameof(Enumerable.Any), 1);
    private static readonly MethodInfo Match = AccessTools.DeclaredMethod(typeof(HarConditionalAddonLookup), nameof(HasCommonCondition));
    private static bool replacementApplied;

    internal static bool HasPayload(ModContentPack har) => har.assemblies.loadedAssemblies
        .Any(assembly => assembly.GetName().Name == AssemblyName);

    internal static bool TryInstall(ModContentPack har)
    {
        string payload = "loaded Humanoid Alien Races assemblies";
        try
        {
            var assemblies = har.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == AssemblyName)
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique AlienRace assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var comp = assembly.GetType(CompType);
            var target = comp?.Assembly == assembly ? AccessTools.DeclaredMethod(comp, CallbackName, Type.EmptyTypes) : null;
            if (target == null || !target.IsPrivate || target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(void)
                || FindLookup(target, PatchProcessor.GetOriginalInstructions(target)) < 0)
                return Skip(payload, "the conditional addon callback no longer matches the audited IL");
            if (HasPatches(target) || HasPatchedLookups())
                return Skip(payload, "another mod already patches the callback or a lookup it uses");

            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(HarConditionalAddonLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] HA-04 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the conditional addon lookup: {exception}");
        }
    }

    private static int FindLookup(MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        var comp = target.DeclaringType;
        var assembly = comp.Assembly;
        var addon = assembly.GetType(AddonType);
        var props = assembly.GetType("AlienRace.AlienPawnRenderNodeProperties_BodyAddon");
        var locals = target.GetMethodBody()?.LocalVariables;
        if (target.Module.ModuleVersionId != AuditedMvid || addon?.Assembly != assembly || props?.Assembly != assembly
            || locals == null || locals.Count <= 3 || locals[3].LocalType != addon)
            return -1;

        var conditions = AccessTools.DeclaredField(addon.BaseType, "conditionTypes");
        var pending = AccessTools.DeclaredField(comp, "regenerateTypes");
        var regenerate = AccessTools.DeclaredMethod(comp, "RegenerateAddonGraphic", [props, typeof(int), typeof(int).MakeByRefType(), typeof(bool)]);
        if (conditions?.FieldType != typeof(HashSet<Type>) || conditions.IsStatic || pending?.FieldType != conditions.FieldType
            || pending.IsStatic || !pending.IsInitOnly || regenerate == null)
            return -1;

        int match = -1;
        for (int i = 0; i < body.Count; i++)
        {
            if (!body[i].Calls(Intersect))
                continue;
            if (match >= 0 || i < 4 || i + 12 >= body.Count
                || body[i - 4].opcode != OpCodes.Ldloc_3 || body[i - 3].opcode != OpCodes.Ldfld || !body[i - 3].LoadsField(conditions)
                || body[i - 2].opcode != OpCodes.Ldarg_0 || body[i - 1].opcode != OpCodes.Ldfld || !body[i - 1].LoadsField(pending)
                || body[i].opcode != OpCodes.Call || body[i + 1].opcode != OpCodes.Call || !body[i + 1].Calls(Any)
                || body[i + 2].opcode != OpCodes.Brfalse_S || body[i + 2].operand is not Label nextAddon
                || !body[i + 11].Calls(regenerate) || !body[i + 12].labels.Contains(nextAddon))
                return -1;
            for (int j = i - 4; j <= i + 1; j++)
                if (body[j].labels.Count != 0 || body[j].blocks.Count != 0)
                    return -1;
            if (i > 4 && body[i - 5].opcode.OpCodeType == OpCodeType.Prefix)
                return -1;
            match = i;
        }
        return match;
    }

    private static MethodInfo CloseLinq(string name, int parameterCount) => typeof(Enumerable)
        .GetMethods(BindingFlags.Public | BindingFlags.Static).Single(method => method.Name == name
            && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1 && method.GetParameters().Length == parameterCount)
        .MakeGenericMethod(typeof(Type));

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedLookups()
    {
        MethodInfo[] linq = [Intersect, CloseLinq(nameof(Enumerable.Intersect), 3), Any];
        if (linq.Any(method => HasPatches(method) || HasPatches(method.GetGenericMethodDefinition())))
            return true;

        var set = typeof(HashSet<Type>);
        var enumerator = typeof(HashSet<Type>.Enumerator);
        MethodBase[] collection =
        [
            set.GetConstructor([typeof(IEnumerable<Type>), typeof(IEqualityComparer<Type>)]),
            set.GetMethod("ConstructFrom", BindingFlags.Instance | BindingFlags.NonPublic, [set]),
            set.GetMethod(nameof(HashSet<Type>.UnionWith), [typeof(IEnumerable<Type>)]),
            set.GetMethod(nameof(HashSet<Type>.Remove), [typeof(Type)]),
            set.GetMethod(nameof(HashSet<Type>.Contains), [typeof(Type)]),
            set.GetProperty(nameof(HashSet<Type>.Comparer)).GetMethod,
            set.GetProperty(nameof(HashSet<Type>.Count)).GetMethod,
            set.GetInterfaceMap(typeof(IEnumerable<Type>)).TargetMethods.Single(),
            set.GetMethod(nameof(HashSet<Type>.GetEnumerator), Type.EmptyTypes),
            enumerator.GetMethod(nameof(HashSet<Type>.Enumerator.MoveNext), Type.EmptyTypes),
            enumerator.GetProperty(nameof(HashSet<Type>.Enumerator.Current)).GetMethod,
            enumerator.GetMethod(nameof(HashSet<Type>.Enumerator.Dispose), Type.EmptyTypes),
        ];
        return collection.Any(method => method == null || HasPatches(method) || HasPatches(method.Module.ResolveMethod(method.MetadataToken)));
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        int match = FindLookup(__originalMethod, body);
        replacementApplied = match >= 0 && !HasPatchedLookups();
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the conditional addon lookup is no longer compatible");
            return body;
        }

        body[match].operand = Match;
        body[match + 1].opcode = OpCodes.Nop;
        body[match + 1].operand = null;
        return body;
    }

    private static bool HasCommonCondition(HashSet<Type> conditions, HashSet<Type> pending)
    {
        if (conditions == null || pending == null || conditions.GetType() != typeof(HashSet<Type>) || pending.GetType() != typeof(HashSet<Type>)
            || !ReferenceEquals(pending.Comparer, EqualityComparer<Type>.Default))
            return conditions.Intersect(pending).Any();

        // The original copies pending first; custom Type equality need not be a pure read.
        foreach (Type type in pending)
            if (type is not null && !ReferenceEquals(type.GetType(), RuntimeType))
                return conditions.Intersect(pending).Any();

        foreach (Type type in conditions)
        {
            if (type is not null && !ReferenceEquals(type.GetType(), RuntimeType))
                return conditions.Intersect(pending).Any();
            if (pending.Contains(type))
                return true;
        }
        return false;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] HA-04 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
