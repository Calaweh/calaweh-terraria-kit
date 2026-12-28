using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using WorldTravel.Boats;
using WorldTravel.Villages;

namespace WorldTravel.Island;

/// <summary>Generates the island: beaches and hills, moss caves below, coral caves under the sea, and a temple at the bottom. See ART.md.</summary>
public static class IslandBuilder
{
	// The game treats the outer 380 columns as sea, so the beaches are just inside and outside of that.
	private const int Coast = 320, BeachWidth = 70, SeaLevel = 240, SeaDepth = 45, HillHeight = 16;
	private const int ReefTop = 300, ReefRight = 610, AbyssTop = 425;
	private const int MossY = 300, DeepMossY = 362, ReefY = 352, DeepReefY = 412, AbyssY = 505;
	private const int TempleFloor = 482, OreCount = 60, PocketCount = 70;

	private static readonly int[] Treasures = { ItemID.Flipper, ItemID.WaterWalkingBoots, ItemID.DivingHelmet, ItemID.BreathingReed, ItemID.Trident, ItemID.FloatingTube };

	private static int[] ground;
	private static IslandShape shape;
	private static SunkenTemple temple;
	private static int entrance; // Column of the way down.
	private static int chests;
	private static bool[,] reachable;
	private static List<Point> deepMossRooms, reefRooms, deepReefRooms;

	public static List<GenPass> Tasks() => new()
	{
		Step("Land", BuildLand),
		Step("Caves", DigCaves),
		Step("Temple", BuildTemple),
		Step("Pier", BuildPier),
		Step("Treasure", HideTreasure),
		Step("Decorations", Decorate),
		Step("Plants", GrowPlants),
	};

	private static GenPass Step(string name, Action work) => new PassLegacy("WorldTravel: " + name, (progress, _) =>
	{
		progress.Message = ModContent.GetInstance<WorldTravel>().GetLocalization("Island.Building").Value;
		work();
	});

	private static void Log(string text) => ModContent.GetInstance<WorldTravel>().Logger.Info("Island: " + text);

	private static void BuildLand()
	{
		Main.worldSurface = SeaLevel + 52;
		Main.rockLayer = SeaLevel + 120;
		Main.dayTime = true;
		Main.time = 10000;

		ground = new int[Main.maxTilesX];
		shape = new IslandShape(ground);
		double phase1 = WorldGen.genRand.NextDouble() * 6, phase2 = WorldGen.genRand.NextDouble() * 6;
		for (int x = 0; x < Main.maxTilesX; x++)
		{
			int inland = Math.Min(x - Coast, Main.maxTilesX - 1 - Coast - x);
			double height = inland < 0
				? Math.Max(inland * 0.35, -SeaDepth) + shape.Noise(x, 0, 14) * Math.Min(4, -inland * 0.1) // Below the sea.
				: Math.Min(inland * 0.12, BeachWidth * 0.12) + IslandShape.Smooth((inland - BeachWidth) / 60.0) * HillHeight * (1 + 0.45 * Math.Sin(x / 31.0 + phase1) + 0.25 * Math.Sin(x / 13.0 + phase2));
			ground[x] = SeaLevel - (int)Math.Round(height);
		}

		entrance = WorldGen.genRand.Next(650, 690);
		for (int x = entrance - 18; x < entrance + 6; x++)
			ground[x] = ground[entrance - 18]; // Level ground for the stone arch and the way down.
		for (int x = 0; x < Main.maxTilesX; x++)
			FillColumn(x);
	}

	private static bool IsReef(int x, int y)
	{
		int fromSide = Math.Min(x, Main.maxTilesX - 1 - x + (ReefRight - 290)); // Small on the right side, large on the left.
		return fromSide + shape.Noise(x, y, 26) * 60 < ReefRight && y + shape.Noise(x, y, 18) * 30 > ReefTop;
	}

	private static RockBlock RockAt(int x, int y)
	{
		if (y + shape.Noise(x, y, 30) * 44 + shape.Noise(x, y, 7) * 12 > AbyssTop)
			return Rocks.Abyss;
		return IsReef(x, y) ? Rocks.Reef : Rocks.Jade;
	}

