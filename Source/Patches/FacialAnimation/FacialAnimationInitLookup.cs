using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace NanasPerformance;

internal static class FacialAnimationInitLookup
{
    private const string HarmonyId = "Nanaloveyuki.NanasPerformance";
    private const string AssemblyName = "FacialAnimation";
    private const string ConstantJob = "ConstantJob";
    private const int WarningKey = 0x5B3928C2;
    private static readonly Guid AuditedMvid = new("bac52dbf-6824-413b-9b97-7d898faae3fd");
    private static readonly MethodInfo Range = AccessTools.DeclaredMethod(typeof(Rand), nameof(Rand.Range), [typeof(int), typeof(int)]);
    private static bool replacementApplied;

    private sealed record Shape(Type Definition, Type Animation, FieldInfo Race, FieldInfo Job, FieldInfo JobName,
        FieldInfo Jobs, FieldInfo Min, FieldInfo Max, FieldInfo ConstantPredicate, MethodInfo Factory, MethodInfo ConstantMatch,
        MethodInfo JobMatch, MethodInfo IsSame, MethodInfo Select, MethodInfo Where, MethodInfo AllDefs,
        MethodInfo AddRange, ConstructorInfo Constructor, MethodInfo Reset);

    private readonly record struct Sites(int Source, int Select, int Constant, int Job);

    internal static bool TryInstall(ModContentPack facialAnimation)
    {
        string payload = "loaded Facial Animation assemblies";
        try
        {
            var assemblies = facialAnimation.assemblies.loadedAssemblies.Where(assembly => assembly.GetName().Name == AssemblyName)
                .Distinct().ToArray();
            if (assemblies.Length != 1)
                return Skip(payload, "could not locate a unique FacialAnimation assembly");

            var assembly = assemblies[0];
            payload = $"{assembly.Location} (MVID {assembly.ManifestModule.ModuleVersionId})";
            if (assembly.ManifestModule.ModuleVersionId != AuditedMvid)
                return Skip(payload, "the assembly does not match the audited build");

            var helper = assembly.GetType("FacialAnimation.FAHelper");
            var animation = assembly.GetType("FacialAnimation.FaceAnimation");
            var definition = assembly.GetType("FacialAnimation.FaceAnimationDef");
            if (helper?.Assembly != assembly || animation?.Assembly != assembly || definition?.Assembly != assembly)
                return Skip(payload, "the animation initialization types have changed");

            var list = typeof(List<>).MakeGenericType(animation);
            var dictionary = typeof(Dictionary<,>).MakeGenericType(typeof(string), list);
            var target = AccessTools.DeclaredMethod(helper, "CreateAnimationDict", [typeof(Pawn), typeof(int), dictionary.MakeByRefType()]);
            if (target?.IsPublic != true || !target.IsStatic || target.IsGenericMethod || target.ReturnType != typeof(void)
                || !target.GetParameters()[2].IsOut)
                return Skip(payload, "the animation initialization signature has changed");
            var shape = ReadShape(target);
            if (shape == null || FindSites(shape, PatchProcessor.GetOriginalInstructions(target)) == null)
                return Skip(payload, "the animation queries no longer match the audited IL");
            if (HasPatches(target) || HasPatchedCalls(shape))
                return Skip(payload, "another mod already patches animation initialization or a lookup it uses");

            var harmony = new Harmony(HarmonyId);
            var transpiler = AccessTools.DeclaredMethod(typeof(FacialAnimationInitLookup), nameof(Transpile));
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
                Log.Message($"[Nanas Performance] FA-03 applied to {payload}.");
            return replacementApplied;
        }
        catch (Exception exception)
        {
            return Skip(payload, $"could not install the animation initialization lookup: {exception}");
        }
    }

