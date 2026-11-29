using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld.Planet;

namespace EraAppropriateThreats
{
    // More Faction Interaction's extortion demand comes from a nearby hostile camp; camps of out-of-range factions don't send one
    [HarmonyPatch]
    public static class Patch_Extortion_NearbyHostileEncampments
    {
        private static readonly Type? WorkerType = AccessTools.TypeByName("MoreFactionInteraction.IncidentWorker_Extortion");
        private static readonly MethodInfo? Target = WorkerType == null ? null : AccessTools.DeclaredMethod(WorkerType, "NearbyHostileEncampments");

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(ref IEnumerable<WorldObject> __result)
        {
            if (!ThreatsMod.Settings.filterRaids || !TechPolicy.InGame) return;
            __result = __result.Where(o => TechPolicy.Eligible(o.Faction));
        }
    }
}
