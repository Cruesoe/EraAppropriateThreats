using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;

namespace EraAppropriateThreats
{
    // [SR]Factional War checks both sides of every faction war here, including the war events at its contention and shelling sites
    [HarmonyPatch]
    public static class Patch_FactionalWar_IsUsable
    {
        private static readonly Type? UtilType = AccessTools.TypeByName("SR.ModRimWorld.FactionalWar.FactionUtil");
        private static readonly MethodInfo? Target = UtilType == null ? null
            : AccessTools.DeclaredMethod(UtilType, "IsUsable", new[] { typeof(Faction), typeof(IncidentParms) });

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(Faction faction, ref bool __result)
        {
            if (!__result || !ThreatsMod.Settings.filterRaids || !TechPolicy.InGame) return;
            __result = TechPolicy.Eligible(faction);
        }
    }
}
