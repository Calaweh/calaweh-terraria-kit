using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Examples;
using PathKit.Core;
using PathKit.Game;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterProbe;

/// <summary>Monsters below a cliff, the player on top of it. The only way is a rope. For way_test.py, only with WAYS set.</summary>
public class WayProbe : ModSystem
{
	private const int Wide = 160, High = 60, Cliff = 14, Monsters = 100, Seconds = 60;

	private static readonly string Path = Environment.GetEnvironmentVariable("WAYS");
	private readonly List<string> lines = new();
	private int wait;

	public override void PostUpdateEverything()
	{
		if (Path == null || !Main.player[0].active || ++wait != 60)
			return;
		(int left, int floor) = (Main.spawnTileX + 100, 160);
		Build(left, floor);
		Hunt("one", left, floor, 1);
		Hunt("hundred", left, floor, Monsters);
		PathKit.PathConfig rules = PathKit.PathConfig.Rules;
		(bool town, bool wild) = (rules.TownPeopleFindWays, rules.MonstersFindWays);
		foreach (bool isOn in new[] { false, true })
		{
			(rules.TownPeopleFindWays, rules.MonstersFindWays) = (isOn, isOn);
			(Main.dayTime, Main.time) = (false, 5000);
			Hunt(isOn ? "zombies" : "zombies-off", left, floor, 10, 40, NPCID.Zombie);
			Hunt(isOn ? "guide" : "guide-off", left, floor, 1, 60, NPCID.Guide);
		}
		(rules.TownPeopleFindWays, rules.MonstersFindWays) = (town, wild);
		WorldGen.PlaceTile(left + 78, floor - 5, TileID.Stone, mute: true, forced: true); // The rope is cut.
		Main.tile[left + 78, floor - 5].ClearTile();
		for (int y = floor - Cliff; y < floor; y++)
			Main.tile[left + 78, y].ClearTile();
		Hunt("cut", left, floor, 1, 10);
		File.WriteAllLines(Path + ".part", lines);
		File.Move(Path + ".part", Path);
	}

	private static void Build(int left, int floor)
	{
		for (int x = left; x < left + Wide; x++)
		{
			for (int y = floor - High; y < floor + 10; y++)
			{
				Main.tile[x, y].ClearEverything();
				if (y >= floor || x >= left + 80 && y >= floor - Cliff || x == left || x == left + Wide - 1)
					WorldGen.PlaceTile(x, y, TileID.Stone, mute: true, forced: true);
			}
		}
		for (int y = floor - Cliff - 1; y < floor; y++)
			Put(left + 78, y, TileID.Rope);
		Put(left + 77, floor - Cliff, TileID.Platforms);
		Put(left + 79, floor - Cliff, TileID.Platforms);

		static void Put(int x, int y, ushort type)
		{
			Tile tile = Main.tile[x, y];
			(tile.HasTile, tile.TileType) = (true, type);
		}
	}

	private void Hunt(string name, int left, int floor, int count, int seconds = Seconds, int type = 0)
	{
		Player player = Main.player[0];
		var place = new Vector2((left + 130) * 16, (floor - Cliff) * 16 - player.height);
		List<NPC> monsters = Enumerable.Range(0, count).Select(i => NPC.NewNPCDirect(null, (left + 5 + i * 60 / count) * 16, floor * 16, type > 0 ? type : ModContent.NPCType<Soldier>())).ToList();
		if (type == NPCID.Guide)
			monsters.ForEach(guide => (guide.homeless, guide.homeTileX, guide.homeTileY) = (false, left + 130, floor - Cliff));
		var there = new HashSet<NPC>();
		var planning = new List<double>();
		long begin = Stopwatch.GetTimestamp();
		int updates = 0;
		for (; updates < seconds * 60 && there.Count < count; updates++)
		{
			(player.position, player.velocity) = (place, Vector2.Zero);
			Paths.Planner?.Update(Paths.Budget); // The game does it before its NPCs.
			planning.Add(Paths.Planner?.Time ?? 0);
			foreach (NPC monster in monsters)
			{
				(monster.target, monster.timeLeft) = (player.whoAmI, 600);
				monster.UpdateNPC(monster.whoAmI);
				if (Math.Abs(monster.Center.X - player.Center.X) < 160 && Math.Abs(monster.Bottom.Y - player.Bottom.Y) < 48)
					there.Add(monster);
			}
		}
		double time = Stopwatch.GetElapsedTime(begin).TotalMilliseconds / updates;
		planning.Sort();
		lines.Add(FormattableString.Invariant($"{name} {count} {there.Count} {updates / 60.0:F1} {time:F3} {planning.Average():F4} {planning[(int)(planning.Count * 0.99)]:F3} {planning[^1]:F3} {Paths.Planner.Fields} {(Walker.Of(monsters[0]).IsBlocked ? 1 : 0)}"));
		foreach (NPC monster in monsters.Where(monster => !there.Contains(monster)).Take(5))
			lines.Add($"# {name}: {monster.Bottom / 16} {Walker.Of(monster)}");
		monsters.ForEach(monster => monster.active = false);
	}
}
