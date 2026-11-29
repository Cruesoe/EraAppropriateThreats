using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    // RimToll's punitive raid hires any hostile faction; with none in range it doesn't fire
    [HarmonyPatch]
    public static class Patch_PunitiveRaid_FindRaiderFaction
    {
        private static readonly Type? WorkerType = AccessTools.TypeByName("RimToll.IncidentWorker_PunitiveRaid");
        private static readonly MethodInfo? Target = WorkerType == null ? null : AccessTools.DeclaredMethod(WorkerType, "FindRaiderFaction");

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(ref Faction? __result)
        {
            if (__result == null || !ThreatsMod.Settings.filterRaids || !TechPolicy.InGame) return;
            TechPolicy.TryRepick(__result, Find.FactionManager.AllFactionsVisible.Where(f => !f.IsPlayer && !f.defeated && !f.Hidden
                && f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction && f.def.pawnGroupMakers != null
                && f.def.pawnGroupMakers.Any(g => g.kindDef == PawnGroupKindDefOf.Combat)), out Faction? faction);
            __result = faction;
        }
    }
}
