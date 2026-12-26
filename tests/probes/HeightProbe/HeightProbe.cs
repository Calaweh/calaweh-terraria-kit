using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using WorldTravel.Worlds;

namespace HeightProbe;

public class HeightProbe : Mod;

/// <summary>A map that is a cave from top to bottom, with half of the usual gravity.</summary>
public class CaveWorld : CustomWorld
{
	public override int Width => 600;
	public override int Height => 800;
	public override bool AllUnderground => true;
	public override float Gravity => 0.5f;
	public override List<GenPass> Tasks => Caves.Tasks();
}

/// <summary>The same map as a world of another mod. Here everything must stay as the game does it.</summary>
public class PlainWorld : Subworld
{
	public override int Width => 600;
	public override int Height => 800;
	public override bool NormalUpdates => true;
	public override List<GenPass> Tasks => Caves.Tasks();
}

public static class Caves
{
	public static List<GenPass> Tasks() => new()
	{
		new PassLegacy("Caves", (_, _) =>
		{
			Main.worldSurface = 300;
			Main.rockLayer = 400;
			for (int x = 0; x < Main.maxTilesX; x++)
			{
				for (int y = 0; y < Main.maxTilesY; y++)
				{
					bool open = x > 50 && x < 550 && (y > 45 && y < 100 || y > 660 && y < 720);
					Tile tile = Main.tile[x, y];
					if (!open || y % 14 == 0 && x % 40 < 25)
						(tile.HasTile, tile.TileType) = (true, TileID.Stone);
				}
			}
			Main.spawnTileX = 300;
			Main.spawnTileY = 97;
		}),
	};
}

/// <summary>Measures water, gravity, zones and monsters at the top and the bottom of the world, once a player is there. Only with HEIGHT set.</summary>
public class Recorder : ModSystem
{
	private const int Top = 60, WaterTime = 900, SpawnCalls = 3000;
	private static readonly string Folder = Environment.GetEnvironmentVariable("HEIGHT");

	public static bool Crowded;

	private readonly List<string> lines = new();
	private int time;
	private NPC high, low;
	private Rectangle deepBox, middleBox;

	private static int Bottom => Main.maxTilesY - 100;

	public override void PostUpdateEverything()
	{
		Player player = Main.player[0].active ? Main.player[0] : Main.player.FirstOrDefault(p => p.active);
		if (Folder == null || player == null || player.dead || lines.Count > 0 && time < 0)
			return;
		player.statLife = player.statLifeMax2;
		switch (time++)
		{
			case 60:
				deepBox = Box(Main.maxTilesX / 2, Bottom + 40);
				middleBox = Box(Main.maxTilesX / 2, Main.maxTilesY / 2);
				Say("water-before", Water(deepBox), Water(middleBox));
				Main.dayTime = false;
				Main.StartRain();
				high = Drop(Top);
				low = Drop(Main.spawnTileY - 12);
				Put(player, Top);
				break;
			case 61:
				Say("player-top", player.gravity / Player.defaultGravity);
				Put(player, Main.spawnTileY - 5);
				break;
			case 62:
				Say("player-ground", player.gravity / Player.defaultGravity);
				Say("monster-top", high.gravity / 0.3f);
				Say("monster-ground", low.gravity / 0.3f);
				high.active = low.active = false;
				Look(player, "top", Top);
				Look(player, "bottom", Bottom);
				break;
			case 60 + WaterTime:
				Say("water-after", Water(deepBox), Water(middleBox));
				Say("missing", HeightRules.Missing);
				File.WriteAllLines($"{Folder}/{SubworldSystem.Current?.Name ?? "Main"}.new", lines);
				File.Move($"{Folder}/{SubworldSystem.Current?.Name ?? "Main"}.new", $"{Folder}/{SubworldSystem.Current?.Name ?? "Main"}.txt", true);
				time = -1;
				break;
		}
	}

	private void Say(string what, params object[] values) => lines.Add(what + " " + string.Join(" ", values.Select(v => FormattableString.Invariant($"{v}"))));

	private static void Put(Player player, int row)
	{
		player.position = new Vector2(Main.maxTilesX / 2 * 16, row * 16);
		player.velocity = Vector2.Zero;
	}

	private static NPC Drop(int row)
	{
		int x = Main.maxTilesX / 2 + 8;
		for (int i = x - 3; i <= x + 3; i++)
		{
			for (int j = row - 3; j < row + 6; j++)
				Main.tile[i, j].ClearEverything();
		}
		return NPC.NewNPCDirect(null, x * 16, row * 16, NPCID.Bunny);
	}

	/// <summary>A closed basin whose left half is full, so that the water has to flow.</summary>
	private static Rectangle Box(int left, int top)
	{
		var box = new Rectangle(left, top, 14, 8);
		for (int x = box.Left; x < box.Right; x++)
		{
			for (int y = box.Top; y < box.Bottom; y++)
			{
				Tile tile = Main.tile[x, y];
				tile.ClearEverything();
				if (x == box.Left || x == box.Right - 1 || y == box.Top || y == box.Bottom - 1)
					(tile.HasTile, tile.TileType) = (true, TileID.Stone);
				else if (x < box.Center.X)
					tile.LiquidAmount = 255;
			}
		}
		for (int x = box.Left + 1; x < box.Center.X; x++)
		{
			for (int y = box.Top + 1; y < box.Bottom - 1; y++)
				Liquid.AddWater(x, y);
		}
		return box;
	}

	private static int Water(Rectangle box)
	{
		int sum = 0;
		for (int x = box.Left; x < box.Right; x++)
		{
			for (int y = box.Top; y < box.Bottom; y++)
				sum += Main.tile[x, y].LiquidAmount;
		}
		return sum;
	}

	private void Look(Player player, string place, int row)
	{
		Put(player, row);
		try
		{
			player.UpdateBiomes();
		}
		catch (NullReferenceException)
		{
			// After the zones it wants to draw, which a server cannot.
		}
		Say(place + "-zones", player.ZoneSkyHeight ? 1 : 0, player.ZoneUnderworldHeight ? 1 : 0, player.ZoneOverworldHeight ? 1 : 0);

		var seen = new Dictionary<int, int>();
		bool[] before = Main.npc.Select(n => n.active).ToArray();
		Crowded = true;
		for (int i = 0; i < SpawnCalls; i++)
		{
			NPC.SpawnNPC();
			for (int n = 0; n < Main.maxNPCs; n++)
			{
				if (!Main.npc[n].active || before[n])
					continue;
				seen[Main.npc[n].type] = seen.GetValueOrDefault(Main.npc[n].type) + 1;
				Main.npc[n].active = false;
			}
		}
		Crowded = false;
		Say(place + "-monsters", seen.OrderByDescending(p => p.Value).Select(p => (object)$"{NPCID.Search.GetName(p.Key)}:{p.Value}").ToArray());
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
