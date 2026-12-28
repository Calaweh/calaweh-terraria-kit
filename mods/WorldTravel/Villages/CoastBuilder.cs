using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using WorldTravel.Boats;
using WorldTravel.Island;

namespace WorldTravel.Villages;

/// <summary>
/// Generates the coast from left to right: sea, five villages with roads and wilderness between them, mountains, and sea again.
/// First everything only finds its place and shapes the ground; <see cref="works"/> are built when the earth is there.
/// </summary>
public static class CoastBuilder
{
	// The game treats the outer 380 columns as sea.
	private const int Shore = 330, SeaLevel = 220, SeaDepth = 40, SoilDepth = 9, SnowDepth = 26, PeakHeight = 60;
	private const int MineDepth = 34, PocketCount = 90, OreCount = 80;

	private static int[] ground, cover;
	private static int x, y; // The next column, and the first row of its earth.
	private static IslandShape shape;
	private static Village here;
	private const int PlotWidth = 16;

	private static readonly int[] boxes =
	{
		ItemID.DayBloomPlanterBox, ItemID.MoonglowPlanterBox, ItemID.BlinkrootPlanterBox, ItemID.CorruptPlanterBox, ItemID.WaterleafPlanterBox, ItemID.FireBlossomPlanterBox, ItemID.ShiverthornPlanterBox,
	};

	private static List<Village> villages;
	private static List<Action> works, plants;
	private static List<(int Left, int Right, int Level)> waters;
	private static Point mine;
	private static int missed; // Things for which there was no place.

	public static List<GenPass> Tasks() => new()
	{
		Step("Land", () =>
		{
			Plan();
			BuildLand();
		}),
		Step("Caves", DigCaves),
		Step("Villages", () => works.ForEach(work => work())),
		Step("Pier", BuildPier),
		Step("Plants", GrowPlants),
		Step("People", MoveIn),
	};

	private static GenPass Step(string name, Action work) => new PassLegacy("WorldTravel: " + name, (progress, _) =>
	{
		progress.Message = ModContent.GetInstance<WorldTravel>().GetLocalization("Villages.Building").Value;
		work();
	});

	private static void Log(string text) => ModContent.GetInstance<WorldTravel>().Logger.Info("Villages: " + text);

	// The journey from left to right.

