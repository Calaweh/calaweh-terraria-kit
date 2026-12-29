using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.ModLoader;

namespace VillageProbe;

/// <summary>Does every monster of ours have what the game gives to its own?</summary>
public partial class Recorder
{
	private const string Banner = "banner", Bestiary = "bestiary", Drops = "drops";
	private const string Example = "only an example for /monsters", SameKind = "a leader of others that have an entry";

	/// <summary>What a monster does without, and why.</summary>
	private static readonly Dictionary<string, (string[] What, string Why)> without = new()
	{
		["MonsterKit/Loner"] = (new[] { Bestiary }, Example),
		["MonsterKit/Captain"] = (new[] { Bestiary }, Example),
		["MonsterKit/Recruit"] = (new[] { Bestiary }, Example),
		["MonsterKit/Soldier"] = (new[] { Bestiary }, Example),
		["MonsterKit/Swarmer"] = (new[] { Bestiary, Drops }, Example + ", and the ravens of the game drop nothing either"),
		["MonsterKit/Hunter"] = (new[] { Bestiary }, Example),
		["MonsterKit/PackHunter"] = (new[] { Bestiary }, Example),
		["MonsterKit/MageTwins"] = (new[] { Bestiary }, SameKind),
		["MonsterKit/GoblinRaid"] = (new[] { Bestiary }, SameKind),
	};

	private static IEnumerable<string> LacksOf(ModNPC monster)
	{
		if (monster.Banner <= 0 || monster.BannerItem <= 0)
			yield return Banner;
		if (!Main.BestiaryDB.FindEntryByNPCID(monster.Type).Info.Any(info => info is FlavorTextBestiaryInfoElement))
			yield return Bestiary;
		if (Main.ItemDropsDB.GetRulesForNPCID(monster.Type, false).Count == 0)
			yield return Drops;
	}

	private void CheckMonsters()
	{
		// Whatever hurts players. Residents, sheep, lifts and the heart of a village do not.
		var monsters = ModContent.GetContent<ModNPC>().Where(npc => npc.Mod.Name is not ("ModLoader" or "SubworldLibrary") && npc.NPC.damage > 0 && !npc.NPC.friendly).ToList();
		var wrong = new List<string>();
		foreach (ModNPC monster in monsters)
		{
			string[] excused = without.TryGetValue(monster.FullName, out var reason) ? reason.What : Array.Empty<string>();
			wrong.AddRange(LacksOf(monster).Except(excused).Select(what => $"{monster.FullName} has no {what}"));
			wrong.AddRange(excused.Except(LacksOf(monster)).Select(what => $"{monster.FullName} has a {what} by now"));
		}
		Say("GA6", $"{monsters.Count} monsters, what they lack: {string.Join(", ", wrong)}", wrong.Count);
		Say("GA6", "monsters that were looked at, fewer than expected", Math.Max(0, 15 - monsters.Count));
	}
}
