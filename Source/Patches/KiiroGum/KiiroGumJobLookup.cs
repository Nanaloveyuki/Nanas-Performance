using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace NanasPerformance;

internal static class KiiroGumJobLookup
{
    internal const string PackageId = "Cancelation.KiiroSchizonepetaGum";
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string AssemblyName = "KiiroSchizonepetaGum";
    private const string JobGiverType = AssemblyName + ".JobGiver_CatTakeGumWhenInjured";
    private const int WarningKey = 0x5B3928C4;
    private const int CaptureLength = 5;
    private const int DelegateReceiver = 83;
    private static readonly Guid AuditedMvid = new("4d6752ca-8d74-4ec1-94d6-36897b5ceda0");
    private static readonly int[] CaptureReads = [5, 14, 21, 25, 33, 38, 62, 65, 71, 73];
    private static readonly ConstructorInfo ObjectConstructor = typeof(object).GetConstructor(Type.EmptyTypes);
    private static readonly MethodInfo Transpiler = AccessTools.DeclaredMethod(typeof(KiiroGumJobLookup), nameof(Transpile));
    private static bool replacementApplied;

    internal static bool HasPayload(ModContentPack gum) => gum.assemblies.loadedAssemblies
        .Any(assembly => assembly.GetName().Name == AssemblyName);

    internal static bool TryInstall(ModContentPack gum)
    {
        string payload = "loaded Kiiro Schizonepeta Gum assemblies";
        try
        {
            var assemblies = gum.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == AssemblyName)
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique KiiroSchizonepetaGum assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var giver = assembly.GetType(JobGiverType);
            var target = giver?.Assembly == assembly ? AccessTools.DeclaredMethod(giver, "TryGiveJob", [typeof(Pawn)]) : null;
            var upstream = AccessTools.DeclaredMethod(typeof(ThinkNode_JobGiver), "TryGiveJob", [typeof(Pawn)]);
            if (target == null || !target.IsFamily || !target.IsVirtual || target.IsGenericMethod || target.ReturnType != typeof(Job)
                || target.GetBaseDefinition() != upstream)
                return Skip(payload, "could not locate the audited gum job override");
            if (Harmony.GetPatchInfo(target)?.Owners.Count > 0)
                return Skip(payload, "another mod already patches the gum job override");
            if (!MatchesCapture(target, PatchProcessor.GetOriginalInstructions(target)))
                return Skip(payload, "the pawn capture no longer matches the audited IL");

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
                if (Harmony.GetPatchInfo(target)?.Transpilers.Any(p => p.PatchMethod == Transpiler) == true)
                    harmony.Unpatch(target, Transpiler);
                throw;
            }