	private static void FillColumn(int x)
	{
		int inland = Math.Min(x - Coast, Main.maxTilesX - 1 - Coast - x);
		for (int y = SeaLevel; y < ground[x]; y++)
		{
			Tile water = Main.tile[x, y];
			water.LiquidType = LiquidID.Water;
			water.LiquidAmount = byte.MaxValue;
		}
		for (int y = ground[x]; y < Main.maxTilesY; y++)
		{
			int depth = y - ground[x];
			bool soft = depth < 11 + shape.Noise(x, y, 11) * 12 + shape.Noise(x, y, 4) * 4;
			bool sandy = inland + shape.Noise(x, y, 7) * 22 - depth * 0.6 < BeachWidth;
			RockBlock rock = RockAt(x, y);
			Tile tile = Main.tile[x, y];
			tile.HasTile = true;
			tile.TileType = !soft ? rock.Type : sandy ? TileID.Sand : depth == 0 ? TileID.Grass : TileID.Dirt;
			if (depth > 1)
				tile.WallType = !soft || sandy && ground[x] > SeaLevel ? rock.Wall.Type : sandy ? WallID.HardenedSand : WallID.DirtUnsafe;
		}
	}

	private static void DigCaves()
	{
		var random = WorldGen.genRand;
		for (int i = 0; i < OreCount; i++)
			AddOre(random.Next(Coast, Main.maxTilesX - Coast), random.Next(SeaLevel + 20, Main.maxTilesY - 60), random.Next(4) switch { 0 => TileID.Gold, 1 => TileID.Silver, _ => TileID.Iron });

		temple = new SunkenTemple(630, TempleFloor);

		// Moss caves in two layers. The left ones lie higher, above the coral caves.
		DigRow(500, 850, 54, x => x < 640 ? MossY - 14 : MossY, 28, 12, false);
		deepMossRooms = DigRow(690, 850, 48, _ => DeepMossY, 27, 11, false);
		AddLedges(500, 850, MossY, 9, 12);
		AddLedges(700, 850, DeepMossY, 6, 10);

		// Coral caves, open to the sea at both sides of the island.
		reefRooms = DigRow(360, 585, 56, _ => ReefY, 33, 15, true);
		deepReefRooms = DigRow(390, 570, 52, _ => DeepReefY, 28, 11, true);
		shape.Tunnel(410, ReefY, 430, DeepReefY, 5, true);
		shape.Tunnel(545, ReefY, 530, DeepReefY, 5, true);
		shape.Tunnel(215, ground[215] - 2, 360, ReefY, 6.5, true, open: true);
		DigRow(900, 1000, 48, _ => ReefY - 4, 30, 13, true);
		shape.Tunnel(1040, ground[1040] - 2, 985, ReefY - 4, 6, true, open: true);
		AddPillars(380, 580, ReefY, 4);
		AddLedges(360, 585, ReefY, 9, 14);
		AddLedges(390, 570, DeepReefY, 5, 9);
		AddLedges(900, 1000, ReefY - 4, 3, 10);

		// Crystal caves in the dark rock: flooded on the left, dry on the right.
		DigRow(380, 580, 58, _ => AbyssY, 30, 12, true);
		shape.Tunnel(470, DeepReefY, 455, AbyssY, 4.5, true);
		AddLedges(380, 580, AbyssY, 5, 10);
		DigRow(850, 960, 50, _ => AbyssY - 30, 27, 12, false);
		shape.Tunnel(825, DeepMossY, 862, AbyssY - 30, 4, false);
		AddLedges(850, 960, AbyssY - 30, 4, 10);

		// Small closed pockets all over the rock, to find while digging.
		for (int i = 0; i < PocketCount; i++)
		{
			int x = random.Next(Coast - 60, Main.maxTilesX - Coast + 60), y = random.Next(SeaLevel + 15, Main.maxTilesY - 60);
			int wide = random.Next(5, 12), high = random.Next(3, 7);
			if (IsRock(x - wide * 2, y - high * 2, wide * 4, high * 4))
				shape.Dig(x, y, wide, high, IsReef(x, y) && random.NextBool());
		}

		// The ways between the layers.
		int second = random.Next(765, 800);
		shape.Tunnel(entrance, ground[entrance] - 3, entrance, MossY, 3.6, false, open: true);
		shape.Tunnel(second, MossY, second, DeepMossY, 3.6, false);
		shape.Tunnel(temple.ShaftX, DeepMossY, temple.ShaftX, temple.Top, 3.4, false);
		shape.Tunnel(570, DeepReefY, temple.SeaDoor.X - 14, temple.SeaDoor.Y, 4, true);
		shape.Tunnel(temple.SeaDoor.X - 14, temple.SeaDoor.Y, temple.SeaDoor.X, temple.SeaDoor.Y, 3, true);

		shape.Finish((x, y) => RockAt(x, y).Type);

		HangRope(entrance, ground[entrance] - 1, MossY + 20);
		HangRope(second, MossY - 6, DeepMossY + 20);
		HangRope(858, DeepMossY, AbyssY - 10);
	}

