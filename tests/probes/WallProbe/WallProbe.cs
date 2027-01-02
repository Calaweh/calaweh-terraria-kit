using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WallProbe;

public class WallProbe : Mod;

/// <summary>
/// What a town wall can do with the rules of the game itself: background walls against monsters that appear, and openings that arrows
/// pass in one direction only. Builds everything high over the ground. Only with WALLS set.
/// </summary>
public class Recorder : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("WALLS");

	public static bool Crowded;

	private readonly List<string> lines = new();
	private IEnumerator<int> steps;
	private bool isDone;
	private static int middle, floor;

	public override void PostUpdateEverything()
	{
		Player player = Main.player[0];
		if (Folder == null || isDone || !player.active)
			return;
		player.statLife = player.statLifeMax2;
		steps ??= Steps(player).GetEnumerator();
		try
		{
			if (steps.MoveNext())
				return;
		}
		catch (Exception error) // Otherwise the steps just end, and the report looks as if nothing had been measured.
		{
			lines.Add("error\t" + error.ToString().Replace("\r", "").Replace("\n", " | "));
		}
		isDone = true;
		File.WriteAllLines($"{Folder}/report.new", lines);
		File.Move($"{Folder}/report.new", $"{Folder}/report.txt");
	}

	private void Say(params object[] parts) => lines.Add(string.Join("\t", parts.Select(part => FormattableString.Invariant($"{part}"))));

	private IEnumerable<int> Steps(Player player)
	{
		(middle, floor) = (Main.maxTilesX / 2 + 250, (int)Main.worldSurface - 60);
		for (int x = middle - 160; x <= middle + 160; x++)
		{
			for (int y = floor - 90; y < floor + 60; y++)
			{
				Tile tile = Main.tile[x, y];
				tile.ClearEverything();
				if (y >= floor)
					(tile.HasTile, tile.TileType) = (true, y == floor ? TileID.Grass : TileID.Dirt);
			}
		}
		yield return 0;
		foreach (bool isDay in new[] { true, false })
		{
			foreach ((int high, ushort wall) in new[] { (0, WallID.Wood), (1, WallID.Wood), (2, WallID.Wood), (20, WallID.Wood), (80, WallID.Wood), (80, WallID.DirtUnsafe) })
			{
				Appear(player, isDay, high, wall);
				yield return 0;
			}
		}
		Paint(0, 0);
		foreach (int step in Openings())
			yield return step;
	}

	private static void Paint(int high, ushort wall)
	{
		for (int x = middle - 160; x <= middle + 160; x++)
		{
			for (int y = floor - 90; y < floor; y++)
				Main.tile[x, y].WallType = y >= floor - high ? wall : (ushort)0;
		}
	}

	private void Appear(Player player, bool isDay, int high, ushort wall)
	{
		Paint(high, wall);
		player.position = new Vector2(middle * 16, floor * 16 - player.height);
		player.velocity = Vector2.Zero;
		(Main.dayTime, Main.time) = (isDay, 10000);
		var seen = new Dictionary<int, int>();
		int ground = 0;
		foreach (NPC npc in Main.ActiveNPCs)
			npc.active = false;
		Crowded = true;
		for (int i = 0; i < 6000; i++)
		{
			NPC.SpawnNPC();
			foreach (NPC npc in Main.ActiveNPCs)
			{
				seen[npc.type] = seen.GetValueOrDefault(npc.type) + 1;
				ground += npc.CountsAsACritter || npc.noGravity ? 0 : 1;
				npc.active = false;
			}
		}
		Crowded = false;
		Say("appear", isDay ? "day" : "night", WallID.Search.GetName(wall), high, ground, string.Join(" ", seen.OrderByDescending(pair => pair.Value).Take(5).Select(pair => $"{NPCID.Search.GetName(pair.Key)}:{pair.Value}")));
	}

	// The ways in which a block can be.
	private const int High = 13, Thickest = 3;

	private static readonly string[] Names = { "empty", "full", "half", "\\floor", "/floor", "/ceiling", "\\ceiling", "platform", "platform-half", "platform\\floor", "platform/floor", "platform/ceiling", "platform\\ceiling" };

	private static void Put(int x, int y, int kind)
	{
		Tile tile = Main.tile[x, y];
		tile.ClearEverything();
		if (kind == 0)
			return;
		bool isPlatform = kind >= 7;
		(tile.HasTile, tile.TileType) = (true, isPlatform ? TileID.Platforms : TileID.GrayBrick);
		int shape = isPlatform ? kind - 7 : kind - 1;
		tile.IsHalfBlock = shape == 1;
		tile.Slope = shape >= 2 ? (SlopeType)(shape - 1) : SlopeType.Solid;
	}

	private static int WallLeft => middle;
	private static int WallTop => floor - 60;

	/// <summary>A piece of wall, two thick, whose rows repeat the pattern; or full stone with the pattern only once in its middle.</summary>
	private static void Build(int[] pattern, int rows, bool isOnce, int width = 2)
	{
		for (int j = 0; j < High; j++)
		{
			for (int i = 0; i <= Thickest; i++)
				Put(WallLeft + i, WallTop + j, 0);
			for (int i = 0; i < width; i++)
			{
				int row = isOnce ? j - High / 2 : j % rows;
				Put(WallLeft + i, WallTop + j, row >= 0 && row < rows ? pattern[row * width + i] : 1);
			}
		}
	}

	private static readonly float[] Many = { -0.8f, -0.5f, -0.25f, 0, 0.25f, 0.5f, 0.8f };

	/// <returns>The part of the arrows that comes out on the other side.</returns>
	private static float Pass(int direction, float[] angles, int[] offsets, float[] speeds, int width, int type = ProjectileID.WoodenArrowFriendly)
	{
		int through = 0, all = 0;
		Vector2 center = new((WallLeft + width / 2f) * 16, (WallTop + High / 2) * 16);
		Projectile shot = Main.projectile[0];
		foreach (float speed in speeds)
		{
			foreach (float angle in angles)
			{
				foreach (int offset in offsets)
				{
					shot.SetDefaults(type);
					(shot.owner, shot.whoAmI, shot.damage) = (0, 0, 0);
					Vector2 way = new((float)Math.Cos(angle) * direction, (float)Math.Sin(angle));
					float distance = (width * 8 + 40) / Math.Abs(way.X);
					shot.Center = center + new Vector2(0, offset) - way * distance;
					shot.velocity = way * speed;
					shot.active = true;
					bool isThrough = false;
					for (int i = 0; i < 60 && shot.active && !isThrough; i++)
					{
						shot.Update(0);
						isThrough = shot.active && (shot.Center.X - center.X) * direction > width * 8 + 16;
					}
					shot.active = false;
					through += isThrough ? 1 : 0;
					all++;
				}
			}
		}
		return (float)through / all;
	}

	private static void Clear()
	{
		foreach (NPC npc in Main.ActiveNPCs)
			npc.active = false;
	}

	private static readonly int[] Monsters = { NPCID.Zombie, NPCID.BlueSlime, NPCID.BabySlime, NPCID.CaveBat, NPCID.EaterofSouls, NPCID.GoblinPeon };

	/// <summary>
	/// A closed room, cut in two by a wall. The player is in one half and a monster in the other: does it come through?
	/// </summary>
	private void Rooms(Player player, string name, int[] pattern, int width, int rows)
	{
		(Main.dayTime, Main.time) = (false, 10000);
		int bottom = floor - 20, top = bottom - 9;
		for (int x = WallLeft - 26; x <= WallLeft + 27; x++)
		{
			for (int y = top - 2; y <= bottom + 2; y++)
				Put(x, y, y < top || y >= bottom || x < WallLeft - 24 || x > WallLeft + 25 ? 1 : 0);
		}
		for (int y = top; y < bottom; y++)
		{
			for (int i = 0; i < width; i++)
			{
				Put(WallLeft + i, y, y >= bottom - rows ? pattern[i] : 1); // From the floor up.
			}
		}
		foreach (int direction in new[] { 1, -1 }) // Where the monster wants to go.
		{
			float line = (WallLeft + width / 2f) * 16;
			player.position = new Vector2(line + direction * 200, bottom * 16 - player.height);
			var came = new List<string>();
			foreach (int type in Monsters)
			{
				int through = 0;
				for (int n = 0; n < 8; n++)
				{
					Clear();
					int index = NPC.NewNPC(null, (int)(line - direction * (90 + 15 * n)), bottom * 16 - 4, type);
					NPC npc = Main.npc[index];
					for (int i = 0; i < 1500 && npc.active; i++)
					{
						npc.timeLeft = 1000;
						npc.UpdateNPC(index);
						player.statLife = player.statLifeMax2;
						if ((npc.Center.X - line) * direction <= width * 8 + npc.width / 2f + 4)
							continue;
						through++;
						break;
					}
					npc.active = false;
				}
				came.Add($"{NPCID.Search.GetName(type)}:{through}/8");
			}
			Vector2 a = new(line - 80, bottom * 16 - 42), b = new(line + 60, bottom * 16 - 42);
			Say("monsters", name, direction > 0 ? "to the right" : "to the left", string.Join(" ", came), "sight " + Collision.CanHitLine(a, 20, 20, b, 20, 40));
		}
	}

	private IEnumerable<int> Openings()
	{
		Player player = Main.player[0];
		Clear();
		foreach (int rows in new[] { 1, 2, 3, 4, 9 })
		{
			Rooms(player, rows + " rows of stairs + full", new[] { 10, 1 }, 2, rows);
			yield return 0;
		}
		Rooms(player, "full", new[] { 1, 1 }, 2, 9);
		yield return 0;
		Clear();
		int[] all = { -14, -10, -6, -2, 2, 6, 10, 14 };
		float[] speeds = { 7, 9.6f, 14 }, angles = { -1f, -0.8f, -0.6f, -0.4f, -0.2f, 0, 0.2f, 0.4f, 0.6f, 0.8f, 1f };
		const int Stairs = 10;
		foreach (int rows in new[] { 1, 2, 3, 4, 5, 13 })
		{
			foreach (int solid in new[] { 1, 2, Thickest })
			{
				Stack(rows, Stairs, solid);
				Say("stairs", rows, solid, "out", string.Join(" ", angles.Select(angle => $"{Pass(1, new[] { angle }, all, speeds, solid + 1):0.00}")), "in", $"{Pass(-1, angles, all, speeds, solid + 1):0.000}");
			}
			yield return 0;
		}
		Stack(13, Stairs, 1);
		foreach (int type in new[] { ProjectileID.WoodenArrowHostile, ProjectileID.FlamingArrow, ProjectileID.CursedFlameHostile, ProjectileID.GoldenShowerHostile, ProjectileID.PinkLaser, ProjectileID.BulletDeadeye, ProjectileID.RocketSkeleton, ProjectileID.SniperBullet, ProjectileID.JestersArrow, ProjectileID.FireArrow, ProjectileID.Bullet })
			Say("shots", ProjectileID.Search.GetName(type), "out", Pass(1, Many, all, speeds, 2, type), "in", Pass(-1, Many, all, speeds, 2, type));
		// The slit, straight behind it.
		foreach (int kind in new[] { 0, 7 })
		{
			Build(new[] { kind, kind }, 1, true);
			Say("slit", Names[kind], string.Join(" ", angles.Select(angle => $"{Pass(1, new[] { angle }, new[] { 6, 8, 10 }, speeds, 2):0.00}")));
		}
	}

	/// <summary>Full stone, with this many rows of stairs behind the last blocks in its middle.</summary>
	private static void Stack(int rows, int stairs, int solid)
	{
		for (int j = 0; j < High; j++)
		{
			for (int i = 0; i <= Thickest; i++)
				Put(WallLeft + i, WallTop + j, i == 0 && Math.Abs(j - High / 2 + (rows % 2 == 0 ? 0.5f : 0)) < rows / 2f ? stairs : i <= solid ? 1 : 0);
		}
	}
}

public class Rate : GlobalNPC
{
	public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
	{
		if (Recorder.Crowded)
			(spawnRate, maxSpawns) = (1, 200);
	}
}