            if (replacementApplied)
                Log.Message($"[Nanas Performance] KG-01 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the gum job lookup: {exception}");
        }
    }

    private static bool MatchesCapture(MethodBase target, IReadOnlyList<CodeInstruction> body)
    {
        var methodBody = target.GetMethodBody();
        if (target.Module.ModuleVersionId != AuditedMvid || methodBody?.GetILAsByteArray()?.Length != 0x12a
            || methodBody.ExceptionHandlingClauses.Count != 0 || !methodBody.InitLocals || methodBody.LocalVariables.Count != 3
            || methodBody.LocalVariables[1].LocalType != typeof(int) || methodBody.LocalVariables[2].LocalType != typeof(Thing)
            || body.Count != 107 || body.Any(instruction => instruction.blocks.Count != 0))
            return false;

        var capture = methodBody.LocalVariables[0].LocalType;
        var fields = capture.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
        var constructor = capture.GetConstructor(Type.EmptyTypes);
        var predicate = AccessTools.DeclaredMethod(capture, "<TryGiveJob>b__0", [typeof(Thing)]);
        if (capture.DeclaringType != target.DeclaringType || capture.Name != "<>c__DisplayClass7_0" || !capture.IsSealed
            || capture.BaseType != typeof(object) || capture.TypeInitializer != null || AccessTools.DeclaredMethod(capture, "Finalize") != null
            || fields.Length != 1 || fields[0].Name != "pawn" || fields[0].FieldType != typeof(Pawn)
            || constructor == null || ObjectConstructor == null || predicate == null || predicate.IsStatic || predicate.ReturnType != typeof(bool)
            || Harmony.GetPatchInfo(constructor)?.Owners.Count > 0 || Harmony.GetPatchInfo(ObjectConstructor)?.Owners.Count > 0)
            return false;

        var ctor = PatchProcessor.GetOriginalInstructions(constructor);
        if (ctor.Count != 3 || ctor.Any(instruction => instruction.labels.Count != 0 || instruction.blocks.Count != 0)
            || ctor[0].opcode != OpCodes.Ldarg_0 || ctor[1].opcode != OpCodes.Call
            || !Equals(ctor[1].operand, ObjectConstructor) || ctor[2].opcode != OpCodes.Ret)
            return false;

        FieldInfo pawn = fields[0];
        if (body.Take(CaptureLength).Any(instruction => instruction.labels.Count != 0)
            || body[0].opcode != OpCodes.Newobj || !Equals(body[0].operand, constructor)
            || body[1].opcode != OpCodes.Stloc_0 || body[2].opcode != OpCodes.Ldloc_0 || body[3].opcode != OpCodes.Ldarg_1
            || body[4].opcode != OpCodes.Stfld || !Equals(body[4].operand, pawn)
            || body[DelegateReceiver].opcode != OpCodes.Ldloc_0 || body[DelegateReceiver].labels.Count != 0
            || body[DelegateReceiver + 1].opcode != OpCodes.Ldftn || !Equals(body[DelegateReceiver + 1].operand, predicate)
            || body[DelegateReceiver + 2].opcode != OpCodes.Newobj
            || !Equals(body[DelegateReceiver + 2].operand, typeof(Predicate<Thing>).GetConstructor([typeof(object), typeof(IntPtr)]))
            || body[93].opcode != OpCodes.Call || body[93].operand is not MethodInfo search
            || search.DeclaringType != typeof(GenClosest) || search.Name != nameof(GenClosest.ClosestThingReachable))
            return false;

        for (int i = CaptureLength; i < body.Count; i++)
        {
            var instruction = body[i];
            if (CaptureReads.Contains(i))
            {
                var fieldRead = body[i + 1];
                if (instruction.opcode != OpCodes.Ldloc_0 || body[i - 1].opcode.OpCodeType == OpCodeType.Prefix
                    || fieldRead.opcode != OpCodes.Ldfld || !Equals(fieldRead.operand, pawn) || fieldRead.labels.Count != 0)
                    return false;
                i++;
            }
            else if (i != DelegateReceiver && (Equals(instruction.operand, pawn) || UsesCaptureLocal(instruction))
                || instruction.opcode == OpCodes.Starg || instruction.opcode == OpCodes.Starg_S
                || instruction.opcode == OpCodes.Ldarga || instruction.opcode == OpCodes.Ldarga_S)
                return false;
        }
        return true;
    }

    private static bool UsesCaptureLocal(CodeInstruction instruction) => instruction.opcode == OpCodes.Ldloc_0
        || instruction.opcode == OpCodes.Stloc_0 || instruction.operand is LocalBuilder { LocalIndex: 0 };

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        var patches = Harmony.GetPatchInfo(__originalMethod);
        bool compatibleOwners = patches == null || (patches.Prefixes.Count == 0 && patches.Postfixes.Count == 0
            && patches.Finalizers.Count == 0 && patches.Transpilers.All(p => p.owner == HarmonyId && p.PatchMethod == Transpiler));
        replacementApplied = compatibleOwners && MatchesCapture(__originalMethod, body)
            && MatchesOriginal(body, PatchProcessor.GetOriginalInstructions(__originalMethod));
        if (!replacementApplied)
        {
            Skip(__originalMethod.DeclaringType.FullName, "the gum job override is no longer compatible");
            return body;
        }

        // Preserve the Pawn and every guard. The capture is only needed when the search starts.
        foreach (int i in CaptureReads)
        {
            body[i].opcode = OpCodes.Ldarg_1;
            body[i + 1].opcode = OpCodes.Nop;
            body[i + 1].operand = null;
        }
        var capture = body.GetRange(0, CaptureLength);
        body.RemoveRange(0, CaptureLength);
        body.InsertRange(DelegateReceiver - CaptureLength, capture);
        return body;
    }

    private static bool MatchesOriginal(IReadOnlyList<CodeInstruction> body, IReadOnlyList<CodeInstruction> original)
    {
        if (body.Count != original.Count)
            return false;
        for (int i = 0; i < body.Count; i++)
        {
            var actual = body[i];
            var expected = original[i];
            if (actual.opcode != expected.opcode || actual.labels.Count != expected.labels.Count)
                return false;
            if (actual.operand is Label label && expected.operand is Label expectedLabel)
            {
                int destination = TargetIndex(body, label);
                if (destination < 0 || destination != TargetIndex(original, expectedLabel))
                    return false;
            }
            else if (actual.operand is LocalBuilder local && expected.operand is LocalBuilder expectedLocal)
            {
                if (local.LocalIndex != expectedLocal.LocalIndex || local.LocalType != expectedLocal.LocalType)
                    return false;
            }
            else if (!Equals(actual.operand, expected.operand))
                return false;
        }
        return true;
    }

    private static int TargetIndex(IReadOnlyList<CodeInstruction> body, Label label)
    {
        for (int i = 0; i < body.Count; i++)
            if (body[i].labels.Contains(label))
                return i;
        return -1;
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] KG-01 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