	private static void Plan()
	{
		ground = new int[Main.maxTilesX];
		cover = new int[Main.maxTilesX];
		shape = new IslandShape(ground);
		(villages, works, plants, waters, missed) = (new(), new(), new(), new(), 0);
		for (x = 0; x < Shore; x++)
			(ground[x], cover[x]) = (SeaLevel + Math.Min((int)((Shore - x) * 0.35 + shape.Noise(x, 0, 14) * 4), SeaDepth), TileID.Sand);
		y = SeaLevel;
		waters.Add((0, Shore, SeaLevel));
		Climb(6, 34, TileID.Sand);

		Enter("Fishing", Style.Fishing, TileID.Sand, "Fisher", "Guard", "NetMaker", "BoatBuilder", "Fisher", "Guard");
		Palm();
		Landmark(11, (middle, row) => Landmarks.Lighthouse(middle, row));
		Put("nets", VillageThings.NetRack);
		House((ItemID.Barrel, null));
		Put("shipyard", VillageThings.BoatFrame);
		House((ItemID.CookingPot, null));
		Palm();
		Lamp();
		Square(VillageThings.Well);
		Store();
		Plot();
		House((ItemID.WoodenCrate, null), (ItemID.Barrel, null));
		Put("nets", VillageThings.NetRack);
		Palm();
		House();
		Put(null, ItemID.WoodenCrate, ItemID.WoodenCrate);
		House((ItemID.CookingPot, null));
		Leave();

		Wilderness(80, 9);

		Enter("Farming", Style.Farming, TileID.Grass, "Farmer", "Guard", "Miller", "Beekeeper", "Farmer", "Guard");
		Fence(2);
		Pasture("sheep", "sheep");
		Fence(2);
		House((ItemID.CookingPot, null));
		Field(6);
		House((ItemID.Barrel, null), (ItemID.WoodenTable, null));
		Lamp();
		Square(VillageThings.Well);
		Store();
		Plot();
		Tree();
		Hay();
		Climb(7, 8, here.Cover); // The windmill stands on a hill.
		Landmark(25, (middle, row) => Landmarks.Windmill(middle, row), "mill");
		Climb(-7, 8, here.Cover);
		Field(5);
		House((ItemID.Sawmill, null));
		Put("hives", VillageThings.Hive, VillageThings.Hive);
		Put(null, ItemID.Sunflower, ItemID.Sunflower);
		Put("hives", VillageThings.Hive);
		House((ItemID.Keg, null));
		Tree();
		Hay();
		Put(null, VillageThings.Cabbages, VillageThings.Cabbages, VillageThings.Cabbages);
		House();
		Leave();

		Road(14);
		River();
		Road(14);

		Enter("Market", Style.Market, TileID.StoneSlab, "Baker", "Guard", "Weaver", "Scholar", "Guard", "Baker", "Weaver");
		Planter();
		House((ItemID.Furnace, "oven"), (ItemID.RichMahoganyTable, null));
		Put(null, VillageThings.Stall, VillageThings.Stall);
		House((ItemID.Loom, "loom"));
		Lamp();
		Landmark(15, (middle, row) => Landmarks.ClockTower(middle, row));
		here.Spots.Add(new Spot("treasure", new Point(x - 7, y)));
		Square(VillageThings.Fountain, ItemID.Bench);
		Store();
		Plot();
		Lamp();
		House((ItemID.RichMahoganyBookcase, "books"), (ItemID.RichMahoganyBookcase, "books"));
		Put(null, VillageThings.Stall, VillageThings.Stall);
		House((ItemID.Loom, "loom"));
		Put(null, ItemID.WoodenCrate, ItemID.Barrel);
		House((ItemID.Furnace, "oven"));
		Planter();
		Leave();

		Wilderness(90, 1);

		Enter("Forest", Style.Forest, TileID.Grass, "Woodcutter", "Guard", "Herbalist", "Hunter", "Guard", "Woodcutter");
		Tree();
		House((ItemID.Barrel, null));
		Put("woods", VillageThings.LogPile);
		Tree();
		House();
		Put("garden", VillageThings.Cabbages, ItemID.Sunflower, VillageThings.Cabbages);
		Herbs();
		Lamp();
		Tree();
		BigTree();
		Square(VillageThings.Well);
		Store();
		Plot();
		Climb(-6, 6, here.Cover); // A hollow in the woods.
		Put("hunt", ItemID.TargetDummy, ItemID.TargetDummy);
		Climb(6, 6, here.Cover);
		House((ItemID.Sawmill, null));
		Put("woods", VillageThings.LogPile);
		Tree();
		House();
		Put("garden", VillageThings.Cabbages, VillageThings.Cabbages, ItemID.Sunflower);
		Leave();

		Wilderness(60, 16);

		Enter("Mountain", Style.Mountain, TileID.SnowBlock, "Miner", "Guard", "Smith", "Shepherd", "Guard", "Miner");
		House((ItemID.Furnace, null), (ItemID.IronAnvil, "forge"));
		Tree();
		Cliff(11);
		House();
		Lamp();
		Square(ItemID.Campfire);
		Store();
		Plot();
		Fence(2);
		Pasture("sheep", "sheep", "sheep");
		Fence(2);
		House((ItemID.BorealWoodTable, null));
		Cliff(9);
		Tree();
		Landmark(17, (middle, row) =>
		{
			mine = new Point(middle, row);
			Landmarks.BellGate(middle, row, MineDepth);
		}, "mine", 4);
		Put(null, VillageThings.Cart);
		House((ItemID.Furnace, null), (ItemID.IronAnvil, "forge"));
		Tree();
		House();
		Leave();

		// Peaks that nobody has to climb, and the cold sea behind them.
		int start = x, foot = SeaLevel - y, end = Main.maxTilesX - Shore;
		for (; x < Main.maxTilesX; x++)
		{
			double along = (x - start) / (double)(end - start), beyond = x - end;
			double height = beyond > 0 ? Math.Max(-beyond * 0.35, -SeaDepth) : foot + (PeakHeight * Math.Sin(along * Math.PI) + shape.Noise(x, 0, 23) * 26 * Math.Sin(along * Math.PI)) - (foot - 2) * along;
			(ground[x], cover[x]) = (SeaLevel - (int)height, beyond > -20 ? TileID.Sand : TileID.SnowBlock);
			if (x % 9 == 4 && beyond < -40 && x > start + 10)
				plants.Add(Grow(x, ground[x]));
		}
		waters.Add((end, Main.maxTilesX, SeaLevel));
		Log($"{start} of {Main.maxTilesX} columns used");
	}

