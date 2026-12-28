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

        private const float FactionRowHeight = 30f;
        private const float FactionButtonWidth = 130f;

        private static Vector2 optionsScroll;
        private static Vector2 factionsScroll;
        private static float optionsHeight = 1200f;
        private static bool showMore;
        private static List<(FactionDef def, string label)>? factionRows;
        private static readonly Dictionary<string, string> TruncatedLabels = new Dictionary<string, string>();
        private static string[]? levelLabels;
        private static string alwaysLabel = "";
        private static string neverLabel = "";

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
            Rect options = inRect.LeftPartPixels(Mathf.Floor(inRect.width * 0.5f) - 8f);
            Rect factions = inRect.RightPartPixels(inRect.width - options.width - 16f);
            DrawScrolled(options, ref optionsScroll, ref optionsHeight, DrawOptions);
            Widgets.DrawMenuSection(factions);
            DrawFactions(factions.ContractedBy(10f));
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

        private static void DrawOptions(Listing_Standard listing)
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
            if (listing.ButtonText((showMore ? "EAT_HideOptions" : "EAT_MoreOptions").Translate())) showMore = !showMore;
            if (!showMore) return;
            listing.Gap();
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

        private static void DrawFactions(Rect rect)
        {
            CacheFactionLabels();
            Listing_Standard header = new Listing_Standard { maxOneColumn = true };
            header.Begin(rect);
            header.Label("EAT_FactionsHeader".Translate());
            header.Label("EAT_FactionsNote".Translate());
            float top = header.CurHeight + 4f;
            header.End();

            Rect reset = rect.BottomPartPixels(FactionRowHeight);
            Rect list = new Rect(rect.x, rect.y + top, rect.width, rect.height - top - reset.height - 8f);
            Rect view = new Rect(0f, 0f, list.width - 20f, factionRows!.Count * FactionRowHeight);
            Widgets.BeginScrollView(list, ref factionsScroll, view);
            int first = Mathf.Max(0, Mathf.FloorToInt(factionsScroll.y / FactionRowHeight));
            int last = Mathf.Min(factionRows.Count - 1, Mathf.FloorToInt((factionsScroll.y + list.height) / FactionRowHeight));
            for (int i = first; i <= last; i++)
                DrawFaction(new Rect(0f, i * FactionRowHeight, view.width, FactionRowHeight), factionRows[i].def, factionRows[i].label);
            Widgets.EndScrollView();

            if (Widgets.ButtonText(reset, "EAT_ResetRules".Translate()))
            {
                Settings.factionRules.Clear();
                Settings.factionLevels.Clear();
                raidersText = null;
            }
        }

        // Mechanoids and insects go first because mech clusters, crashed ship parts and infestations follow them
        private static void CacheFactionLabels()
        {
            if (factionRows != null) return;
            factionRows = DefDatabase<FactionDef>.AllDefs
                .Where(d => !d.isPlayer && CanRaid(d))
                .OrderBy(d => d == FactionDefOf.Mechanoid ? 0 : d == FactionDefOf.Insect ? 1 : 2)
                .ThenBy(d => d.techLevel).ThenBy(d => d.defName)
                .Select(d => (d, d.label.NullOrEmpty() ? d.defName : d.LabelCap.ToString()))
                .ToList();
            levelLabels = ((TechLevel[])Enum.GetValues(typeof(TechLevel))).Select(l => l.ToStringHuman().CapitalizeFirst()).ToArray();
            alwaysLabel = "EAT_RuleAlways".Translate();
            neverLabel = "EAT_RuleNever".Translate();
        }

        private static void DrawFaction(Rect row, FactionDef def, string label)
        {
            Widgets.DrawHighlightIfMouseover(row);
            Rect name = new Rect(row.x + 4f, row.y, row.width - FactionButtonWidth - 12f, row.height);
            TextAnchor anchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(name, label.Truncate(name.width, TruncatedLabels));
            Text.Anchor = anchor;
            if (Mouse.IsOver(name)) TooltipHandler.TipRegion(name, FactionTip(def, label));
            Rect button = new Rect(row.xMax - FactionButtonWidth, row.y + 1f, FactionButtonWidth, row.height - 2f);
            if (Widgets.ButtonText(button, ChoiceLabel(TechPolicy.RuleFor(def), TechPolicy.LevelFor(def))))
                Find.WindowStack.Add(new FloatMenu(FactionOptions(def)));
        }

        private static string FactionTip(FactionDef def, string label)
            => def == FactionDefOf.Mechanoid ? "EAT_MechanoidTip".Translate()
                : def == FactionDefOf.Insect ? "EAT_InsectTip".Translate()
                : label;

        // A faction with no tech level is always in range
        private static string ChoiceLabel(FactionRule rule, TechLevel level)
            => rule == FactionRule.Never ? neverLabel
                : rule == FactionRule.Always || level == TechLevel.Undefined ? alwaysLabel
                : levelLabels![(int)level];

        private static List<FloatMenuOption> FactionOptions(FactionDef def)
        {
            string defaultLabel = ChoiceLabel(TechPolicy.DefaultRule(def), def.techLevel);
            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                Option(def, FactionRule.Always, def.techLevel, defaultLabel),
                Option(def, FactionRule.Never, def.techLevel, defaultLabel)
            };
            for (TechLevel level = TechLevel.Animal; level <= TechLevel.Archotech; level++)
                options.Add(Option(def, FactionRule.ByTech, level, defaultLabel));
            return options;
        }

        private static FloatMenuOption Option(FactionDef def, FactionRule rule, TechLevel level, string defaultLabel)
        {
            string label = ChoiceLabel(rule, level);
            return new FloatMenuOption(label == defaultLabel ? "EAT_ChoiceDefault".Translate(label).ToString() : label, () =>
            {
                TechPolicy.SetRule(def, rule);
                TechPolicy.SetLevel(def, level);
                raidersText = null;
            });
        }

        private static bool CanRaid(FactionDef def)
            => def.pawnGroupMakers != null && def.pawnGroupMakers.Any(m => m.kindDef == PawnGroupKindDefOf.Combat);
    }
}