	/// <summary>Digs connected rooms next to each other and returns their centers.</summary>
	private static List<Point> DigRow(int left, int right, int distance, Func<int, int> height, int radiusX, int radiusY, bool water)
	{
		var random = WorldGen.genRand;
		var rooms = new List<Point>();
		for (int x = left; x <= right; x += distance + random.Next(-6, 7))
		{
			double y = height(x) + random.Next(-9, 10);
			double wide = radiusX * (0.7 + random.NextDouble() * 0.5), high = radiusY * (0.75 + random.NextDouble() * 0.75);
			shape.Dig(x, y, wide, high, water);
			if (rooms.Count > 0)
				shape.Tunnel(rooms[^1].X, rooms[^1].Y, x, y, 5, water);
			for (int i = 0; i < 3; i++) // Bays and side arms give every room its own outline.
			{
				double angle = random.NextDouble() * Math.PI * 2;
				shape.Dig(x + Math.Cos(angle) * wide * 0.85, y + Math.Sin(angle) * high * 0.8, random.Next(6, 13), random.Next(4, 8), water);
			}
			rooms.Add(new Point(x, (int)y));
		}
		return rooms;
	}

	private static bool IsRock(int left, int top, int width, int height)
	{
		for (int x = left; x < left + width; x++)
		{
			for (int y = top; y < top + height; y++)
			{
				if (!WorldGen.InWorld(x, y, 40) || y <= ground[x] || !Main.tile[x, y].HasTile)
					return false;
			}
		}
		return true;
	}

	private static void AddLedges(int left, int right, int y, int count, int spread)
	{
		var random = WorldGen.genRand;
		for (int i = 0; i < count; i++)
		{
			double x = left + (right - left) * (i + random.NextDouble()) / count, height = y + random.Next(-spread, spread / 2);
			shape.Fill(x, height, random.Next(5, 10), 1.3 + random.NextDouble(), RockAt((int)x, (int)height).Type);
		}
	}

	private static void AddPillars(int left, int right, int y, int count)
	{
		var random = WorldGen.genRand;
		for (int i = 0; i < count; i++)
		{
			double x = left + (right - left) * (i + 0.3 + random.NextDouble() * 0.4) / count;
			shape.Fill(x, y - 20, 4, 13, Rocks.Reef.Type); // From the ceiling and from the floor, with a gap to swim through.
			shape.Fill(x + random.Next(-3, 4), y + 17, 5, 12, Rocks.Reef.Type);
		}
	}

	private static void AddOre(int centerX, int centerY, int ore)
	{
		double size = 2 + WorldGen.genRand.NextDouble() * 1.8;
		for (int x = centerX - 6; x <= centerX + 6; x++)
		{
			for (int y = centerY - 6; y <= centerY + 6; y++)
			{
				if (y > ground[x] + 12 && Vector2.Distance(new Vector2(x, y), new Vector2(centerX, centerY)) < size * (1 + shape.Noise(x, y, 3)))
					Main.tile[x, y].TileType = (ushort)ore;
			}
		}
	}

	/// <summary>A climbable vine in the open tiles of a column, down to the first floor it meets below <paramref name="top"/>.</summary>
	private static void HangRope(int x, int top, int bottom)
	{
		bool started = false;
		for (int y = top; y < bottom; y++)
		{
			Tile tile = Main.tile[x, y];
			if (tile.HasTile && !started)
				continue;
			if (tile.HasTile || tile.LiquidAmount > 0)
				break;
			started = true;
			tile.HasTile = true;
			tile.TileType = TileID.VineRope;
		}
	}

