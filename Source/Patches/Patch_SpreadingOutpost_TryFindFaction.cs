using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    // More Faction Interaction's spreading pirate camp; with no permanent enemy in range the quest isn't offered
    [HarmonyPatch]
    public static class Patch_SpreadingOutpost_TryFindFaction
    {
        private static readonly Type? WorkerType = AccessTools.TypeByName("MoreFactionInteraction.IncidentWorker_SpreadingOutpost");
        private static readonly MethodInfo? Target = WorkerType == null ? null : AccessTools.DeclaredMethod(WorkerType, "TryFindFaction");

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(ref Faction? enemyFaction, ref bool __result)
        {
            if (!__result || !ThreatsMod.Settings.filterQuestSites || !TechPolicy.InGame) return;
            __result = TechPolicy.TryRepick(enemyFaction, Find.FactionManager.AllFactions.Where(x => !x.def.hidden && !x.defeated
                && x.HostileTo(Faction.OfPlayer) && x.def.permanentEnemy && !x.temporary), out enemyFaction);
        }
    }
}
