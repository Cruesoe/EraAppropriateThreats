using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;

namespace EraAppropriateThreats
{
    // Surveillance Shift's enemy scouts come from any hostile humanlike faction; with none in range they don't fire
    [HarmonyPatch]
    public static class Patch_EnemyScouts_CandidateFactions
    {
        private static readonly Type? WorkerType = AccessTools.TypeByName("SurveillanceShift.IncidentWorker_EnemyScouts");
        private static readonly MethodInfo? Target = WorkerType == null ? null : AccessTools.DeclaredMethod(WorkerType, "CandidateFactions");

        public static bool Prepare() => Target != null;

        public static MethodBase? TargetMethod() => Target;

        public static void Postfix(ref IEnumerable<Faction> __result)
        {
            if (!ThreatsMod.Settings.filterRaids || !TechPolicy.InGame) return;
            __result = __result.Where(TechPolicy.Eligible);
        }
    }
}
