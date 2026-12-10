using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace NanasPerformance;

internal enum SaveLoadTraceMode
{
    Off,
    Timings,
    Detailed
}

internal enum SaveLoadTraceState
{
    Off,
    Running,
    Standalone,
    Unavailable
}

internal static class SaveLoadTrace
{
    internal const string StandalonePackageId = "Nanaloveyuki.OhYouAreSoFast";
    internal const string HarmonyId = "Nanaloveyuki.NanasPerformance.SaveLoadTrace";
    private const string LogPrefix = "[Nanas Performance][SaveTrace]";

    [ThreadStatic] private static int stageDepth;
    [ThreadStatic] private static bool writingLog;
    [ThreadStatic] private static Stack<(long Start, string Label)> profilerScopes;

    internal static SaveLoadTraceState Configure(SaveLoadTraceMode mode)
    {
        if (ModsConfig.IsActive(StandalonePackageId))
            return SaveLoadTraceState.Standalone;
        if (mode == SaveLoadTraceMode.Off)
            return SaveLoadTraceState.Off;

        var harmony = new Harmony(HarmonyId);
        var stages = new (Type Type, string Method, Type[] Arguments)[]
        {
            (typeof(PlayDataLoader), nameof(PlayDataLoader.LoadAllPlayData), [typeof(bool)]),
            (typeof(PlayDataLoader), "DoPlayLoad", []),
            (typeof(LoadedModManager), nameof(LoadedModManager.LoadAllActiveMods), [typeof(bool)]),
            (typeof(GameDataSaveLoader), nameof(GameDataSaveLoader.LoadGame), [typeof(string)]),
            (typeof(GameDataSaveLoader), nameof(GameDataSaveLoader.SaveGame), [typeof(string)]),
            (typeof(Game), nameof(Game.LoadGame), []),
            (typeof(Game), nameof(Game.ExposeData), []),
            (typeof(Game), "ExposeSmallComponents", []),
            (typeof(Game), nameof(Game.FinalizeInit), []),
            (typeof(ScribeLoader), nameof(ScribeLoader.InitLoading), [typeof(string)]),
            (typeof(ScribeLoader), nameof(ScribeLoader.FinalizeLoading), []),
            (typeof(CrossRefHandler), nameof(CrossRefHandler.ResolveAllCrossReferences), []),
            (typeof(PostLoadIniter), nameof(PostLoadIniter.DoAllPostLoadInits), []),
            (typeof(World), nameof(World.ExposeData), []),
            (typeof(World), nameof(World.FinalizeInit), [typeof(bool)]),
            (typeof(Map), nameof(Map.ExposeData), []),
            (typeof(MapFileCompressor), nameof(MapFileCompressor.ExposeData), []),
            (typeof(Map), nameof(Map.FinalizeLoading), []),
            (typeof(Map), nameof(Map.FinalizeInit), []),
            (typeof(MapComponentUtility), nameof(MapComponentUtility.FinalizeInit), [typeof(Map)]),
            (typeof(GameComponentUtility), nameof(GameComponentUtility.FinalizeInit), []),
            (typeof(GameComponentUtility), nameof(GameComponentUtility.LoadedGame), []),
            (typeof(WorldComponentUtility), nameof(WorldComponentUtility.FinalizeInit), [typeof(World), typeof(bool)]),
            (typeof(BackCompatibility), nameof(BackCompatibility.PostLoadSavegame), [typeof(string)])
        };

        try
        {
            var targets = new MethodInfo[stages.Length];
            for (int i = 0; i < stages.Length; i++)
            {
                var (type, name, arguments) = stages[i];
                targets[i] = Resolve(type, name, arguments);
            }

            MethodInfo deepStart = null;
            MethodInfo deepEnd = null;
            if (mode == SaveLoadTraceMode.Detailed)
            {
                deepStart = Resolve(typeof(DeepProfiler), nameof(DeepProfiler.Start), [typeof(string)]);
                deepEnd = Resolve(typeof(DeepProfiler), nameof(DeepProfiler.End), []);
            }

            var begin = Hook(nameof(BeginStage));
            var end = Hook(nameof(EndStage));
            foreach (MethodInfo target in targets)
                harmony.Patch(target, prefix: begin, finalizer: end);
            if (deepStart != null)
            {
                harmony.Patch(deepStart, prefix: Hook(nameof(BeginProfile)));
                harmony.Patch(deepEnd, postfix: Hook(nameof(EndProfile)));
            }
        }
        catch (Exception exception)
        {
            harmony.UnpatchAll(HarmonyId);
            Log.Warning($"{LogPrefix} Could not install tracing: {exception}");
            return SaveLoadTraceState.Unavailable;
        }

        Write($"Tracing enabled ({mode}).");
        return SaveLoadTraceState.Running;
    }

    private static MethodInfo Resolve(Type type, string name, Type[] arguments)
        => AccessTools.DeclaredMethod(type, name, arguments) ?? throw new MissingMethodException(type.FullName, name);

    private static HarmonyMethod Hook(string name) => new(AccessTools.DeclaredMethod(typeof(SaveLoadTrace), name));

    private static void BeginStage(MethodBase __originalMethod, out long __state)
    {
        __state = 0;
        if (writingLog)
            return;
        __state = Stopwatch.GetTimestamp();
        stageDepth++;
        Write($"BEGIN {Name(__originalMethod)}");
    }

    private static Exception EndStage(MethodBase __originalMethod, long __state, Exception __exception)
    {
        if (__state != 0)
        {
            stageDepth--;
            string error = __exception == null ? "" : $" error={__exception.GetType().Name}";
            Write(FormattableString.Invariant($"END {Name(__originalMethod)} durationMs={Stopwatch.GetElapsedTime(__state).TotalMilliseconds:F1}{error}"));
        }
        return __exception;
    }

    private static void BeginProfile(string __0)
    {
        if (writingLog || (stageDepth == 0 && (profilerScopes == null || profilerScopes.Count == 0)))
            return;

        profilerScopes ??= new Stack<(long, string)>();
        if (stageDepth == 0)
        {
            profilerScopes.Push(default);
            return;
        }

        string label = (__0 ?? "<unnamed>").Replace('\r', ' ').Replace('\n', ' ');
        profilerScopes.Push((Stopwatch.GetTimestamp(), label));
        Write($"PROFILE BEGIN depth={profilerScopes.Count} label={label}");
    }

    private static void EndProfile()
    {
        if (writingLog || profilerScopes == null || !profilerScopes.TryPop(out var scope) || scope.Start == 0)
            return;

        Write(FormattableString.Invariant($"PROFILE END depth={profilerScopes.Count + 1} label={scope.Label} durationMs={Stopwatch.GetElapsedTime(scope.Start).TotalMilliseconds:F1}"));
    }

    private static string Name(MethodBase method) => method.DeclaringType.Name + "." + method.Name;

    private static void Write(string message)
    {
        writingLog = true;
        try
        {
            Log.Message($"{LogPrefix} thread={Environment.CurrentManagedThreadId} {message}");
        }
        catch (Exception)
        {
            // A failure in the diagnostic sink must not interrupt saving or loading.
        }
        finally
        {
            writingLog = false;
        }
    }
}