	private static void Level(int columns) => Level(columns, here.Cover);

	private static void Level(int columns, int type)
	{
		for (int end = x + columns; x < end; x++)
			(ground[x], cover[x]) = (y, type);
		if (here != null)
			(here.Top, here.Bottom) = (Math.Min(here.Top, y - 45), Math.Max(here.Bottom, y + 8));
	}

	/// <summary>Up by some rows, evenly over some columns.</summary>
	private static void Climb(int rows, int columns, int type)
	{
		int start = y;
		for (int i = 1; i <= columns; i++)
		{
			y = start - (int)Math.Round(rows * i / (double)columns);
			Level(1, type);
		}
	}

	/// <summary>Straight up by some rows, with a rope that hangs down from a wooden landing.</summary>
	private static void Cliff(int rows)
	{
		Level(5);
		int face = x, low = y;
		y -= rows;
		int high = y;
		Level(3);
		Style style = here.Style;
		works.Add(() =>
		{
			Carpenter.Platform(face - 3, face - 1, high, style.Platform);
			for (int row = high; row < low; row++)
				Carpenter.Block(face - 2, row, TileID.Rope);
			Carpenter.Wall(face - 3, face - 3, high - 2, high - 1, style == Style.Mountain ? ItemID.BorealWoodFence : ItemID.WoodenFence);
			for (int row = high + 1; row < low; row++) // Posts behind it, so that nobody walks into them.
				Carpenter.Wall(face - 3, face - 3, row, row, style == Style.Mountain ? ItemID.BorealWoodFence : ItemID.WoodenFence);
		});
	}

	/// <summary>Animals live here. They need some space to walk.</summary>
	private static void Pasture(params string[] kinds)
	{
		int left = x;
		Level(kinds.Length * 6);
		for (int i = 0; i < kinds.Length; i++)
			here.Spots.Add(new Spot(kinds[i], new Point(left + 3 + i * 6, y)));
		here.Spots.Add(new Spot("pasture", new Point(x - 1, y)));
	}

	private static void Enter(string name, Style style, int coverType, params string[] jobs)
	{
		villages.Add(here = new Village(name, style, coverType, jobs) { Left = x });
		Level(1);
		Gate();
	}

	private static void Leave()
	{
		Gate();
		here.Right = x;
		here = null;
	}

	/// <summary>A sign with the name, a lamp, and where the guards stand.</summary>
	private static void Gate()
	{
		Village village = here;
		Level(1);
		int left = x, row = y;
		Level(5);
		village.Spots.Add(new Spot("gate", new Point(left + 2, row)));
		works.Add(() =>
		{
			Carpenter.Furnish(left + 4, row - 1, ItemID.LampPost);
			if (!Carpenter.Furnish(left, row - 1, ItemID.Sign))
				return;
			int sign = Sign.ReadSign(left, row - 1, true);
			if (sign >= 0)
				Sign.TextSign(sign, Terraria.Localization.Language.GetTextValue(village.Title));
		});
	}

	private static void House(params (Thing What, string Spot)[] special)
	{
		Village village = here;
		Style style = village.Style;
		HouseDesign design = village.NewDesign(special.Sum(thing => thing.What.Width));
		int space = style.Stilts > 0 ? Math.Max(style.Stilts, Carpenter.Overhang) : Carpenter.Overhang;
		Log($"house {village.Name} {design.Roof} {design.Floors} {design.Width}");
		Level(1);
		int left = x + space, row = y;
		Level(design.Width + 2 * space);
		bool chimney = design.Roof != RoofShape.Steep;
		works.Add(() => Furnish(village, Carpenter.House(style, design, left, row, chimney), special));
	}

