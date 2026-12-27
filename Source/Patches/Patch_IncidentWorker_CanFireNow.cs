using HarmonyLib;
using RimWorld;

namespace EraAppropriateThreats
{
    // Every storyteller route checks this before firing; forced events, such as most quest threats, are left alone
    [HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.CanFireNow), typeof(IncidentParms))]
    public static class Patch_IncidentWorker_CanFireNow
    {
        public static void Postfix(IncidentWorker __instance, IncidentParms parms, ref bool __result)
        {
            if (!__result || parms.forced || !TechPolicy.InGame) return;
            if (ThreatsMod.Settings.filterIncidents && !TechPolicy.IncidentAllowed(__instance.def)) __result = false;
            else __result = SourceGates.Allowed(__instance, parms);
        }
    }
}
