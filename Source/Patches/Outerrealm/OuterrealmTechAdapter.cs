using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NanasPerformance.Outerrealm;

internal static class OuterrealmTechAdapter
{
    private const string RoutingTypeName =
        "FullyAutomaticOmniCrafter.OuterrealmStorage.OuterrealmIdentityRouting";
    private const string ViewOwnerTypeName =
        "FullyAutomaticOmniCrafter.OuterrealmStorage.OuterrealmVaultViewThingOwner";
    private const string ExpectedAssemblyName = "FullyAutomaticOmniCrafter";
    internal const string PackageId = "Jeremie.Fully.Automatic.OmniCrafter";
    private const string VaultDeliveryJobDefName = "FAOC_VaultDeliverResources";
    private const int ReservationRetryTicks = 30;

    private static readonly BudgetedWorkScheduler<object> Scheduler =
        new BudgetedWorkScheduler<object>(ReferenceEqualityComparer.Instance);

    private static MethodInfo moveToHomeMethod;
    private static MethodInfo isReservedMethod;
    private static MethodInfo prepareForSearchMethod;
    private static PropertyInfo statesForReadingProperty;
    private static FieldInfo softClaimantField;
    private static FieldInfo softUntilTickField;
    private static Type viewOwnerType;
    private static Game schedulerGame;
    private static int maximumItems;
    private static float maximumMilliseconds;
    private static bool disabledAfterError;
    private static bool bookSearchPreRoutingDisabled;
    private static List<ThingDef> bookDefs;

    [ThreadStatic]
    private static int leaseTickDepth;

    [ThreadStatic]
    private static bool invokeOriginalMove;

    internal static bool TryInstall(Harmony harmony, ModContentPack mod, PerformanceSettings settings)
    {
        maximumItems = settings.OuterrealmReturnsPerTick;
        maximumMilliseconds = settings.OuterrealmMillisecondsPerTick;
        var assembly = mod.assemblies.loadedAssemblies.Find(candidate => candidate.GetName().Name == ExpectedAssemblyName);
        if (assembly?.GetType(RoutingTypeName, false) is not { } routingType)
            return Skip("could not find the routing type in the loaded mod assembly");

        MethodInfo tickMethod = FindMethod(routingType, "Tick", typeof(void), 0);
        moveToHomeMethod = FindMethod(routingType, "MoveToHome", typeof(void), 2);
        isReservedMethod = FindMethod(routingType, "IsReserved", typeof(bool), 2);
        prepareForSearchMethod = FindMethod(routingType, "PrepareForSearch", typeof(void), 4);
        viewOwnerType = routingType.Assembly.GetType(ViewOwnerTypeName, false);
        MethodInfo canReserveStackMethod = AccessTools.Method(
            typeof(ReservationManager),
            nameof(ReservationManager.CanReserveStack),
            new[]
            {
                typeof(Pawn),
                typeof(LocalTargetInfo),
                typeof(int),
                typeof(ReservationLayerDef),
                typeof(bool)
            });
        MethodInfo resourceDeliverJobMethod = AccessTools.Method(
            typeof(WorkGiver_ConstructDeliverResources),
            "ResourceDeliverJobFor",
            new[]
            {
                typeof(Pawn),
                typeof(IConstructible),
                typeof(bool),
                typeof(bool)
            });
        statesForReadingProperty = AccessTools.DeclaredProperty(routingType, "StatesForReading")
            ?? AccessTools.DeclaredProperty(routingType, "States");
        var bookSearch = AccessTools.DeclaredMethod(typeof(BookUtility), nameof(BookUtility.TryGetRandomBookToRead),
            [typeof(Pawn), typeof(Book).MakeByRefType()]);
        if (tickMethod == null || !tickMethod.IsStatic
            || moveToHomeMethod == null || !moveToHomeMethod.IsStatic
            || isReservedMethod == null || !isReservedMethod.IsStatic
            || prepareForSearchMethod == null || !prepareForSearchMethod.IsStatic
            || viewOwnerType == null
            || canReserveStackMethod == null || canReserveStackMethod.ReturnType != typeof(int)
            || resourceDeliverJobMethod == null || resourceDeliverJobMethod.ReturnType != typeof(Job)
            || bookSearch == null || !bookSearch.IsStatic
            || bookSearch.ReturnType != typeof(bool)
            || statesForReadingProperty == null
            || statesForReadingProperty.GetGetMethod(true) == null
            || !statesForReadingProperty.GetGetMethod(true).IsStatic)
        {
            return Skip("the routing, delivery, or book search signatures do not match");
        }

        ParameterInfo[] moveParameters = moveToHomeMethod.GetParameters();
        ParameterInfo[] reservedParameters = isReservedMethod.GetParameters();
        ParameterInfo[] searchParameters = prepareForSearchMethod.GetParameters();
        Type entryType = moveParameters[0].ParameterType;
        Type stateType = moveParameters[1].ParameterType;
        softClaimantField = AccessTools.Field(stateType, "SoftClaimant");
        softUntilTickField = AccessTools.Field(stateType, "SoftUntilTick");
        if (reservedParameters[0].ParameterType != entryType
            || reservedParameters[1].ParameterType != stateType
            || searchParameters[0].ParameterType != typeof(ThingDef)
            || searchParameters[1].ParameterType != typeof(Map)
            || searchParameters[2].ParameterType != typeof(IntVec3)
            || searchParameters[3].ParameterType != typeof(Pawn)
            || !typeof(IDictionary).IsAssignableFrom(statesForReadingProperty.PropertyType)
            || !statesForReadingProperty.PropertyType.IsGenericType
            || !statesForReadingProperty.PropertyType.GetGenericArguments().SequenceEqual(new[] { entryType, stateType })
            || softClaimantField?.FieldType != typeof(Pawn) || softUntilTickField?.FieldType != typeof(int))
        {
            return Skip("the anchor state layout does not match");
        }

        if (new[] { tickMethod, moveToHomeMethod }.Any(target =>
            Harmony.GetPatchInfo(target)?.Owners.Any(owner => owner != PackageId && owner != harmony.Id) == true))
        {
            return Skip("another mod is already patching the lease tick or anchor return");
        }

        var patches = new (MethodInfo Target, MethodInfo Patch, HarmonyPatchType Kind)[]
        {
            (moveToHomeMethod, PatchMethod(nameof(MoveToHomePrefix)), HarmonyPatchType.Prefix),
            (tickMethod, PatchMethod(nameof(TickPrefix)), HarmonyPatchType.Prefix),
            (tickMethod, PatchMethod(nameof(TickPostfix)), HarmonyPatchType.Postfix),
            (tickMethod, PatchMethod(nameof(TickFinalizer)), HarmonyPatchType.Finalizer),
            (canReserveStackMethod, PatchMethod(nameof(CanReserveStackPostfix)), HarmonyPatchType.Postfix),
            (resourceDeliverJobMethod, PatchMethod(nameof(ResourceDeliverJobPostfix)), HarmonyPatchType.Postfix),
            (bookSearch, PatchMethod(nameof(PrepareBooksForSearch)), HarmonyPatchType.Prefix)
        };

        try
        {
            foreach (var (target, patch, kind) in patches)
            {
                var method = new HarmonyMethod(patch) { after = [PackageId] };
                if (kind == HarmonyPatchType.Prefix)
                    harmony.Patch(target, prefix: method);
                else if (kind == HarmonyPatchType.Postfix)
                    harmony.Patch(target, postfix: method);
                else
                    harmony.Patch(target, finalizer: method);
            }
        }
        catch (Exception exception)
        {
            foreach (var (target, patch, _) in patches)
            {
                if (Harmony.GetPatchInfo(target) is { } info
                    && info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers).Any(entry => entry.PatchMethod == patch))
                {
                    harmony.Unpatch(target, patch);
                }
            }
            return Skip(Unwrap(exception).ToString());
        }

