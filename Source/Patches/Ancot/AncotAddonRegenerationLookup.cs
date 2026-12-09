using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class AncotAddonRegenerationLookup
{
    internal const string PackageId = "Ancot.AncotLibrary";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const int WarningKey = 0x5B3928BE;
    private const string CompanionAssemblyName = "AncotLibraryHar";
    private const string HarAssemblyName = "AlienRace";
    private const string HelperType = "AncotLibraryHar.AncotPatch_AncotLibraryHarPatchSetUp+AncotPatch_AlienComp_CompRenderNodes";
    private const string CompType = "AlienRace.AlienPartGenerator+AlienComp";
    private const string PropertiesType = "AlienRace.AlienPawnRenderNodeProperties_BodyAddon";
    private const string RegenerateName = "RegenerateAddonGraphic";
    private const BindingFlags RegenerateFlags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Guid AncotMvid = new("db46fab6-1f1c-4d8d-bc5f-f144134aa03f");
    private static readonly Guid HarMvid = new("d73c75f3-a94e-45ae-ac61-1266bbd0f6a7");
    private static readonly MethodInfo GetTypeFromHandle = typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle), [typeof(RuntimeTypeHandle)]);
    private static readonly MethodInfo GetMethod = typeof(Type).GetMethod(nameof(Type.GetMethod), [typeof(string), typeof(BindingFlags)]);
    private static readonly MethodInfo MethodInfoEquality = typeof(MethodInfo).GetMethod("op_Equality", [typeof(MethodInfo), typeof(MethodInfo)]);
    private static readonly MethodInfo Invoke = typeof(MethodBase).GetMethod(nameof(MethodBase.Invoke), [typeof(object), typeof(object[])]);
    private static MethodInfo forward;
    private static bool replacementApplied;

    internal static bool HasPayloads(ModContentPack ancot, ModContentPack har)
        => ancot.assemblies.loadedAssemblies.Any(assembly => assembly.GetName().Name == CompanionAssemblyName)
            && har.assemblies.loadedAssemblies.Any(assembly => assembly.GetName().Name == HarAssemblyName);

    internal static bool TryInstall(ModContentPack ancot, ModContentPack har)
    {
        string payload = "loaded Ancot Library and HAR assemblies";
        try
        {
            var ancotAssembly = FindAssembly(ancot, CompanionAssemblyName);
            var harAssembly = FindAssembly(har, HarAssemblyName);
            if (ancotAssembly == null || harAssembly == null)
                return Skip(payload, "could not locate the unique Ancot HAR companion and AlienRace assemblies");

            payload = $"{ancotAssembly.Location} and {harAssembly.Location}";
            if (ancotAssembly.ManifestModule.ModuleVersionId != AncotMvid || harAssembly.ManifestModule.ModuleVersionId != HarMvid)
                return Skip(payload, "the assemblies do not match the audited builds");

            var comp = harAssembly.GetType(CompType);
            var props = harAssembly.GetType(PropertiesType);
            var helper = ancotAssembly.GetType(HelperType);
            if (comp?.Assembly != harAssembly || props?.Assembly != harAssembly || helper?.Assembly != ancotAssembly
                || !comp.IsClass || !props.IsClass)
                return Skip(payload, "the addon graphic types have changed");

            Type[] parameters = [props, typeof(int), typeof(int).MakeByRefType(), typeof(bool)];
            var regenerate = comp.GetMethod(RegenerateName, RegenerateFlags);
            var target = AccessTools.DeclaredMethod(helper, "CallRegenerateAddonGraphic", [comp, .. parameters]);
            if (regenerate == null || regenerate.DeclaringType != comp || !regenerate.IsPrivate || regenerate.IsVirtual
                || regenerate.IsGenericMethod || regenerate.ReturnType != typeof(void)
                || !regenerate.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameters)
                || target == null || !target.IsPublic || !target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(void))
                return Skip(payload, "the addon graphic forwarding signature has changed");

            if (HasPatches(target) || HasPatches(regenerate) || HasPatchedReflectionCalls(comp, regenerate))
                return Skip(payload, "another mod already patches the helper, the HAR target, or the reflection calls being replaced");
            if (!MatchesHelper(comp, PatchProcessor.GetOriginalInstructions(target)))
                return Skip(payload, "the addon graphic forwarding no longer matches the audited IL");

            forward = (MethodInfo)AccessTools.DeclaredMethod(typeof(AncotAddonRegenerationLookup), nameof(BindForward))
                .MakeGenericMethod(comp, props).Invoke(null, [regenerate]);
            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(AncotAddonRegenerationLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] AC-03 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the addon graphic forwarding: {exception}");
        }
    }

    private static Assembly FindAssembly(ModContentPack mod, string name) => mod.assemblies.loadedAssemblies
        .Where(assembly => assembly.GetName().Name == name).Distinct().SingleOrDefault();

    private static bool HasPatches(MethodBase method) => method != null && Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedReflectionCalls(Type comp, MethodInfo regenerate)
    {
        var getMethodImpl = comp.GetType().GetMethod("GetMethodImpl", BindingFlags.Instance | BindingFlags.NonPublic,
            [typeof(string), typeof(BindingFlags), typeof(Binder), typeof(CallingConventions), typeof(Type[]), typeof(ParameterModifier[])]);
        var invokeImpl = regenerate.GetType().GetMethod(nameof(MethodBase.Invoke),
            [typeof(object), typeof(BindingFlags), typeof(Binder), typeof(object[]), typeof(CultureInfo)]);
        return HasPatches(GetTypeFromHandle) || HasPatches(GetMethod) || HasPatches(getMethodImpl)
            || HasPatches(MethodInfoEquality) || HasPatches(Invoke) || HasPatches(invokeImpl);
    }

    private static bool MatchesHelper(Type comp, IReadOnlyList<CodeInstruction> body)
    {
        OpCode[] shape =
        [
            OpCodes.Nop, OpCodes.Ldtoken, OpCodes.Call, OpCodes.Ldstr, OpCodes.Ldc_I4_S, OpCodes.Call, OpCodes.Stloc_0,
            OpCodes.Ldloc_0, OpCodes.Ldnull, OpCodes.Call, OpCodes.Stloc_2, OpCodes.Ldloc_2, OpCodes.Brfalse_S,
            OpCodes.Nop, OpCodes.Ldstr, OpCodes.Call, OpCodes.Nop, OpCodes.Br_S, OpCodes.Ldc_I4_4, OpCodes.Newarr,
            OpCodes.Dup, OpCodes.Ldc_I4_0, OpCodes.Ldarg_1, OpCodes.Stelem_Ref,
            OpCodes.Dup, OpCodes.Ldc_I4_1, OpCodes.Ldarg_2, OpCodes.Box, OpCodes.Stelem_Ref,
            OpCodes.Dup, OpCodes.Ldc_I4_2, OpCodes.Ldarg_3, OpCodes.Ldind_I4, OpCodes.Box, OpCodes.Stelem_Ref,
            OpCodes.Dup, OpCodes.Ldc_I4_3, OpCodes.Ldarg_S, OpCodes.Box, OpCodes.Stelem_Ref,
            OpCodes.Stloc_1, OpCodes.Ldloc_0, OpCodes.Ldarg_0, OpCodes.Ldloc_1, OpCodes.Callvirt, OpCodes.Pop,
            OpCodes.Ldarg_3, OpCodes.Ldloc_1, OpCodes.Ldc_I4_2, OpCodes.Ldelem_Ref, OpCodes.Unbox_Any, OpCodes.Stind_I4, OpCodes.Ret,
        ];
        return body.Select(instruction => instruction.opcode).SequenceEqual(shape)
            && body.All(instruction => instruction.blocks.Count == 0) && body.Sum(instruction => instruction.labels.Count) == 2
            && Equals(body[1].operand, comp) && body[2].Calls(GetTypeFromHandle) && Equals(body[3].operand, RegenerateName)
            && body[4].LoadsConstant((long)RegenerateFlags) && body[5].Calls(GetMethod) && body[9].Calls(MethodInfoEquality)
            && BranchesTo(12, 18) && BranchesTo(17, 52) && Equals(body[19].operand, typeof(object))
            && Equals(body[27].operand, typeof(int)) && Equals(body[33].operand, typeof(int))
            && body[37].IsLdarg(4) && Equals(body[38].operand, typeof(bool)) && body[44].Calls(Invoke)
            && Equals(body[50].operand, typeof(int));

        bool BranchesTo(int from, int to) => body[from].operand is Label label && body[to].labels.Contains(label);
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var comp = __originalMethod.GetParameters()[0].ParameterType;
        replacementApplied = forward != null && MatchesHelper(comp, body);
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the addon graphic forwarding is no longer compatible");
            return body;
        }

        // A null receiver still takes the original reflection error path.
        var original = generator.DefineLabel();
        body[0].labels.Add(original);
        body.InsertRange(0,
        [
            new(OpCodes.Ldarg_0), new(OpCodes.Brfalse_S, original),
            new(OpCodes.Ldarg_0), new(OpCodes.Ldarg_1), new(OpCodes.Ldarg_2), new(OpCodes.Ldarg_3),
            new(OpCodes.Ldarg_S, (byte)4), new(OpCodes.Call, forward), new(OpCodes.Ret),
        ]);
        return body;
    }

    private static MethodInfo BindForward<TComp, TProps>(MethodInfo target) where TComp : class where TProps : class
    {
        Forwarder<TComp, TProps>.Regenerate = target.CreateDelegate<Forwarder<TComp, TProps>.RegenerateDelegate>();
        return AccessTools.DeclaredMethod(typeof(Forwarder<TComp, TProps>), nameof(Forwarder<TComp, TProps>.Call));
    }

    private static class Forwarder<TComp, TProps> where TComp : class where TProps : class
    {
        internal delegate void RegenerateDelegate(TComp comp, TProps props, int addonIndex, ref int sharedIndex, bool force);
        internal static RegenerateDelegate Regenerate;

        internal static void Call(TComp comp, TProps props, int addonIndex, ref int sharedIndex, bool force)
        {
            // Invoke only copies its ref argument back after the target returns.
            int value = sharedIndex;
            try
            {
                Regenerate(comp, props, addonIndex, ref value, force);
            }
            catch (Exception exception)
            {
                throw new TargetInvocationException(exception);
            }
            sharedIndex = value;
        }
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] AC-03 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