	private static void Furnish(Village village, List<Room> rooms, params (Thing What, string Spot)[] special)
	{
		Style style = village.Style;
		(Thing, Action<Point>) bed = (style.Bed, place => village.Spots.Add(new Spot("bed", place)));
		for (int i = 0; i < rooms.Count; i++)
		{
			var things = new List<(Thing, Action<Point>)>();
			if (i == 0)
				things.AddRange(special.Select(thing => (thing.What, thing.Spot == null ? (Action<Point>)null : place => village.Spots.Add(new Spot(thing.Spot, place)))));
			if (i == rooms.Count - 1)
				things.Add(bed);
			if (i > 0)
				things.Add(bed);
			(Thing, Action<Point>)[] more = { (style.Table, null), (style.Chair, null), (style.Dresser, null), (style.Bookcase, null) };
			int needed = things.Count;
			things.AddRange(more.OrderBy(_ => WorldGen.genRand.Next()));
			missed += Math.Max(0, needed - Carpenter.Fit(rooms[i], things));
		}
	}

	/// <param name="build">Gets the middle and the first row of the earth.</param>
	private static void Landmark(int width, Action<int, int> build, string spot = null, int beside = 0)
	{
		Level(1);
		int middle = x + width / 2, row = y;
		Level(width);
		if (spot != null)
			here.Spots.Add(new Spot(spot, new Point(middle - beside, row)));
		works.Add(() => build(middle, row));
	}

	private static void BigTree()
	{
		Village village = here;
		int middle = x + 18, row = y;
		Level(43);
		works.Add(() => Furnish(village, Landmarks.GreatTree(middle, row)));
	}

	/// <summary>Things on the ground next to each other. All of them are the same kind of spot.</summary>
	private static void Put(string spot, params Thing[] things)
	{
		Level(1);
		foreach (Thing thing in things)
		{
			int left = x, row = y;
			Level(thing.Width);
			if (spot != null)
				here.Spots.Add(new Spot(spot, new Point(left + thing.Width / 2, row)));
			works.Add(() => Try(thing.Place(left, row - 1)));
		}
	}

	private static void Try(bool stands) => missed += stands ? 0 : 1;

	/// <param name="seat">Stands at both sides, when it is given.</param>
	private static void Square(Thing middle, int seat = 0)
	{
		void Side()
		{
			int left = x, row = y;
			Level(4);
			if (seat > 0)
				works.Add(() => Try(Carpenter.Furnish(left, row - 1, seat)));
		}
		Side();
		here.Spots.Add(new Spot("square", new Point(x + middle.Width / 2, y)));
		Put(null, middle);
		Side();
	}

	/// <summary>The chest of the village in a barn that is open at both sides, so that everybody can walk through.</summary>
	private static void Store()
	{
		Village village = here;
		Level(1);
		int left = x, row = y;
		Level(10);
		int board = x + 1;
		Level(5);
		village.Spots.Add(new Spot("store", new Point(left + 2, row)));
		works.Add(() =>
		{
			Style style = village.Style;
			int right = left + 9, ceiling = row - 6;
			Carpenter.Wall(left + 1, right - 1, ceiling, row - 1, style.StoreWall);
			Carpenter.Fill(left, right, ceiling, ceiling, style.Frame);
			Carpenter.Roof(style with { Wall = style.StoreWall }, RoofShape.Gable, left, right - left + 1, ceiling);
			foreach (int post in new[] { left, right })
				Carpenter.Post(post, ceiling + 1, style.Beam);
			Try(VillageThings.StoreSign.TryPlace(left + 4, ceiling - 1, 0)); // In the gable, to be seen from far away.
			Try(VillageThings.ToolRack.TryPlace(left + 6, row - 3, 0));
			Try(Carpenter.Furnish(left + 2, ceiling + 1, style.Lantern, hangs: true));
			foreach ((int x, int up) in new[] { (4, 1), (6, 1), (4, 3) }) // Goods on top of each other.
				Try(Carpenter.Furnish(left + x, row - up, ItemID.WoodenCrate));
			Try(VillageThings.NoticeBoard.TryPlace(board, row - 1, 0));
			int chest = WorldGen.PlaceChest(left + 2, row - 1);
			Try(chest >= 0);
			int slot = 0;
			if (chest < 0)
				return;
			foreach (Item item in Supplies.For(style))
				Main.chest[chest].item[slot++] = item;
		});
	}

