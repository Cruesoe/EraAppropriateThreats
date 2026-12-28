using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace EraAppropriateThreats
{
    public class ThreatsMod : Mod
    {
        public static ThreatSettings Settings = null!;

        private static Vector2 generalScroll;
        private static Vector2 factionsScroll;
        private static float generalHeight = 1200f;
        private static float factionsHeight = 1200f;
        private static bool showFactions;
        private static List<TabRecord>? tabs;
        private static List<(FactionDef def, string label)>? factionRows;
        private static string[]? ruleLabels;
        private static string[]? levelLabels;

        private const int StatusRefreshMs = 1000;
        private static System.WeakReference<Game>? statusGame;
        private static int statusTime;
        private static string? colonyLevelText;
        private static string? raidersText;

        public ThreatsMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<ThreatSettings>();
            ApplyPatches();
        }

        // Each class is patched on its own, so a changed optional mod only loses its own patch
        private static void ApplyPatches()
        {
            Harmony harmony = new Harmony("cruesoe.eraappropriatethreats");
            foreach (Type type in AccessTools.GetTypesFromAssembly(typeof(ThreatsMod).Assembly))
            {
                if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception e)
                {
                    Log.Warning("[Era Appropriate Threats] Could not apply " + type.Name + ": " + e.Message);
                }
            }
        }

        public override string SettingsCategory() => "Era Appropriate Threats";

        public override void WriteSettings()
        {
            base.WriteSettings();
            TechPolicy.Invalidate();
        }

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Rect body = inRect;
            body.yMin += TabDrawer.TabHeight;
            tabs ??= new List<TabRecord>
            {
                new TabRecord("EAT_TabGeneral".Translate(), () => showFactions = false, () => !showFactions),
                new TabRecord("EAT_TabFactions".Translate(), () => showFactions = true, () => showFactions)
            };
            Widgets.DrawMenuSection(body);
            TabDrawer.DrawTabs(body, tabs);
            body = body.ContractedBy(10f);
            if (showFactions) DrawScrolled(body, ref factionsScroll, ref factionsHeight, DrawFactions);
            else DrawScrolled(body, ref generalScroll, ref generalHeight, DrawGeneral);
        }

        private static void DrawScrolled(Rect rect, ref Vector2 scroll, ref float height, Action<Listing_Standard> draw)
        {
            Rect view = new Rect(0f, 0f, rect.width - 20f, height);
            Widgets.BeginScrollView(rect, ref scroll, view);
            Listing_Standard listing = new Listing_Standard { maxOneColumn = true };
            listing.Begin(view);
            draw(listing);
            height = listing.CurHeight + 12f;
            listing.End();
            Widgets.EndScrollView();
        }

        private static void DrawGeneral(Listing_Standard listing)
        {
            DrawStatus(listing);
            TechMethod method = Settings.method;
            float percent = Settings.researchPercent;
            (int, int, int, int) range = (Settings.levelsAhead, Settings.levelsBehind, Settings.fixedMin, Settings.fixedMax);
            DrawMethod(listing);
            if (Settings.method != method || Settings.researchPercent != percent)
            {
                TechPolicy.Invalidate();
                raidersText = null;
            }
            if (range != (Settings.levelsAhead, Settings.levelsBehind, Settings.fixedMin, Settings.fixedMax)) raidersText = null;
            listing.GapLine();
            DrawFilters(listing);
        }

        private static void DrawStatus(Listing_Standard listing)
        {
            if (!TechPolicy.InGame)
            {
                listing.Label("EAT_NotInGame".Translate());
                listing.GapLine();
                return;
            }
            RefreshStatus();
            if (Settings.method != TechMethod.FixedRange) listing.Label(colonyLevelText);
            listing.Label(raidersText);
            listing.Label("EAT_TemperatureNote".Translate());
            listing.GapLine();
        }

        private static void RefreshStatus()
        {
            Game game = Current.Game;
            int now = Environment.TickCount;
            if (raidersText != null && statusGame != null && statusGame.TryGetTarget(out Game? previous) && previous == game
                && now - statusTime < StatusRefreshMs) return;
            statusGame = new System.WeakReference<Game>(game);
            statusTime = now;
            colonyLevelText = "EAT_ColonyLevel".Translate(TechPolicy.ColonyLevel.ToStringHuman());
            string names = Find.FactionManager.AllFactions
                .Where(f => !f.IsPlayer && !f.defeated && !f.deactivated && !f.temporary && f.HostileTo(Faction.OfPlayer) && CanRaid(f.def) && TechPolicy.Eligible(f))
                .Select(f => f.Name)
                .ToCommaList();
            raidersText = "EAT_EligibleRaiders".Translate(names.NullOrEmpty() ? "EAT_None".Translate().ToString() : names);
        }

        private static void DrawMethod(Listing_Standard listing)
        {
            listing.Label("EAT_MethodHeader".Translate());
            Method(listing, TechMethod.ResearchPercent, "EAT_MethodPercent", "EAT_MethodPercentTip");
            if (Settings.method == TechMethod.ResearchPercent)
            {
                listing.Label("EAT_Percent".Translate(Settings.researchPercent.ToStringPercent()));
                Settings.researchPercent = Mathf.Round(listing.Slider(Settings.researchPercent, 0.05f, 1f) * 20f) / 20f;
            }
            Method(listing, TechMethod.HighestResearched, "EAT_MethodHighest", "EAT_MethodHighestTip");
            Method(listing, TechMethod.ColonyLevel, "EAT_MethodColony", "EAT_MethodColonyTip");
            Method(listing, TechMethod.FixedRange, "EAT_MethodFixed", "EAT_MethodFixedTip");
            listing.Gap();
            if (Settings.method == TechMethod.FixedRange)
            {
                listing.Label("EAT_FixedMin".Translate(((TechLevel)Settings.fixedMin).ToStringHuman()));
                Settings.fixedMin = Mathf.RoundToInt(listing.Slider(Settings.fixedMin, 1f, 7f));
                listing.Label("EAT_FixedMax".Translate(((TechLevel)Settings.fixedMax).ToStringHuman()));
                Settings.fixedMax = Mathf.Max(Settings.fixedMin, Mathf.RoundToInt(listing.Slider(Settings.fixedMax, 1f, 7f)));
                return;
            }
            listing.Label("EAT_LevelsAhead".Translate(LevelsLabel(Settings.levelsAhead)));
            Settings.levelsAhead = Mathf.RoundToInt(listing.Slider(Settings.levelsAhead, -1f, 6f));
            listing.Label("EAT_LevelsBehind".Translate(LevelsLabel(Settings.levelsBehind)));
            Settings.levelsBehind = Mathf.RoundToInt(listing.Slider(Settings.levelsBehind, -1f, 6f));
        }

        private static void Method(Listing_Standard listing, TechMethod method, string label, string tip)
        {
            if (listing.RadioButton(label.Translate(), Settings.method == method, 0f, tip.Translate()))
                Settings.method = method;
        }

        private static string LevelsLabel(int levels) => levels < 0 ? "EAT_Any".Translate().ToString() : levels.ToString();

        private static void DrawFilters(Listing_Standard listing)
        {
            listing.CheckboxLabeled("EAT_FilterRaids".Translate(), ref Settings.filterRaids, "EAT_FilterRaidsTip".Translate());
            RaidOption(listing, "EAT_KeepRaids", "EAT_KeepRaidsTip", ref Settings.keepRaids);
            DrawOutOfRangeChance(listing);
            listing.CheckboxLabeled("EAT_FilterIncidents".Translate(), ref Settings.filterIncidents, "EAT_FilterIncidentsTip".Translate());
            listing.CheckboxLabeled("EAT_FilterQuestSites".Translate(), ref Settings.filterQuestSites, "EAT_FilterQuestSitesTip".Translate());
            RaidOption(listing, "EAT_ReplaceQuestRaiders", "EAT_ReplaceQuestRaidersTip", ref Settings.replaceQuestRaiders);
            listing.CheckboxLabeled("EAT_FilterVisitors".Translate(), ref Settings.filterVisitors, "EAT_FilterVisitorsTip".Translate());
        }

        private static void RaidOption(Listing_Standard listing, string label, string tip, ref bool value)
        {
            Rect row = listing.GetRect(Text.LineHeight);
            listing.Gap(listing.verticalSpacing);
            Widgets.CheckboxLabeled(row, label.Translate(), ref value, !Settings.filterRaids);
            TooltipHandler.TipRegion(row, (Settings.filterRaids ? tip : "EAT_RequiresLimitRaids").Translate());
        }

        private static void DrawOutOfRangeChance(Listing_Standard listing)
        {
            string tip = (Settings.filterRaids ? "EAT_OutOfRangeChanceTip" : "EAT_RequiresLimitRaids").Translate();
            Color color = GUI.color;
            if (!Settings.filterRaids) GUI.color = Color.gray;
            listing.Label("EAT_OutOfRangeChance".Translate(Settings.outOfRangeChance.ToStringPercent()), tooltip: tip);
            float chance = Mathf.Round(listing.Slider(Settings.outOfRangeChance, 0f, 1f) * 20f) / 20f;
            GUI.color = color;
            if (Settings.filterRaids) Settings.outOfRangeChance = chance;
        }

        private static void DrawFactions(Listing_Standard listing)
        {
            listing.Label("EAT_FactionsHeader".Translate());
            factionRows ??= DefDatabase<FactionDef>.AllDefs
                .Where(d => !d.isPlayer && CanRaid(d))
                .OrderBy(d => d.techLevel).ThenBy(d => d.defName)
                .Select(d => (d, d.label.NullOrEmpty() ? d.defName : d.LabelCap.ToString()))
                .ToList();
            ruleLabels ??= ((FactionRule[])Enum.GetValues(typeof(FactionRule))).Select(r => ("EAT_Rule" + r).Translate().ToString()).ToArray();
            levelLabels ??= ((TechLevel[])Enum.GetValues(typeof(TechLevel))).Select(l => l.ToStringHuman().CapitalizeFirst()).ToArray();
            foreach ((FactionDef def, string label) in factionRows)
            {
                Rect row = listing.GetRect(30f);
                Widgets.Label(row.LeftPartPixels(row.width - 300f), label);
                FactionRule rule = TechPolicy.RuleFor(def);
                DrawFactionLevel(new Rect(row.xMax - 290f, row.y, 140f, row.height), def, rule == FactionRule.ByTech);
                if (Widgets.ButtonText(row.RightPartPixels(140f), ruleLabels[(int)rule]))
                {
                    TechPolicy.SetRule(def, (FactionRule)(((int)rule + 1) % ruleLabels.Length));
                    raidersText = null;
                }
            }
            listing.Gap();
            if (listing.ButtonText("EAT_ResetRules".Translate()))
            {
                Settings.factionRules.Clear();
                Settings.factionLevels.Clear();
                raidersText = null;
            }
        }

        private static void DrawFactionLevel(Rect rect, FactionDef def, bool active)
        {
            Color color = GUI.color;
            if (!active) GUI.color = Color.gray;
            bool clicked = Widgets.ButtonText(rect, levelLabels![(int)TechPolicy.LevelFor(def)], active: active);
            GUI.color = color;
            if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, (active ? "EAT_FactionLevelTip" : "EAT_RequiresByTech").Translate());
            if (clicked && active) Find.WindowStack.Add(new FloatMenu(LevelOptions(def)));
        }

        private static List<FloatMenuOption> LevelOptions(FactionDef def)
        {
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (TechLevel level = TechLevel.Undefined; level <= TechLevel.Archotech; level++)
            {
                if (level == TechLevel.Undefined && def.techLevel != TechLevel.Undefined) continue;
                TechLevel choice = level;
                string label = levelLabels![(int)level];
                options.Add(new FloatMenuOption(level == def.techLevel ? "EAT_LevelDefault".Translate(label).ToString() : label, () =>
                {
                    TechPolicy.SetLevel(def, choice);
                    raidersText = null;
                }));
            }
            return options;
        }

        private static bool CanRaid(FactionDef def)
            => def.pawnGroupMakers != null && def.pawnGroupMakers.Any(m => m.kindDef == PawnGroupKindDefOf.Combat);
    }
}
