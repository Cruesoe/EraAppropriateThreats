using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;

namespace EraAppropriateThreats
{
    // Bombardment Raid's 1.7 build picks its raiders here; a bombardment the player calls on a named faction is left alone
    [HarmonyPatch]
    public static class Patch_RaidTrigger_EligibleFactions
    {
        private static readonly Type? TriggerType = AccessTools.TypeByName("Megaraid.RaidTrigger");
        private static readonly MethodInfo? Target = TriggerType == null ? null : AccessTools.DeclaredMethod(TriggerType, "EligibleFactions");

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(IncidentParms parms, ref IEnumerable<Faction> __result)
        {
            if (parms.faction != null || !ThreatsMod.Settings.filterRaids || !TechPolicy.InGame) return;
            __result = __result.Where(TechPolicy.Eligible);
        }
    }
}