	/// <summary>Free ground for one more house, and a trestle next to it.</summary>
	private static void Plot()
	{
		int left = x + 1, row = y;
		Level(4);
		works.Add(() => Try(VillageThings.Trestle.TryPlace(left, row - 1, 0)));
		for (int i = 0; i < 2; i++)
			Level(PlotWidth, here.Cover == TileID.StoneSlab ? TileID.Grass : here.Cover);
	}

	/// <summary>The planter boxes that the Dryad sells, one for each herb.</summary>
	private static void Herbs()
	{
		Level(1);
		int left = x, row = y;
		Level(boxes.Length * 2);
		here.Spots.Add(new Spot("garden", new Point(left + boxes.Length, row)));
		Level(1);
		works.Add(() =>
		{
			for (int i = 0; i < boxes.Length * 2; i++)
				Try(WorldGen.PlaceTile(left + i, row - 1, TileID.PlanterBox, true, true, style: ContentSamples.ItemsByType[boxes[i / 2]].placeStyle));
		});
	}

	private static void Field(int plants)
	{
		Level(1);
		here.Spots.Add(new Spot("field", new Point(x + plants, y)));
		for (int i = 0; i < plants; i++)
		{
			int left = x, row = y;
			Level(VillageThings.Wheat.Width);
			works.Add(() => Try(((Thing)VillageThings.Wheat).Place(left, row - 1)));
		}
	}

	private static void Hay()
	{
		Level(1);
		int left = x, row = y;
		Level(5);
		works.Add(() =>
		{
			Carpenter.Fill(left, left + 3, row - 1, row - 1, TileID.HayBlock);
			Carpenter.Fill(left + 1, left + 2, row - 2, row - 2, TileID.HayBlock);
		});
	}

	private static void Fence(int columns)
	{
		int left = x, row = y;
		int item = here.Style == Style.Mountain ? ItemID.BorealWoodFence : ItemID.WoodenFence;
		Level(columns);
		works.Add(() => Carpenter.Wall(left, left + columns - 1, row - 2, row - 1, item));
	}

	private static void Lamp()
	{
		Level(1);
		int left = x, row = y;
		Level(2);
		works.Add(() => Try(Carpenter.Furnish(left, row - 1, ItemID.LampPost)));
	}

	private static void Tree()
	{
		Level(5);
		plants.Add(Grow(x - 3, y));
		Level(3);
	}

	/// <summary>A tree in the pavement.</summary>
	private static void Planter()
	{
		Level(2);
		Level(3, TileID.Grass);
		plants.Add(Grow(x - 2, y));
		Level(3);
	}

	private static void Palm()
	{
		Level(3);
		int column = x - 1, row = y;
		plants.Add(() => WorldGen.GrowPalmTree(column, row));
		Level(3);
	}

	private static Action Grow(int column, int row) => () =>
	{
		for (int tries = 0; tries < 20 && Main.tile[column, row - 1].TileType != TileID.Trees; tries++)
			WorldGen.GrowTree(column, row);
	};

	/// <summary>A way of stone with lamps, close to the villages.</summary>
	private static void Road(int columns)
	{
		int left = x + columns / 2, row = y;
		Level(columns, TileID.StoneSlab);
		works.Add(() => Carpenter.Furnish(left, row - 1, ItemID.LampPost));
	}

