using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace EraAppropriateThreats
{
    // Methods from other mods that take their faction from FactionManager.RandomEnemyFaction or RandomRaidableEnemyFaction; inside them those picks are limited
    [HarmonyPatch]
    public static class Patch_EnemyPickScope
    {
        private static readonly Dictionary<MethodBase, Func<ThreatSettings, bool>> Targets = new Dictionary<MethodBase, Func<ThreatSettings, bool>>();

        public static int Depth { get; private set; }

        static Patch_EnemyPickScope()
        {
            Add("Leo.Events.IncidentWorker_SiteThreat", "TryExecuteWorker", s => s.filterQuestSites);
            Add("SR.ModRimWorld.FactionalWar.FactionUtil", "RandomTempCampFaction", s => s.filterQuestSites);
            // Bombardment Raid's 1.6 build; its 1.7 build picks through RaidTrigger.EligibleFactions
            Add("Megaraid.RaidTrigger", "executeRaid", s => s.filterRaids);
        }

        private static void Add(string type, string method, Func<ThreatSettings, bool> enabled)
        {
            Type? owner = AccessTools.TypeByName(type);
            MethodInfo? target = owner == null ? null : AccessTools.DeclaredMethod(owner, method);
            if (target != null) Targets[target] = enabled;
        }

        public static bool Prepare() => Targets.Count > 0;

        public static IEnumerable<MethodBase> TargetMethods() => Targets.Keys.ToList();

        public static void Prefix(MethodBase __originalMethod, out bool __state)
        {
            __state = TechPolicy.InGame && Targets.TryGetValue(__originalMethod, out Func<ThreatSettings, bool>? enabled) && enabled(ThreatsMod.Settings);
            if (__state) Depth++;
        }

        public static void Finalizer(bool __state)
        {
            if (__state) Depth--;
        }
    }
}
