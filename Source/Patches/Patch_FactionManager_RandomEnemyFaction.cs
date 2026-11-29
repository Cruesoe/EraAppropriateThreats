using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace EraAppropriateThreats
{
    // Only inside the methods in Patch_EnemyPickScope; the original pick stays when no faction in range fits
    [HarmonyPatch]
    public static class Patch_FactionManager_RandomEnemyFaction
    {
        public static bool Prepare() => Patch_EnemyPickScope.Prepare();

        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(FactionManager), nameof(FactionManager.RandomEnemyFaction));
            yield return AccessTools.Method(typeof(FactionManager), nameof(FactionManager.RandomRaidableEnemyFaction));
        }

        public static void Postfix(FactionManager __instance, MethodBase __originalMethod, bool allowHidden, bool allowDefeated,
            bool allowNonHumanlike, TechLevel minTechLevel, ref Faction __result)
        {
            if (Patch_EnemyPickScope.Depth == 0 || __result == null || TechPolicy.Eligible(__result)) return;
            bool raidable = __originalMethod.Name == nameof(FactionManager.RandomRaidableEnemyFaction);
            if (__instance.GetFactions(allowHidden, allowDefeated, allowNonHumanlike, minTechLevel)
                .Where(f => f.HostileTo(Faction.OfPlayer) && (!raidable || !f.def.pawnGroupMakers.NullOrEmpty()) && TechPolicy.Eligible(f))
                .TryRandomElement(out Faction eligible))
            {
                __result = eligible;
            }
        }
    }
}