	/// <summary>Hills with trees between two villages. Never steeper than one row for each column, so everybody can walk.</summary>
	private static void Wilderness(int columns, int rise)
	{
		Road(12);
		int start = y, first = x;
		double phase = WorldGen.genRand.NextDouble() * 6;
		for (int i = 1; i <= columns; i++)
		{
			double t = i / (double)columns, wave = Math.Sin(t * Math.PI) * (9 * Math.Sin(i / 8.0 + phase) + 3 * Math.Sin(i / 4.3 + phase));
			int wanted = i > columns - 7 ? start - rise : start - (int)Math.Round(rise * IslandShape.Smooth(t * 1.1) + wave);
			y = Math.Clamp(wanted, y - 1, y + 1);
			Level(1, TileID.Grass);
		}
		for (int column = first + 4; column < x - 4; column += WorldGen.genRand.Next(4, 8))
			plants.Add(Grow(column, ground[column]));
		while (y != start - rise)
		{
			y += Math.Sign(start - rise - y);
			Level(1, TileID.Grass);
		}
		Road(12);
	}

	private static void River()
	{
		int left = x, row = y;
		int[] deep = { 1, 2, 4, 6, 8, 9, 10, 11, 11, 12, 12, 12, 13, 13, 13, 13, 13, 12, 12, 12, 11, 11, 10, 9, 8, 6, 4, 2, 1 };
		foreach (int depth in deep)
		{
			y = row + depth;
			Level(1, depth > 3 ? TileID.Sand : TileID.Grass);
		}
		y = row;
		int right = x - 1;
		waters.Add((left, x, row + 4));
		works.Add(() => Landmarks.Bridge(left - 1, right + 1, row));
	}

	// The earth.

	private static void BuildLand()
	{
		Main.worldSurface = SeaLevel + 45;
		Main.rockLayer = SeaLevel + 100;
		Main.dayTime = true;
		Main.time = 10000;
		for (int column = 0; column < Main.maxTilesX; column++)
			FillColumn(column);
		foreach ((int left, int right, int level) in waters)
		{
			for (int column = left; column < right; column++)
			{
				for (int row = level; row < ground[column]; row++)
				{
					Tile tile = Main.tile[column, row];
					(tile.LiquidType, tile.LiquidAmount) = (LiquidID.Water, byte.MaxValue);
				}
			}
		}
	}

	private static void FillColumn(int column)
	{
		int top = cover[column];
		bool isSand = top == TileID.Sand, isSnow = top == TileID.SnowBlock;
		for (int row = ground[column]; row < Main.maxTilesY; row++)
		{
			int depth = row - ground[column];
			bool isSoft = depth < (isSnow ? SnowDepth : SoilDepth) + shape.Noise(column, row, 11) * 10 + shape.Noise(column, row, 4) * 3;
			int type = depth == 0 ? top : !isSoft ? TileID.Stone : isSand ? TileID.Sand : isSnow ? depth < 14 ? TileID.SnowBlock : TileID.IceBlock : TileID.Dirt;
			Tile tile = Main.tile[column, row];
			(tile.HasTile, tile.TileType) = (true, (ushort)type);
			if (depth > 1)
				tile.WallType = isSoft && isSnow ? WallID.SnowWallUnsafe : isSoft && !isSand ? WallID.DirtUnsafe : isSand && isSoft ? WallID.HardenedSand : WallID.Stone;
		}
	}

	private static void DigCaves()
	{
		var random = WorldGen.genRand;
		for (int i = 0; i < OreCount; i++)
			AddOre(random.Next(Shore, Main.maxTilesX - Shore), random.Next(SeaLevel + 20, Main.maxTilesY - 50), random.Next(4) switch { 0 => TileID.Gold, 1 => TileID.Silver, 2 => TileID.Copper, _ => TileID.Iron });
		for (int i = 0; i < PocketCount; i++)
			shape.Dig(random.Next(Shore, Main.maxTilesX - Shore), random.Next(SeaLevel + 30, Main.maxTilesY - 60), random.Next(6, 18), random.Next(4, 9), false);
		shape.Finish((_, _) => TileID.Stone);
	}

