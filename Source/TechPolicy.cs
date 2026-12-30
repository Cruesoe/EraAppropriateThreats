using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    public static class TechPolicy
    {
        // One in-game hour, so level changes from any source are picked up without a patch per source
        private const int RefreshTicks = 2500;

        private static System.WeakReference<Game>? cachedGame;
        private static int cachedTick;
        private static TechLevel cachedLevel;
        private static Dictionary<TechLevel, List<ResearchProjectDef>>? projectsByLevel;
        private static Dictionary<string, ThreatSourceDef>? threatSources;
        private static readonly Dictionary<IncidentDef, (bool limited, FactionDef? faction, TechLevel level)> incidentRules
            = new Dictionary<IncidentDef, (bool, FactionDef?, TechLevel)>();

        private static ThreatSettings Settings => ThreatsMod.Settings;

        public static bool InGame => Current.ProgramState == ProgramState.Playing && Faction.OfPlayerSilentFail != null;

        public static TechLevel ColonyLevel
        {
            get
            {
                Game game = Current.Game;
                int ticks = Find.TickManager.TicksGame;
                if (cachedGame == null || !cachedGame.TryGetTarget(out Game? previous) || previous != game
                    || ticks < cachedTick || ticks - cachedTick >= RefreshTicks)
                {
                    cachedGame = new System.WeakReference<Game>(game);
                    cachedTick = ticks;
                    cachedLevel = CalculateLevel();
                }
                return cachedLevel;
            }
        }

        public static void Invalidate() => cachedGame = null;

        // The player's starting level is the floor: research only raises it
        private static TechLevel CalculateLevel()
        {
            TechLevel floor = Faction.OfPlayer.def.techLevel;
            if (Settings.method == TechMethod.ColonyLevel) return floor;
            projectsByLevel ??= DefDatabase<ResearchProjectDef>.AllDefsListForReading
                .Where(p => p.knowledgeCategory == null)
                .GroupBy(p => p.techLevel)
                .ToDictionary(g => g.Key, g => g.ToList());
            for (TechLevel level = TechLevel.Archotech; level > floor; level--)
            {
                if (!projectsByLevel.TryGetValue(level, out List<ResearchProjectDef>? projects)) continue;
                int finished = projects.Count(p => p.IsFinished);
                bool reached = Settings.method == TechMethod.HighestResearched
                    ? finished > 0
                    : (float)finished / projects.Count >= Settings.researchPercent;
                if (reached) return level;
            }
            return floor;
        }

        public static FactionRule DefaultRule(FactionDef def)
            => def == FactionDefOf.Insect ? FactionRule.Always : FactionRule.ByTech;

        public static FactionRule RuleFor(FactionDef def)
            => Settings.factionRules.TryGetValue(def.defName, out FactionRule rule) ? rule : DefaultRule(def);

        public static void SetRule(FactionDef def, FactionRule rule)
        {
            if (rule == DefaultRule(def)) Settings.factionRules.Remove(def.defName);
            else Settings.factionRules[def.defName] = rule;
        }

        public static TechLevel LevelFor(FactionDef def)
            => Settings.factionLevels.TryGetValue(def.defName, out TechLevel level) ? level : def.techLevel;

        public static void SetLevel(FactionDef def, TechLevel level)
        {
            if (level == def.techLevel) Settings.factionLevels.Remove(def.defName);
            else Settings.factionLevels[def.defName] = level;
        }

        public static bool LevelInRange(TechLevel level)
        {
            if (level == TechLevel.Undefined) return true;
            if (Settings.method == TechMethod.FixedRange)
                return (int)level >= Settings.fixedMin && (int)level <= Settings.fixedMax;
            TechLevel colony = ColonyLevel;
            if (colony == TechLevel.Undefined) return true;
            int difference = (int)level - (int)colony;
            return difference > 0
                ? Settings.levelsAhead < 0 || difference <= Settings.levelsAhead
                : Settings.levelsBehind < 0 || -difference <= Settings.levelsBehind;
        }

        public static bool Eligible(FactionDef def)
        {
            FactionRule rule = RuleFor(def);
            return rule == FactionRule.Always || rule == FactionRule.ByTech && LevelInRange(LevelFor(def));
        }

        public static bool Eligible(Faction faction) => Eligible(faction.def);

        // How far a level is from the allowed range, for choosing the closest faction when none is in range
        private static int Distance(TechLevel level)
        {
            int value = (int)level;
            if (Settings.method != TechMethod.FixedRange) return Math.Abs(value - (int)ColonyLevel);
            return value < Settings.fixedMin ? Settings.fixedMin - value : Math.Max(0, value - Settings.fixedMax);
        }

        public static bool TryChooseRaidFaction(IncidentWorker_RaidEnemy worker, IncidentParms parms, out Faction? faction)
            => TryChooseRaidFaction(parms, (f, desperate) => worker.FactionCanBeGroupSource(f: f, parms: parms, desperate: desperate), out faction);

        // canSource takes a faction and whether the pick is desperate, as a raid worker's FactionCanBeGroupSource does
        public static bool TryChooseRaidFaction(IncidentParms parms, Func<Faction, bool, bool> canSource, out Faction? faction)
        {
            if (TryChoose(parms, canSource, false, Eligible, out faction) || TryChoose(parms, canSource, true, Eligible, out faction)) return true;
            if (TryChooseWithMorePoints(parms, canSource, false, out faction) || TryChooseWithMorePoints(parms, canSource, true, out faction)) return true;
            if (!Settings.keepRaids) return false;
            List<Faction> remaining = Find.FactionManager.AllFactions
                .Where(f => RuleFor(f.def) != FactionRule.Never && canSource(f, true))
                .ToList();
            while (remaining.Count > 0)
            {
                int closest = remaining.Min(f => Distance(LevelFor(f.def)));
                List<Faction> nearest = remaining.Where(f => Distance(LevelFor(f.def)) == closest).ToList();
                if (TryChoose(parms, canSource, true, nearest.Contains, out faction)) return true;
                remaining.RemoveAll(nearest.Contains);
            }
            faction = null;
            return false;
        }

        // Raises a raid too small for any faction in range to the points its cheapest raider costs
        private static bool TryChooseWithMorePoints(IncidentParms parms, Func<Faction, bool, bool> canSource, bool desperate, out Faction? faction)
        {
            faction = null;
            float points = parms.points;
            if (points <= 0f) return false;
            List<float> costs = Find.FactionManager.AllFactions
                .Where(f => !f.def.pawnGroupMakers.NullOrEmpty() && Eligible(f))
                .Select(f => f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat))
                .Where(cost => cost > points && cost < float.MaxValue)
                .Distinct()
                .OrderBy(cost => cost)
                .ToList();
            foreach (float cost in costs)
            {
                parms.points = cost;
                if (TryChoose(parms, canSource, desperate, Eligible, out faction)) return true;
            }
            parms.points = points;
            return false;
        }

        private static bool TryChoose(IncidentParms parms, Func<Faction, bool, bool> canSource, bool desperate, Predicate<Faction> allowed, out Faction? faction)
            => PawnGroupMakerUtility.TryGetRandomFactionForCombatPawnGroupWeighted(parms, out faction,
                f => allowed(f) && canSource(f, desperate),
                allowNonHostileToPlayer: true, allowHidden: true, allowDefeated: true);

        // Keeps a faction a mod picked if it's eligible, otherwise picks again from the same candidates
        public static bool TryRepick(Faction? picked, IEnumerable<Faction> candidates, out Faction? faction)
        {
            faction = picked;
            if (picked == null || Eligible(picked)) return true;
            return candidates.Where(Eligible).TryRandomElement(out faction);
        }

        public static bool IncidentAllowed(IncidentDef incident)
        {
            if (!incidentRules.TryGetValue(incident, out (bool limited, FactionDef? faction, TechLevel level) rule))
            {
                rule = ResolveIncidentRule(incident);
                incidentRules[incident] = rule;
            }
            if (!rule.limited) return true;
            if (rule.level == TechLevel.Undefined) return rule.faction == null || Eligible(rule.faction);
            return (rule.faction == null || RuleFor(rule.faction) != FactionRule.Never) && LevelInRange(rule.level);
        }

        private static (bool limited, FactionDef? faction, TechLevel level) ResolveIncidentRule(IncidentDef incident)
        {
            if (threatSources == null)
            {
                threatSources = new Dictionary<string, ThreatSourceDef>();
                foreach (ThreatSourceDef def in DefDatabase<ThreatSourceDef>.AllDefsListForReading) threatSources[def.incident] = def;
            }
            if (threatSources.TryGetValue(incident.defName, out ThreatSourceDef? source))
                return (true, DefDatabase<FactionDef>.GetNamedSilentFail(source.faction), source.techLevel);
            FactionDef? owner = IncidentOwner(incident);
            return (owner != null, owner, TechLevel.Undefined);
        }

        // Threats with no faction behind them follow the faction they belong to
        private static FactionDef? IncidentOwner(IncidentDef incident)
        {
            Type worker = incident.workerClass;
            if (worker == null) return null;
            if (typeof(IncidentWorker_MechCluster).IsAssignableFrom(worker) || typeof(IncidentWorker_CrashedShipPart).IsAssignableFrom(worker))
                return FactionDefOf.Mechanoid;
            if (typeof(IncidentWorker_Infestation).IsAssignableFrom(worker) || typeof(IncidentWorker_DeepDrillInfestation).IsAssignableFrom(worker))
                return FactionDefOf.Insect;
            return null;
        }
    }
}