    private static Shape ReadShape(MethodBase target)
    {
        if (target.Module.ModuleVersionId != AuditedMvid)
            return null;
        var helper = target.DeclaringType;
        var assembly = helper.Assembly;
        var animation = assembly.GetType("FacialAnimation.FaceAnimation");
        var definition = assembly.GetType("FacialAnimation.FaceAnimationDef");
        var outer = helper.GetNestedType("<>c__DisplayClass5_0", BindingFlags.NonPublic);
        var inner = helper.GetNestedType("<>c__DisplayClass5_1", BindingFlags.NonPublic);
        var locals = target.GetMethodBody()?.LocalVariables;
        var defSource = typeof(IEnumerable<>).MakeGenericType(definition);
        var animations = typeof(IEnumerable<>).MakeGenericType(animation);
        if (outer == null || inner == null || locals?.Count != 10 || locals[0].LocalType != outer || locals[1].LocalType != animations
            || locals[7].LocalType != typeof(Func<,>).MakeGenericType(animation, typeof(bool)) || locals[8].LocalType != inner
            || !definition.IsSubclassOf(typeof(Def)) || animation.TypeInitializer != null
            || AccessTools.DeclaredMethod(animation, "Finalize", Type.EmptyTypes) != null)
            return null;

        var tick = InstanceField(outer, "initialTick", typeof(int));
        var race = InstanceField(outer, "raceNameFilter", typeof(string));
        var capture = InstanceField(inner, "CS$<>8__locals1", outer);
        var job = InstanceField(inner, "jobDef", typeof(JobDef));
        var jobName = AccessTools.DeclaredField(typeof(Def), nameof(Def.defName));
        var jobList = InstanceField(definition, "targetJobs", typeof(List<string>));
        var defRace = InstanceField(definition, "raceName", typeof(string));
        var min = InstanceField(definition, "roopIntervalMin", typeof(int));
        var max = InstanceField(definition, "roopIntervalMax", typeof(int));
        var animDef = InstanceField(animation, "animationDef", definition);
        var start = InstanceField(animation, "startTick", typeof(int));
        var constantPredicate = InstanceField(outer, "<>9__2", locals[7].LocalType);
        FieldInfo[] fields = [tick, race, capture, job, jobName, jobList, defRace, min, max, animDef, start, constantPredicate];
        if (fields.Any(field => field == null))
            return null;

        var constructor = animation.GetConstructor([definition, typeof(int)]);
        var reset = AccessTools.DeclaredMethod(animation, "Reset", [typeof(int)]);
        var isSame = AccessTools.DeclaredMethod(definition, "IsSame", [typeof(string), typeof(string)]);
        var factory = AccessTools.DeclaredMethod(outer, "<CreateAnimationDict>b__0", [definition]);
        var constantMatch = AccessTools.DeclaredMethod(outer, "<CreateAnimationDict>b__2", [animation]);
        var jobMatch = AccessTools.DeclaredMethod(inner, "<CreateAnimationDict>b__3", [animation]);
        if (constructor == null || reset?.ReturnType != typeof(void) || reset.IsStatic || reset.IsVirtual
            || isSame?.ReturnType != typeof(bool) || isSame.IsStatic || isSame.IsVirtual || factory?.ReturnType != animation
            || factory.IsStatic || constantMatch?.ReturnType != typeof(bool) || constantMatch.IsStatic
            || jobMatch?.ReturnType != typeof(bool) || jobMatch.IsStatic)
            return null;

        var select = CloseLinq(nameof(Enumerable.Select), [definition, animation], defSource, typeof(Func<,>).MakeGenericType(definition, animation));
        var where = CloseLinq(nameof(Enumerable.Where), [animation], animations, locals[7].LocalType);
        var allDefs = typeof(DefDatabase<>).MakeGenericType(definition).GetProperty(nameof(DefDatabase<Def>.AllDefs)).GetMethod;
        var addRange = typeof(List<>).MakeGenericType(animation).GetMethod(nameof(List<Def>.AddRange), [animations]);
        if (select?.ReturnType != animations || where?.ReturnType != animations || allDefs?.ReturnType != defSource
            || addRange?.ReturnType != typeof(void))
            return null;

        if (!MatchesBody(factory, (OpCodes.Ldarg_1, null), (OpCodes.Ldarg_0, null), (OpCodes.Ldfld, tick),
                (OpCodes.Newobj, constructor), (OpCodes.Ret, null))
            || !MatchesBody(constantMatch, (OpCodes.Ldarg_1, null), (OpCodes.Ldfld, animDef), (OpCodes.Ldstr, ConstantJob),
                (OpCodes.Ldarg_0, null), (OpCodes.Ldfld, race), (OpCodes.Callvirt, isSame), (OpCodes.Ret, null))
            || !MatchesBody(jobMatch, (OpCodes.Ldarg_1, null), (OpCodes.Ldfld, animDef), (OpCodes.Ldarg_0, null),
                (OpCodes.Ldfld, job), (OpCodes.Ldfld, jobName), (OpCodes.Ldarg_0, null), (OpCodes.Ldfld, capture),
                (OpCodes.Ldfld, race), (OpCodes.Callvirt, isSame), (OpCodes.Ret, null))
            || !MatchesBody(constructor, (OpCodes.Ldarg_0, null), (OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)),
                (OpCodes.Ldarg_0, null), (OpCodes.Ldarg_2, null), (OpCodes.Stfld, start), (OpCodes.Ldarg_0, null),
                (OpCodes.Ldarg_1, null), (OpCodes.Stfld, animDef), (OpCodes.Ldarg_0, null), (OpCodes.Ldarg_2, null),
                (OpCodes.Call, reset), (OpCodes.Ret, null))
            || !MatchesBody(reset, (OpCodes.Ldarg_0, null), (OpCodes.Ldarg_1, null), (OpCodes.Ldarg_0, null),
                (OpCodes.Ldfld, animDef), (OpCodes.Ldfld, min), (OpCodes.Ldarg_0, null), (OpCodes.Ldfld, animDef),
                (OpCodes.Ldfld, max), (OpCodes.Call, Range), (OpCodes.Add, null), (OpCodes.Stfld, start), (OpCodes.Ret, null))
            || !MatchesComparison(isSame, defRace, jobList))
            return null;