	private static void BuildTemple()
	{
		temple.Build();
		HangRope(temple.ShaftX, DeepMossY, TempleFloor - 5);
		temple.Furnish();
	}

	private static void BuildPier()
	{
		bool built = Harbor.TryBuild(-1, out Point pier);
		Log($"pier {(built ? "built" : "FAILED")} at {pier}");
		if (!built)
			pier = new Point(Main.maxTilesX / 2, ground[Main.maxTilesX / 2]);
		Main.spawnTileX = pier.X;
		Main.spawnTileY = pier.Y;
	}

	private static void HideTreasure()
	{
		chests = 0;
		reachable = IslandShape.ReachableFrom(Main.spawnTileX, Main.spawnTileY - 1);
		foreach ((int x, int y) in temple.ChestPlaces)
			AddChest(x, y);
		AddChestIn(deepMossRooms);
		if (!AddChestIn(deepReefRooms))
			AddChestIn(reefRooms); // Sometimes there is no way down.
		AddChestIn(new List<Point> { new(entrance + 40, SeaLevel - 100) }); // One on the surface, so a first visit is always worth it.
		Log($"{chests} chests");
	}

	/// <summary>Puts a chest on the first floor below the middle of one of these rooms. False when players cannot get to any of them.</summary>
	private static bool AddChestIn(List<Point> rooms)
	{
		for (int tries = 0; tries < 2000; tries++)
		{
			Point room = WorldGen.genRand.Next(rooms);
			int x = room.X + WorldGen.genRand.Next(-14, 15), y = room.Y;
			if (Main.tile[x, y].HasTile)
				continue;
			while (!Main.tile[x, y + 1].HasTile)
				y++;
			if (reachable[x, y] && WorldGen.SolidTile(x, y + 1) && WorldGen.SolidTile(x + 1, y + 1) && AddChest(x, y))
				return true;
		}
		return false;
	}

	private static bool AddChest(int x, int y)
	{
		const int waterChest = 17;
		int index = WorldGen.PlaceChest(x, y, style: waterChest);
		if (index < 0)
			return false;

		var random = WorldGen.genRand;
		(int Type, int Amount)[] content =
		{
			(Treasures[chests % Treasures.Length], 1), (ItemID.GoldCoin, random.Next(1, 4)), (ItemID.HealingPotion, random.Next(3, 6)),
			(ItemID.Torch, random.Next(10, 21)), (random.NextBool() ? ItemID.GillsPotion : ItemID.SwiftnessPotion, random.Next(1, 3)), (ItemID.Coral, random.Next(2, 6)),
		};
		for (int i = 0; i < content.Length; i++)
		{
			Main.chest[index].item[i].SetDefaults(content[i].Type);
			Main.chest[index].item[i].stack = content[i].Amount;
		}
		chests++;
		return true;
	}

	private static void Decorate()
	{
		Decorations.StoneArch.TryPlace(entrance - 17, ground[entrance - 18] - 1, 0);

		// Large things first, so that small ones fill the space between them.
		foreach (bool large in new[] { true, false })
		{
			for (int x = 45; x < Main.maxTilesX - 45; x++)
			{
				for (int y = SeaLevel - 60; y < Main.maxTilesY - 45; y++)
				{
					if (Main.tile[x, y].HasTile)
						continue;
					if (WorldGen.SolidTile(x, y + 1))
						AddStanding(x, y, Main.tile[x, y + 1].TileType, large);
					if (WorldGen.SolidTile(x, y - 1))
						AddHanging(x, y, Main.tile[x, y - 1].TileType, large);
				}
			}
		}
	}