	private static void AddOre(int middleX, int middleY, int ore)
	{
		double size = 2 + WorldGen.genRand.NextDouble() * 2;
		for (int i = middleX - 6; i <= middleX + 6; i++)
		{
			for (int j = middleY - 6; j <= middleY + 6; j++)
			{
				if (Main.tile[i, j].TileType == TileID.Stone && Vector2.Distance(new Vector2(i, j), new Vector2(middleX, middleY)) < size * (1 + shape.Noise(i, j, 3)))
					Main.tile[i, j].TileType = (ushort)ore;
			}
		}
	}

	// Afterwards.

	private static void BuildPier()
	{
		DigMine();
		bool built = Harbor.TryBuild(-1, out Point pier);
		Log($"pier {(built ? "built" : "FAILED")} at {pier}");
		if (!built)
			pier = new Point(Shore + 40, ground[Shore + 40]);
		(Main.spawnTileX, Main.spawnTileY) = (pier.X, pier.Y);
		villages[0].Spots.Add(new Spot("dock", pier));
		villages[0].Left = pier.X - 6;
	}

	/// <summary>Two galleries at the end of the shaft, with ore and a chest.</summary>
	private static void DigMine()
	{
		int row = mine.Y + MineDepth - 3;
		for (int side = -1; side <= 1; side += 2)
		{
			for (int i = 1; i <= 46; i++)
			{
				int column = mine.X + side * i, middle = row + (int)Math.Round(Math.Sin(i / 8.0) * 2);
				for (int high = -3; high <= 3; high++)
				{
					Carpenter.Clear(column, middle + high);
					Main.tile[column, middle + high].WallType = WallID.Stone;
				}
				if (i % 9 == 5)
					Carpenter.Post(column, middle - 3, TileID.BorealBeam);
				if (i % 9 == 7)
					WorldGen.PlaceTile(column, middle, TileID.Torches, mute: true);
			}
			for (int i = 0; i < 5; i++)
				AddOre(mine.X + side * (10 + i * 8), row + (i % 2 == 0 ? 6 : -6), i % 2 == 0 ? TileID.Iron : TileID.Gold);
		}
		Carpenter.ClearArea(mine.X - 1, mine.X + 1, row, row + 3);
		int last = mine.X + 44, floor = row;
		while (!WorldGen.SolidTile(last, floor))
			floor++;
		Carpenter.Fill(last, last + 1, floor, floor, TileID.Stone);
		int chest = WorldGen.PlaceChest(last, floor - 1);
		Log($"mine at {mine}, chest {(chest >= 0 ? "placed" : "FAILED")}");
		if (chest < 0)
			return;
		(int Type, int Amount)[] content = { (ItemID.MiningHelmet, 1), (ItemID.GoldBar, 12), (ItemID.IronBar, 15), (ItemID.HealingPotion, 5), (ItemID.SpelunkerPotion, 3), (ItemID.GoldCoin, 3) };
		for (int i = 0; i < content.Length; i++)
			(Main.chest[chest].item[i] = new Item()).SetDefaults(content[i].Type);
		for (int i = 0; i < content.Length; i++)
			Main.chest[chest].item[i].stack = content[i].Amount;
	}

	private static void GrowPlants()
	{
		WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2); // Trees look at the shape of the ground.
		plants.ForEach(plant => plant());
		for (int column = Shore; column < Main.maxTilesX - Shore; column++)
		{
			int row = ground[column];
			if (Main.tile[column, row].HasTile && Main.tile[column, row].TileType == TileID.Grass && !Main.tile[column, row - 1].HasTile && WorldGen.genRand.Next(5) < 4)
				WorldGen.PlaceTile(column, row - 1, TileID.Plants, mute: true);
		}
		WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
	}

	private static void MoveIn()
	{
		Log($"without a place: {missed} things");
		foreach (Village village in villages)
		{
			Place place = village.Settle();
			Log($"{village.Name} {place?.Area}: " + string.Join(", ", village.Spots.GroupBy(spot => spot.Kind).Select(spots => $"{spots.Key} {spots.Count()}")));
		}
		(ground, cover, shape, here, villages, works, plants, waters) = (null, null, null, null, null, null, null, null);
	}
}