        return new Shape(definition, animation, race, job, jobName, jobList, min, max, constantPredicate, factory, constantMatch,
            jobMatch, isSame, select, where, allDefs, addRange, constructor, reset);
    }

    private static FieldInfo InstanceField(Type type, string name, Type fieldType)
    {
        var field = AccessTools.DeclaredField(type, name);
        return field?.FieldType == fieldType && !field.IsStatic ? field : null;
    }

    private static bool MatchesComparison(MethodInfo match, FieldInfo race, FieldInfo jobs)
    {
        var body = PatchProcessor.GetOriginalInstructions(match);
        return body.Count == 17 && body.All(instruction => instruction.blocks.Count == 0)
            && Segment(body, 0, (OpCodes.Ldarg_1, null), (OpCodes.Call, typeof(string).GetMethod(nameof(string.IsNullOrEmpty), [typeof(string)])))
            && BranchesTo(body, 2, OpCodes.Brfalse_S, 5)
            && Segment(body, 3, (OpCodes.Ldc_I4_0, null), (OpCodes.Ret, null), (OpCodes.Ldarg_0, null),
                (OpCodes.Ldfld, race), (OpCodes.Ldarg_2, null), (OpCodes.Call, typeof(string).GetMethod("op_Inequality", [typeof(string), typeof(string)])))
            && BranchesTo(body, 9, OpCodes.Brfalse_S, 12)
            && Segment(body, 10, (OpCodes.Ldc_I4_0, null), (OpCodes.Ret, null), (OpCodes.Ldarg_0, null),
                (OpCodes.Ldfld, jobs), (OpCodes.Ldarg_1, null), (OpCodes.Callvirt, typeof(List<string>).GetMethod(nameof(List<string>.Contains), [typeof(string)])),
                (OpCodes.Ret, null));
    }

    private static bool MatchesBody(MethodBase method, params (OpCode Code, object Operand)[] expected)
    {
        var body = PatchProcessor.GetOriginalInstructions(method);
        return body.Count == expected.Length && body.All(instruction => instruction.labels.Count == 0 && instruction.blocks.Count == 0)
            && Segment(body, 0, expected);
    }

    private static bool Segment(IReadOnlyList<CodeInstruction> body, int start, params (OpCode Code, object Operand)[] expected)
    {
        if (start < 0 || start + expected.Length > body.Count)
            return false;
        for (int i = 0; i < expected.Length; i++)
            if (body[start + i].opcode != expected[i].Code || !Equals(body[start + i].operand, expected[i].Operand))
                return false;
        return true;
    }

    private static bool BranchesTo(IReadOnlyList<CodeInstruction> body, int from, OpCode branch, int destination)
        => body[from].opcode == branch && body[from].operand is Label label && body[destination].labels.Contains(label);

    private static Sites? FindSites(Shape shape, IReadOnlyList<CodeInstruction> body)
    {
        var defReads = MatchesCalls(body, shape.AllDefs);
        var selectCalls = MatchesCalls(body, shape.Select);
        var filters = MatchesCalls(body, shape.Where);
        if (defReads.Length != 2 || selectCalls.Length != 1 || filters.Length != 2)
            return null;
        int source = defReads[0];
        int select = selectCalls[0];
        int constant = filters[0];
        int job = filters[1];
        var factoryConstructor = typeof(Func<,>).MakeGenericType(shape.Definition, shape.Animation).GetConstructor([typeof(object), typeof(IntPtr)]);
        var predicateConstructor = typeof(Func<,>).MakeGenericType(shape.Animation, typeof(bool)).GetConstructor([typeof(object), typeof(IntPtr)]);
        if (source + 4 != select || defReads[1] != select + 2 || defReads[1] >= constant
            || !Segment(body, source, (OpCodes.Call, shape.AllDefs), (OpCodes.Ldloc_0, null), (OpCodes.Ldftn, shape.Factory),
                (OpCodes.Newobj, factoryConstructor), (OpCodes.Call, shape.Select), (OpCodes.Stloc_1, null))
            || !Segment(body, constant - 14, (OpCodes.Ldloc_1, null), (OpCodes.Ldloc_0, null),
                (OpCodes.Ldfld, shape.ConstantPredicate), (OpCodes.Dup, null))
            || !BranchesTo(body, constant - 10, OpCodes.Brtrue_S, constant)
            || !Segment(body, constant - 9, (OpCodes.Pop, null), (OpCodes.Ldloc_0, null), (OpCodes.Ldloc_0, null),
                (OpCodes.Ldftn, shape.ConstantMatch), (OpCodes.Newobj, predicateConstructor), (OpCodes.Dup, null))
            || !ReadsLocal(body[constant - 3], OpCodes.Stloc_S, 7)
            || !Segment(body, constant - 2, (OpCodes.Stfld, shape.ConstantPredicate))
            || !ReadsLocal(body[constant - 1], OpCodes.Ldloc_S, 7)
            || !Segment(body, constant, (OpCodes.Call, shape.Where), (OpCodes.Callvirt, shape.AddRange))
            || !Segment(body, job - 4, (OpCodes.Ldloc_1, null)) || !ReadsLocal(body[job - 3], OpCodes.Ldloc_S, 8)
            || !Segment(body, job - 2, (OpCodes.Ldftn, shape.JobMatch), (OpCodes.Newobj, predicateConstructor),
                (OpCodes.Call, shape.Where), (OpCodes.Callvirt, shape.AddRange))
            || !CleanRegion(body, source, select) || !CleanRegion(body, constant - 14, constant + 1, constant)
            || !CleanRegion(body, job - 4, job + 1) || body[constant].labels.Count != 1)
            return null;
        return new Sites(source, select, constant, job);
    }

    private static int[] MatchesCalls(IReadOnlyList<CodeInstruction> body, MethodInfo method)
        => Enumerable.Range(0, body.Count).Where(index => body[index].Calls(method)).ToArray();

    private static bool ReadsLocal(CodeInstruction instruction, OpCode opcode, int index)
        => instruction.opcode == opcode && instruction.operand is LocalBuilder local && local.LocalIndex == index;

    private static bool CleanRegion(IReadOnlyList<CodeInstruction> body, int start, int end, int labelled = -1)
    {
        if (start > 0 && body[start - 1].opcode.OpCodeType == OpCodeType.Prefix)
            return false;
        for (int i = start; i <= end; i++)
            if (body[i].blocks.Count != 0 || (i != labelled && body[i].labels.Count != 0))
                return false;
        return true;
    }

    private static MethodInfo CloseLinq(string name, Type[] generic, params Type[] parameters) => typeof(Enumerable).GetMethods()
        .Where(method => method.Name == name && method.IsStatic && method.IsGenericMethodDefinition
            && method.GetGenericArguments().Length == generic.Length && method.GetParameters().Length == parameters.Length)
        .Select(method => method.MakeGenericMethod(generic))
        .SingleOrDefault(method => method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameters));

    private static bool HasPatches(MethodBase method) => Harmony.GetPatchInfo(method)?.Owners.Count > 0;

    private static bool HasPatchedCalls(Shape shape)
    {
        var source = typeof(List<>).MakeGenericType(shape.Definition);
        var enumerator = source.GetMethod(nameof(List<Def>.GetEnumerator), Type.EmptyTypes);
        var stringList = typeof(List<string>);
        MethodBase[] involved =
        [
            shape.Factory, shape.ConstantMatch, shape.JobMatch, shape.IsSame, shape.Reset, shape.Constructor,
            shape.AllDefs, shape.Select, shape.Where, shape.AddRange, typeof(object).GetConstructor(Type.EmptyTypes),
            Range, typeof(Rand).GetProperty(nameof(Rand.Int)).GetMethod,
            typeof(string).GetMethod(nameof(string.IsNullOrEmpty), [typeof(string)]),
            typeof(string).GetMethod("op_Inequality", [typeof(string), typeof(string)]),
            stringList.GetMethod(nameof(List<string>.Contains), [typeof(string)]),
            stringList.GetMethod(nameof(List<string>.IndexOf), [typeof(string)]),
            enumerator, source.GetProperty(nameof(List<Def>.Count)).GetMethod,
            source.GetInterfaceMap(typeof(IEnumerable<>).MakeGenericType(shape.Definition)).TargetMethods.Single(),
            enumerator.ReturnType.GetMethod("MoveNext", Type.EmptyTypes),
            enumerator.ReturnType.GetProperty("Current").GetMethod,
            enumerator.ReturnType.GetMethod(nameof(IDisposable.Dispose), Type.EmptyTypes),
        ];
        return involved.Any(method => method == null || HasPatches(method)
            || ((method.IsGenericMethod || method.DeclaringType.IsGenericType) && HasPatches(method.Module.ResolveMethod(method.MetadataToken))));
    }

    private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase __originalMethod)
    {
        var body = instructions.ToList();
        replacementApplied = false;
        var shape = ReadShape(__originalMethod);
        var sites = shape == null ? null : FindSites(shape, body);
        if (sites is not { } match || HasPatchedCalls(shape))
        {
            Skip(__originalMethod.DeclaringType.FullName, "the animation queries are no longer compatible");
            return body;
        }

        var widened = WidenedBranches(body, match);
        if (widened == null)
        {
            Skip(__originalMethod.DeclaringType.FullName, "an animation query branch is no longer compatible");
            return body;
        }
        var typed = typeof(Query<,>).MakeGenericType(shape.Definition, shape.Animation);
        typed.GetMethod(nameof(Query<Def, object>.Bind), BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, [shape.IsSame, shape.Jobs, shape.Min, shape.Max]);
        var query = typed.GetMethod(nameof(Query<Def, object>.Filter), BindingFlags.Static | BindingFlags.NonPublic);
        var definitions = generator.DeclareLocal(shape.AllDefs.ReturnType);
        var factory = generator.DeclareLocal(shape.Select.GetParameters()[1].ParameterType);

        foreach (var (index, opcode) in widened)
            body[index].opcode = opcode;
        InjectWhere(match.Job, new CodeInstruction(OpCodes.Ldloc_S, body[match.Job - 3].operand),
            new CodeInstruction(OpCodes.Ldfld, shape.Job), new CodeInstruction(OpCodes.Ldfld, shape.JobName));
        InjectWhere(match.Constant, new CodeInstruction(OpCodes.Ldstr, ConstantJob));
        body.InsertRange(match.Select, [new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, factory)]);
        body.InsertRange(match.Source + 1, [new CodeInstruction(OpCodes.Dup), new CodeInstruction(OpCodes.Stloc, definitions)]);
        replacementApplied = true;
        return body;

        void InjectWhere(int index, params CodeInstruction[] job)
        {
            var loadSource = new CodeInstruction(OpCodes.Ldloc, definitions);
            loadSource.labels.AddRange(body[index].labels);
            body[index].labels.Clear();
            body[index].operand = query;
            body.InsertRange(index, [loadSource, new CodeInstruction(OpCodes.Ldloc, factory), ..job,
                new CodeInstruction(OpCodes.Ldloc_0), new CodeInstruction(OpCodes.Ldfld, shape.Race)]);
        }
    }

    private static List<(int Index, OpCode Opcode)> WidenedBranches(IReadOnlyList<CodeInstruction> body, Sites sites)
    {
        var positions = new Dictionary<Label, int>();
        for (int i = 0; i < body.Count; i++)
            foreach (Label label in body[i].labels)
                positions.Add(label, i);

        int[] insertions = [sites.Source + 1, sites.Select, sites.Constant, sites.Job];
        var widened = new List<(int, OpCode)>();
        for (int i = 0; i < body.Count; i++)
        {
            if (body[i].opcode.OperandType != OperandType.ShortInlineBrTarget)
                continue;
            if (body[i].operand is not Label label || !positions.TryGetValue(label, out int destination))
                return null;
            if (!insertions.Any(index => Math.Min(i, destination) < index && index <= Math.Max(i, destination)))
                continue;
            var code = body[i].opcode;
            if (code == OpCodes.Br_S)
                widened.Add((i, OpCodes.Br));
            else if (code == OpCodes.Brtrue_S)
                widened.Add((i, OpCodes.Brtrue));
            else if (code == OpCodes.Brfalse_S)
                widened.Add((i, OpCodes.Brfalse));
            else if (code == OpCodes.Leave_S)
                widened.Add((i, OpCodes.Leave));
            else
                return null;
        }
        return widened;
    }

    private static class Query<TDefinition, TAnimation> where TDefinition : Def where TAnimation : class
    {
        private readonly record struct Inputs(List<string> Jobs, int Min, int Max);
        private static Func<TDefinition, string, string, bool> matches;
        private static Func<TDefinition, Inputs> readInputs;

        internal static void Bind(MethodInfo match, FieldInfo jobs, FieldInfo min, FieldInfo max)
        {
            matches = match.CreateDelegate<Func<TDefinition, string, string, bool>>();
            var getter = new DynamicMethod("ReadAnimationInitInputs", typeof(Inputs), [typeof(TDefinition)], typeof(Query<TDefinition, TAnimation>), true);
            var il = getter.GetILGenerator();
            foreach (var field in new[] { jobs, min, max })
            {
                il.Emit(OpCodes.Ldarg_0);
                il.Emit(OpCodes.Ldfld, field);
            }
            il.Emit(OpCodes.Newobj, typeof(Inputs).GetConstructor([typeof(List<string>), typeof(int), typeof(int)]));
            il.Emit(OpCodes.Ret);
            readInputs = getter.CreateDelegate<Func<TDefinition, Inputs>>();
        }

        internal static IEnumerable<TAnimation> Filter(IEnumerable<TAnimation> original, Func<TAnimation, bool> predicate,
            IEnumerable<TDefinition> definitions, Func<TDefinition, TAnimation> factory, string job, string race)
        {
            if (definitions is not List<TDefinition> list || definitions.GetType() != typeof(List<TDefinition>))
                return original.Where(predicate);
            return FilterList(list, factory, predicate, job, race);
        }

        private static IEnumerable<TAnimation> FilterList(List<TDefinition> definitions, Func<TDefinition, TAnimation> factory,
            Func<TAnimation, bool> predicate, string job, string race)
        {
            foreach (var definition in definitions)
            {
                if (definition is not null && definition.GetType() == typeof(TDefinition))
                {
                    var input = readInputs(definition);
                    if (input.Jobs != null && input.Jobs.GetType() == typeof(List<string>))
                    {
                        if (matches(definition, job, race))
                            yield return factory(definition);
                        else
                            // Match fields are pure here; rejected definitions still advance the original RNG.
                            Rand.Range(input.Min, input.Max);
                        continue;
                    }
                }

                var animation = factory(definition);
                if (predicate(animation))
                    yield return animation;
            }
        }
    }

    private static bool Skip(string payload, string reason)
    {
        Log.WarningOnce($"[Nanas Performance] FA-03 not applied to {payload}: {reason}.", WarningKey);
        return false;
    }
}
