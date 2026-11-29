using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    // Events from other mods whose faction pick is limited by a patch; the storyteller doesn't fire them while no faction they could use is in range
    public static class SourceGates
    {
        private sealed class Gate
        {
            public readonly Type? Worker;
            public readonly Func<ThreatSettings, bool> Enabled;
            public readonly Predicate<Faction> Candidate;

            public Gate(string worker, Func<ThreatSettings, bool> enabled, Predicate<Faction> candidate)
            {
                Worker = AccessTools.TypeByName(worker);
                Enabled = enabled;
                Candidate = candidate;
            }
        }

        private static readonly Gate[] Gates = new[]
        {
            new Gate("SR.ModRimWorld.FactionalWar.IncidentWorkerFactionWarTempCampSiteGenerate", s => s.filterQuestSites,
                f => !f.Hidden && !f.defeated && !f.temporary && f.def.humanlikeFaction && !f.def.pawnGroupMakers.NullOrEmpty()),
            new Gate("Leo.Events.IncidentWorker_SiteThreat", s => s.filterQuestSites,
                f => !f.Hidden && !f.defeated && !f.temporary && f.def.techLevel >= TechLevel.Industrial),
            new Gate("SiegeIncident.IncidentWorker_SetUpSiegeCamp", s => s.filterQuestSites,
                f => !f.def.hidden && !f.defeated && f.def.canSiege),
            new Gate("Megaraid.RaidTrigger", s => s.filterRaids,
                f => !f.Hidden && !f.defeated && f.def.techLevel >= TechLevel.Industrial),
        }.Where(g => g.Worker != null).ToArray();

        // Per session: worker types don't change once defs are loaded
        private static readonly Dictionary<Type, Gate?> GateByWorker = new Dictionary<Type, Gate?>();

        public static bool Allowed(IncidentWorker worker)
        {
            if (Gates.Length == 0) return true;
            Type type = worker.GetType();
            if (!GateByWorker.TryGetValue(type, out Gate? gate))
            {
                gate = Gates.FirstOrDefault(g => g.Worker!.IsAssignableFrom(type));
                GateByWorker[type] = gate;
            }
            if (gate == null || !gate.Enabled(ThreatsMod.Settings)) return true;
            return Find.FactionManager.AllFactions.Any(f => !f.IsPlayer && f.HostileTo(Faction.OfPlayer) && gate.Candidate(f) && TechPolicy.Eligible(f));
        }
    }
}