	private static void AddStanding(int x, int y, int floor, bool large)
	{
		bool water = Main.tile[x, y].LiquidAmount > 0;
		double chance = WorldGen.genRand.NextDouble();
		if (floor == Rocks.Reef.Type || floor == TileID.Sand && water)
		{
			double density = floor == TileID.Sand ? 0.55 : 1;
			if (large)
				Choose(x, y, chance / density, (0.28, Decorations.FanCoral), (0.26, Decorations.TubeCoral), (0.12, Decorations.TallKelp));
			else
				Choose(x, y, chance / density, (0.32, Decorations.BrainCoral), (0.36, Decorations.Anemone), (0.3, Decorations.Kelp));
		}
		else if (floor == Rocks.Jade.Type)
		{
			if (large)
				Choose(x, y, chance, (0.09, Decorations.GiantMushroom), (0.18, Decorations.Mushroom));
			else
				Choose(x, y, chance, (0.22, Decorations.SmallMushroom), (0.6, Decorations.MossTuft));
		}
		else if (floor == Rocks.Abyss.Type)
		{
			if (large)
				Choose(x, y, chance, (0.2, Decorations.Crystals));
			else if (water)
				Choose(x, y, chance, (0.18, Decorations.Anemone), (0.12, Decorations.BrainCoral));
		}
		else if (floor == Rocks.Temple.Type && water)
			Choose(x, y, chance, large ? (0.07, Decorations.Crystals) : (0.12, Decorations.Anemone));
		else if (floor == TileID.Sand && !large)
			Choose(x, y, chance, (0.1, Decorations.Shells), (0.06, Decorations.Starfish), (0.14, Decorations.BeachGrass));
	}

	private static void AddHanging(int x, int y, int ceiling, bool large)
	{
		double chance = WorldGen.genRand.NextDouble();
		if (ceiling == Rocks.Jade.Type)
			Choose(x, y, chance, large ? new[] { (0.2, Decorations.LongVine) } : new[] { (0.3, Decorations.Vine), (0.22, VillageThings.Stalactite) });
		else if (ceiling == Rocks.Reef.Type)
			Choose(x, y, chance, large ? (0.13, Decorations.HangingCrystals) : (0.35, VillageThings.Stalactite));
		else if (ceiling == Rocks.Abyss.Type && large)
			Choose(x, y, chance, (0.07, Decorations.HangingCrystals));
		else if (ceiling == Rocks.Temple.Type && !large)
			Choose(x, y, chance, (0.1, Decorations.Vine));
	}

	private static void Choose(int x, int y, double chance, params (double Share, Decoration What)[] choices)
	{
		foreach ((double share, Decoration what) in choices)
		{
			if (chance < share)
			{
				int style = WorldGen.genRand.Next(what.Styles);
				if (what == VillageThings.Stalactite)
					style = style % 3 + (Main.tile[x, y - 1].TileType == Rocks.Reef.Type ? 3 : 0); // Its first three pictures are for jade.
				what.TryPlace(x, y, style);
				return;
			}
			chance -= share;
		}
	}

	private static void GrowPlants()
	{
		var random = WorldGen.genRand;
		for (int x = 50; x < Main.maxTilesX - 50; x++)
		{
			int y = ground[x];
			if (y >= SeaLevel - 1 || !Main.tile[x, y].HasTile)
				continue;

			if (Main.tile[x, y].TileType == TileID.Sand)
			{
				if (random.NextBool(7))
				{
					ClearSoft(x, y - 1);
					WorldGen.GrowPalmTree(x, y);
				}
			}
			else if (random.NextBool(4))
				WorldGen.GrowTree(x, y);
			else if (random.Next(5) < 4 && !Main.tile[x, y - 1].HasTile)
				WorldGen.PlaceTile(x, y - 1, TileID.Plants, mute: true);
		}
		WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
		LogDecorations();
		(ground, shape, temple, deepMossRooms, reefRooms, deepReefRooms, reachable) = (null, null, null, null, null, null, null);
	}

	private static void ClearSoft(int x, int y)
	{
		if (Main.tile[x, y].HasTile && (Main.tile[x, y].TileType == Decorations.BeachGrass.Type || Main.tile[x, y].TileType == Decorations.Starfish.Type))
			WorldGen.KillTile(x, y, noItem: true);
	}

	private static void LogDecorations()
	{
		var counts = new int[TileLoader.TileCount];
		for (int x = 0; x < Main.maxTilesX; x++)
		{
			for (int y = 0; y < Main.maxTilesY; y++)
			{
				if (Main.tile[x, y].HasTile)
					counts[Main.tile[x, y].TileType]++;
			}
		}
		Log("decorations " + string.Join(", ", Decorations.All.Select(d => $"{d.Name} {counts[d.Type] / (d.Width * d.Height)}")));
	}
}