        Log.Message("[Nanas Performance] Applied Outerrealm Tech lease-return throttle and storage guards.");
        return true;
    }

    private static MethodInfo PatchMethod(string name) => AccessTools.DeclaredMethod(typeof(OuterrealmTechAdapter), name);

    private static bool Skip(string reason)
    {
        Log.Warning($"[Nanas Performance] Could not apply Outerrealm Tech storage optimization: {reason}.");
        return false;
    }

    private static MethodInfo FindMethod(
        Type declaringType,
        string name,
        Type returnType,
        int parameterCount)
    {
        MethodInfo found = null;
        foreach (MethodInfo method in AccessTools.GetDeclaredMethods(declaringType))
        {
            if (method.Name != name
                || method.ReturnType != returnType
                || method.GetParameters().Length != parameterCount)
            {
                continue;
            }

            if (found != null)
                return null;
            found = method;
        }
        return found;
    }

    private static void TickPrefix(out int __state)
    {
        __state = leaseTickDepth;
        leaseTickDepth++;
    }

    private static void CanReserveStackPostfix(
        ReservationManager __instance,
        Pawn claimant,
        LocalTargetInfo target,
        ReservationLayerDef layer,
        bool ignoreOtherReservations,
        ref int __result)
    {
        if (ignoreOtherReservations
            || __instance == null
            || claimant == null
            || !target.HasThing)
        {
            return;
        }

        Thing thing = target.Thing;
        if (thing == null
            || thing.holdingOwner == null
            || viewOwnerType == null
            || !viewOwnerType.IsInstanceOfType(thing.holdingOwner))
        {
            return;
        }

        long restoredAvailability = Math.Max(0, __result);
        List<ReservationManager.Reservation> reservations = __instance.ReservationsReadOnly;
        for (int i = 0; i < reservations.Count; i++)
        {
            ReservationManager.Reservation reservation = reservations[i];
            if (reservation.Target != target
                || reservation.Layer != layer
                || reservation.Claimant != claimant)
            {
                continue;
            }

            int count = reservation.StackCount == ReservationManager.StackCount_All
                ? thing.stackCount
                : reservation.StackCount;
            if (count > 0)
                restoredAvailability += count;
        }

        __result = (int)Math.Min(restoredAvailability, int.MaxValue);
    }

    private static void ResourceDeliverJobPostfix(Pawn pawn, ref Job __result)
    {
        if (__result == null
            || __result.def == null
            || __result.def.defName != VaultDeliveryJobDefName)
        {
            return;
        }

        Map map = pawn?.Map;
        LocalTargetInfo source = __result.GetTarget(TargetIndex.B);
        LocalTargetInfo destination = __result.GetTarget(TargetIndex.C);
        int count = __result.count;
        if (map == null
            || count <= 0
            || !source.HasThing
            || !destination.HasThing
            || !map.reservationManager.CanReserve(pawn, source, 1, count, null, false)
            || !map.reservationManager.CanReserve(pawn, destination, 1, 1, null, false))
        {
            __result = null;
        }
    }

    private static void TickPostfix(int __state)
    {
        leaseTickDepth = __state;
        if (leaseTickDepth == 0)
            DrainDeferredMoves();
    }

    private static Exception TickFinalizer(int __state, Exception __exception)
    {
        leaseTickDepth = __state;
        return __exception;
    }

    private static bool MoveToHomePrefix(object __0, object __1)
    {
        if (invokeOriginalMove || leaseTickDepth == 0 || Current.Game == null || __0 == null || __1 == null)
            return true;

        ResetForCurrentGame();
        if (disabledAfterError)
            return true;

        ScheduleMove(__0, __1, GenTicks.TicksGame);
        return false;
    }

    private static void PrepareBooksForSearch(Pawn __0)
    {
        Pawn pawn = __0;
        if (pawn?.Map == null || Current.Game == null)
            return;

        ResetForCurrentGame();
        if (bookSearchPreRoutingDisabled || disabledAfterError)
            return;

        try
        {
            bookDefs ??= DefDatabase<ThingDef>.AllDefsListForReading.Where(def => def.HasComp<CompBook>()).ToList();
            foreach (ThingDef bookDef in bookDefs)
                prepareForSearchMethod.Invoke(null, [bookDef, pawn.Map, pawn.Position, pawn]);
        }
        catch (Exception exception)
        {
            bookSearchPreRoutingDisabled = true;
            Log.Warning("[Nanas Performance] Outerrealm book-search pre-routing disabled after an error: " + Unwrap(exception));
        }
    }

    private static void ScheduleMove(object entry, object state, long dueTick)
    {
        if (entry == null || state == null)
            return;

        Scheduler.Schedule(entry, dueTick, () => ExecuteMove(entry, state));
    }

    private static bool ExecuteMove(object entry, object state)
    {
        try
        {
            var states = statesForReadingProperty.GetValue(null, null) as IDictionary;
            if (states == null || !ReferenceEquals(states[entry], state))
                return false;

            int now = GenTicks.TicksGame;
            object claimant = softClaimantField.GetValue(state);
            int softUntilTick = (int)softUntilTickField.GetValue(state);
            if (claimant != null || softUntilTick > now)
                return false;

            bool reserved = (bool)isReservedMethod.Invoke(null, new[] { entry, state });
            if (reserved)
            {
                ScheduleMove(entry, state, (long)now + ReservationRetryTicks);
                return false;
            }

            invokeOriginalMove = true;
            try
            {
                moveToHomeMethod.Invoke(null, new[] { entry, state });
            }
            finally
            {
                invokeOriginalMove = false;
            }
            return true;
        }
        catch (Exception exception)
        {
            disabledAfterError = true;
            Scheduler.Clear();
            Log.Error(
                "[Nanas Performance] Outerrealm Tech throttle disabled after an error: "
                + Unwrap(exception));
            return false;
        }
    }

    private static void DrainDeferredMoves()
    {
        if (Current.Game == null)
            return;

        ResetForCurrentGame();
        if (disabledAfterError || Scheduler.Count == 0)
            return;

        Scheduler.Drain(GenTicks.TicksGame, maximumItems, maximumMilliseconds);
    }

    private static void ResetForCurrentGame()
    {
        Game game = Current.Game;
        if (ReferenceEquals(game, schedulerGame))
            return;

        Scheduler.Clear();
        schedulerGame = game;
        disabledAfterError = false;
        bookSearchPreRoutingDisabled = false;
    }

    private static Exception Unwrap(Exception exception)
    {
        var invocation = exception as TargetInvocationException;
        return invocation != null && invocation.InnerException != null
            ? invocation.InnerException
            : exception;
    }
}
