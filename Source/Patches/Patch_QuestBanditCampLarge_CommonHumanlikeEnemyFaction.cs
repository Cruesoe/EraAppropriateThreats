using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    // Large Outpost's camp owner is an enemy of both the player and the quest giver; a quest giver with no such enemy in range isn't chosen
    [HarmonyPatch]
    public static class Patch_QuestBanditCampLarge_CommonHumanlikeEnemyFaction
    {
        private static readonly Type? WorkerType = AccessTools.TypeByName("Large.World_Incidents.IncidentWorker_QuestBanditCampLarge");
        private static readonly MethodInfo? Target = WorkerType == null ? null : AccessTools.DeclaredMethod(WorkerType, "CommonHumanlikeEnemyFaction");

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(Faction f1, Faction f2, ref Faction? __result)
        {
            if (__result == null || !ThreatsMod.Settings.filterQuestSites || !TechPolicy.InGame) return;
            TechPolicy.TryRepick(__result, Find.FactionManager.AllFactions.Where(x => x != f1 && x != f2 && !x.def.hidden && x.def.humanlikeFaction
                && !x.defeated && x.HostileTo(f1) && x.HostileTo(f2)), out Faction? faction);
            __result = faction;
        }
    }
}
