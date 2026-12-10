using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class ToddlersCarriedTickGate
{
    internal const string PackageId = "isle.toddlersaddon";
    internal const string RtePackageId = "cj.RimtalkToddlersExpansion.continue";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string AddonAssembly = "ToddlersAddon";
    private const string RteAssembly = "RimTalk_ToddlersExpansion";
    private const string AddonPrefix = "isle.toddlersaddon.";
    private const string RtePrefix = "RimTalk_ToddlersExpansion.Integration.Toddlers.";
    private const int WarningKey = 0x5B3928C5;
    private const int SleepInterval = 100;
    private static readonly Guid AddonMvid = new("be24bd00-033d-48c4-b6e9-6904d29abf0c");
    private static readonly Guid RteMvid = new("2cfb975d-6f54-419c-b0a8-ba2ef0981840");
    private static readonly MethodInfo TicksGameGetter = AccessTools.PropertyGetter(typeof(TickManager), nameof(TickManager.TicksGame));
    private static readonly MethodInfo Transpiler = AccessTools.DeclaredMethod(typeof(ToddlersCarriedTickGate), nameof(Transpile));
    private static readonly MethodInfo CarryGate = AccessTools.DeclaredMethod(typeof(ToddlersCarriedTickGate), nameof(HasActiveRelations));
    private static Func<bool> hasActiveRelations;
    private static bool replacementApplied;

    internal static bool HasPayloads(ModContentPack addon, ModContentPack rte) => FindPayload(addon, AddonAssembly) != null
        && FindPayload(rte, RteAssembly) != null;

    internal static bool TryInstall(ModContentPack addon, ModContentPack rte)
    {
        string payload = "loaded toddler assemblies";
        try
        {
            var addonAssembly = FindPayload(addon, AddonAssembly);
            var rteAssembly = FindPayload(rte, RteAssembly);
            if (addonAssembly == null || rteAssembly == null)
                return Skip(payload, "could not locate both toddler assemblies");

            payload = $"{addonAssembly.Location} (MVID {addonAssembly.ManifestModule.ModuleVersionId}) and "
                + $"{rteAssembly.Location} (MVID {rteAssembly.ManifestModule.ModuleVersionId})";
            if (addonAssembly.ManifestModule.ModuleVersionId != AddonMvid || rteAssembly.ManifestModule.ModuleVersionId != RteMvid)
                return Skip(payload, "the assemblies do not match the audited builds");

            var sleepUtility = addonAssembly.GetType(AddonPrefix + "CarriedSleepUtility");
            var runtime = addonAssembly.GetType(AddonPrefix + "WantToBeHeldRuntime");
            var carryUtility = rteAssembly.GetType(RtePrefix + "ToddlerCarryingUtility");
            var tracker = rteAssembly.GetType(RtePrefix + "ToddlerCarryingTracker");
            var target = Method(sleepUtility, "TickZzz", typeof(void));
            var resolve = Method(runtime, "Resolve", typeof(void));
            var runtimeCarry = Method(runtime, "IsBeingCarried", typeof(bool), typeof(Pawn));
            var carry = Method(carryUtility, "IsBeingCarried", typeof(bool), typeof(Pawn));
            var active = tracker == null ? null : AccessTools.PropertyGetter(tracker, "HasActiveRelations");
            var delegateField = runtime == null ? null : AccessTools.DeclaredField(runtime, "dIsBeingCarried");
            if (target?.IsStatic != true
                || active?.IsStatic != true || active.ReturnType != typeof(bool)
                || delegateField?.IsStatic != true || delegateField.FieldType != typeof(Func<Pawn, bool>)
                || !Unpatched(target, resolve, runtimeCarry, carry, active,
                    Method(sleepUtility, "IsInSleepJob", typeof(bool), typeof(Pawn)),
                    Method(sleepUtility, "IsBeingCarried", typeof(bool), typeof(Pawn)),
                    Method(carryUtility, "GetCarrier", typeof(Pawn), typeof(Pawn)),
                    Method(tracker, "GetCarrier", typeof(Pawn), typeof(Pawn)),
                    AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.CurJobDef)),
                    AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.CurJob)),
                    AccessTools.PropertyGetter(typeof(Find), nameof(Find.Maps)),
                    AccessTools.PropertyGetter(typeof(Current), nameof(Current.Game)),
                    AccessTools.PropertyGetter(typeof(Game), nameof(Game.Maps)),
                    AccessTools.PropertyGetter(typeof(MapPawns), nameof(MapPawns.AllPawnsSpawned)))
                || !FindScan(PatchProcessor.GetOriginalInstructions(target), target, out _, out _))
                return Skip(payload, "the sleep or carrying entry points are not compatible");

            if (delegateField.GetValue(null) == null)
            {
                if (AccessTools.TypeByName(carryUtility.FullName) != carryUtility || !MatchesResolver(carryUtility))
                    return Skip(payload, "the original carrying resolver would not bind the audited types");

                // Finish the original lazy binding at startup without querying a pawn.
                runtimeCarry.CreateDelegate<Func<Pawn, bool>>()(null);
            }

            if (delegateField.GetValue(null) is not Func<Pawn, bool> bound || bound.Target != null || bound.Method != carry)
                return Skip(payload, "the addon did not bind the audited carrying method");

            hasActiveRelations = active.CreateDelegate<Func<bool>>();
            var harmony = new Harmony(HarmonyId);
            replacementApplied = false;
            try
            {
                harmony.Patch(target, transpiler: new HarmonyMethod(Transpiler) { priority = Priority.Last });
                if (!replacementApplied)
                    harmony.Unpatch(target, Transpiler);
            }
            catch
            {
                if (Harmony.GetPatchInfo(target)?.Transpilers.Any(patch => patch.PatchMethod == Transpiler) == true)
                    harmony.Unpatch(target, Transpiler);
                throw;
            }

            if (replacementApplied)
                Log.Message($"[Nanas Performance] TA-01 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the carried sleep gate: {exception}");
        }
    }

    private static Assembly FindPayload(ModContentPack pack, string name)
    {
        var assemblies = pack?.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == name)
            .Distinct().Take(2).ToArray();
        return assemblies?.Length == 1 ? assemblies[0] : null;
    }

    private static MethodInfo Method(Type type, string name, Type result, params Type[] parameters)
    {
        var method = type == null ? null : AccessTools.DeclaredMethod(type, name, parameters);
        return method?.ReturnType == result ? method : null;
    }

    private static bool MatchesResolver(Type utility) => new[]
    {
        Method(utility, "CanCarryToddler", typeof(bool), typeof(Pawn), typeof(Pawn), typeof(bool), typeof(bool)),
        Method(utility, "TryMountToddler", typeof(bool), typeof(Pawn), typeof(Pawn)),
        Method(utility, "GetCarrier", typeof(Pawn), typeof(Pawn)),
        Method(utility, "GetCarriedToddlerCount", typeof(int), typeof(Pawn)),
        Method(utility, "DismountToddler", typeof(bool), typeof(Pawn)),
        Method(utility, "TryGetCarriedToddlersNoAlloc", typeof(bool), typeof(Pawn), typeof(List<Pawn>).MakeByRefType())
    }.All(method => method?.IsStatic == true && !method.ContainsGenericParameters);

    private static bool Unpatched(params MethodBase[] methods) => methods.All(method => method != null
        && Harmony.GetPatchInfo(method)?.Owners.Count is not > 0);

    private static bool HasActiveRelations() => hasActiveRelations == null || hasActiveRelations();

    private static bool FindScan(IReadOnlyList<CodeInstruction> body, MethodBase target, out int index, out Label done)
    {
        index = -1;
        done = default;
        var methodBody = target.GetMethodBody();
        if (methodBody?.GetILAsByteArray()?.Length != 0x12a || methodBody.ExceptionHandlingClauses.Count != 0
            || TicksGameGetter == null || body.Count == 0 || body[^1].opcode != OpCodes.Ret)
            return false;

        for (int i = 1; i + 11 < body.Count; i++)
        {
            if (body[i].opcode != OpCodes.Ldc_I4_S || !Equals(body[i].operand, (sbyte)SleepInterval)
                || !Equals(body[i - 1].operand, TicksGameGetter) || body[i + 1].opcode != OpCodes.Rem)
                continue;
            var scan = body[i + 9];
            var cadence = body[i + 6];
            if (index >= 0 || (cadence.opcode != OpCodes.Brfalse_S && cadence.opcode != OpCodes.Brfalse)
                || cadence.operand is not Label scanLabel || !scan.labels.Contains(scanLabel)
                || body[i + 8].opcode != OpCodes.Br || body[i + 8].operand is not Label returnLabel
                || !body[^1].labels.Contains(returnLabel) || scan.opcode != OpCodes.Ldc_I4_0 || scan.blocks.Count != 0
                || body[i + 10].opcode != OpCodes.Stloc_3)
                return false;
            index = i + 9;
            done = returnLabel;
        }
        return index >= 0;
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var patches = Harmony.GetPatchInfo(__originalMethod);
        bool compatible = patches == null || (patches.Prefixes.Count == 0 && patches.Postfixes.Count == 0 && patches.Finalizers.Count == 0
            && patches.Transpilers.All(patch => patch.owner == HarmonyId && patch.PatchMethod == Transpiler));
        replacementApplied = false;
        if (!compatible || __originalMethod.Module.ModuleVersionId != AddonMvid
            || !FindScan(body, __originalMethod, out int scan, out Label done))
        {
            Skip(__originalMethod.DeclaringType.FullName, "the carried sleep scan is no longer compatible");
            return body;
        }

        // The existing cadence exits stay ahead of the tracker read.
        var first = new CodeInstruction(OpCodes.Call, CarryGate);
        first.labels.AddRange(body[scan].labels);
        body[scan].labels.Clear();
        body.InsertRange(scan, new[]
        {
            first,
            new CodeInstruction(OpCodes.Brfalse, done)
        });
        replacementApplied = true;
        return body;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] TA-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
