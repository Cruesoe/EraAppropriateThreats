using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    // Epic Siege picks its besieger here when the event doesn't name one; the original pick stays when no faction in range can siege
    [HarmonyPatch]
    public static class Patch_SetUpSiegeCamp_EnemyFaction
    {
        private static readonly Type? WorkerType = AccessTools.TypeByName("SiegeIncident.IncidentWorker_SetUpSiegeCamp");
        private static readonly MethodInfo? Target = WorkerType == null ? null : AccessTools.DeclaredMethod(WorkerType, "EnemyFaction");

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(ref Faction enemy, bool __result)
        {
            if (!__result || !ThreatsMod.Settings.filterQuestSites || !TechPolicy.InGame) return;
            if (TechPolicy.TryRepick(enemy, Find.FactionManager.AllFactions.Where(x => !x.def.hidden && !x.defeated && x.HostileTo(Faction.OfPlayer) && x.def.canSiege),
                out Faction? faction))
            {
                enemy = faction!;
            }
        }
    }
}
