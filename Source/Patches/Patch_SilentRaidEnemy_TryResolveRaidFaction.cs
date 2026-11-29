using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    // Silent Raids' raid worker isn't an IncidentWorker_RaidEnemy, so it picks its faction outside the main raid patch
    [HarmonyPatch]
    public static class Patch_SilentRaidEnemy_TryResolveRaidFaction
    {
        private static readonly Type? WorkerType = AccessTools.TypeByName("EquiumsSilentRaids.IncidentWorker_SilentRaidEnemy");
        private static readonly MethodInfo? Target = WorkerType == null ? null : AccessTools.DeclaredMethod(WorkerType, "TryResolveRaidFaction");
        private static readonly MethodInfo? CanBeGroupSource = WorkerType == null ? null
            : AccessTools.Method(WorkerType, "FactionCanBeGroupSource", new[] { typeof(Faction), typeof(Map), typeof(bool) });

        public static bool Prepare() => Target != null && CanBeGroupSource != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Prefix(IncidentParms parms, out bool __state)
            => __state = parms.faction == null && ThreatsMod.Settings.filterRaids && TechPolicy.InGame;

        public static void Postfix(object __instance, IncidentParms parms, bool __state, ref bool __result)
        {
            if (!__state || __result && TechPolicy.Eligible(parms.faction)) return;
            if (__result && TechPolicy.RuleFor(parms.faction.def) != FactionRule.Never && Rand.Chance(ThreatsMod.Settings.outOfRangeChance)) return;
            Faction? picked = parms.faction;
            Map map = (Map)parms.target;
            __result = TechPolicy.TryChooseRaidFaction(parms,
                (f, desperate) => CanBeGroupSource!.Invoke(__instance, new object[] { f, map, desperate }) is true, out Faction? faction);
            parms.faction = faction;
            if (__result || !parms.forced || picked == null) return;
            parms.faction = picked;
            __result = true;
        }
    }
}
