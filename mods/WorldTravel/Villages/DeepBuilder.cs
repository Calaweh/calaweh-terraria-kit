using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Life;
using PlaceKit.People;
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
/// Generates the deep town. It stands on the side of a mountain, between the sea and a wall against the corruption.
/// The whole town is one building on one grid: all rooms share their walls and floors, and <see cref="plan"/> is its drawing.
/// The caves, the ore and the plants around it come from the same functions with which the game makes its own worlds.
/// </summary>
public static class DeepBuilder
{
	private const int Shore = 200, FarShore = 1190, SeaLevel = 212, SeaDepth = 20, Ground = 204, FirstWall = 470; // The ground is that of the valley.
	private const int TunnelMouth = 246, LakeLeft = 684, LakeRight = 744, WallInside = 774, WallOutside = 792, Corruption = 816;
	private const int CavesLeft = 250, CavesRight = 1130;
	private const int Storey = Carpenter.Storey, Top = 8, Bottom = -7, Middle = 4; // Storeys above the valley and below it; the bay with the shaft.
	private const int GalleryLength = 96, GalleryHeight = 5;

	private static readonly int[] bays = { 12, 17, 11, 15, 22, 13, 12, 16, 11, 12 }; // From wall to wall.

	/// <summary>How far each storey is moved to the side, from the attic to the lowest street. Above the ground houses only lean out a little; under it nobody built after a plan.</summary>
	private static readonly int[] sway = { 1, -1, 1, 0, 0, -1, 0, 1, 0, -3, 3, -1, 2, -3, 3, -2 };

	/// <summary>Where the rope hangs, from the left wall of a storey that is not moved. It is far enough from the walls of all of them.</summary>
	private static readonly int[] ropeAt = { 6, 11, 5, 9, 11, 8, 5, 10, 6, 7 };
	private static readonly int[] galleries = { Ground + 64, Ground + 90, Ground + 118 }; // Their floors.

	/// <summary>On which storey each part of the town stands: it climbs the side of the mountain.</summary>
	private static readonly int[] slope = { 5, 5, 4, 3, 2, 2, 1, 1, 0, 0 };

	/// <summary>The outline of the land: column, and tiles above the valley.</summary>
	private static readonly (int X, int Up)[] outline =
	{
		(236, 0), (250, 0), (274, 26), (290, 29), (316, 72), (334, 77), (350, 97), (364, 99), (384, 79), (400, 76), (422, 50), (434, 46), (446, 30), (FirstWall, 30), // The mountain.
		(FirstWall + 141, 0), (656, 0), (660, 3), (673, 3), (680, 0), (LakeRight + 2, 0), (755, 9), (762, 10), (771, 0), (Corruption, 0),
		(848, 19), (878, 3), (914, 28), (948, 2), (984, 23), (1018, 4), (1060, 21), (1104, 3), (1150, 0),
	};

	/// <summary>
	/// One letter for each room, from the attic to the lowest street.
	/// h home, d home for two, S storehouse, o bakery, n kitchen, w weaver, s smithy, b library, k tavern, m town hall, x tax office, g garden under lamps,
	/// l the shaft, T terrace. = open air over the square, c the cave with the street, r only a rope through the rock, # rock, . nothing.
	/// </summary>
	private static readonly string[] plan =
	{
		".h........",
		".h.h......",
		".h.h......",
		"hhTh.h....", // Here the first houses stand on the mountain.
		"wdoh=h.h..",
		"dhdk=hhh..",
		"bsSn=mxh..", // The square.
		"hdhhlhohTh",
		"gdhhlhdhsS", // The valley. On the left, the tunnel through the mountain.
		"hhgdlsdbwh",
		"hddhldh#h#",
		"##hdlhd#h#",
		"#hrcccrhh#",
		"hdhccchdhh", // The street in the cave.
		"hdhccchd#h",
		"hsSccckhsh",
	};

	private static int[] ground, walls;
	private static IslandShape shape;
	private static Village town;
	private static List<Action> plants;
	private static int missed;

	private static int Shaft => walls[Middle] + bays[Middle] / 2;
	private static int Floor(int level) => Ground - level * Storey;
	private static int WallAt(int index, int level) => walls[index] + (level > Top || level < Bottom ? 0 : sway[Top - level]);
	private static int Square => Floor(slope[Middle]);
	private static char At(int bay, int level) => bay < 0 || bay >= bays.Length || level > Top || level < Bottom ? '.' : plan[Top - level][bay];
	private static bool IsRoom(char kind) => char.IsLetter(kind) && kind is not ('T' or 'c' or 'r');

	public static List<GenPass> Tasks() => new()
	{
		Step("Land", () =>
		{
			Prepare();
			BuildLand();
		}),
		Step("Caves", MakeCaves),
		Step("Mine", DigMine),
		Step("Town", BuildTown),
		Step("Around", BuildAround),
		Step("Life", Decorate),
		Step("People", MoveIn),
	};

	private static GenPass Step(string name, Action work) => new PassLegacy("WorldTravel: Deep " + name, (progress, _) =>
	{
		progress.Message = ModContent.GetInstance<WorldTravel>().GetLocalization("Villages.BuildingDeep").Value;
		work();
	});

	private static void Log(string text) => ModContent.GetInstance<WorldTravel>().Logger.Info("Villages: " + text);
	private static void Try(bool stands) => missed += stands ? 0 : 1;
	private static void AddSpot(string kind, int x, int y) => town.Spots.Add(new Spot(kind, new Point(x, y)));

	// The land.

	private static void Prepare()
	{
		(ground, plants, missed) = (new int[Main.maxTilesX], new(), 0);
		shape = new IslandShape(ground);
		walls = new int[bays.Length + 1];
		walls[0] = FirstWall;
		for (int i = 0; i < bays.Length; i++)
			walls[i + 1] = walls[i] + bays[i];
		town = new Village("Deep", Style.Town, TileID.Grass,
			"Miner", "Guard", "Smith", "Miner", "Baker", "Scholar", "Miner", "Herbalist", "Farmer", "Weaver", "Guard", "Farmer", "Woodcutter", "Shepherd", "Miner", "Baker", "Smith", "Miner", "Farmer", "Guard",
			"Miner", "Guard", "Cook", "Miner", "Baker", "Mayor", "Miner", "Herbalist", "Farmer", "TaxCollector", "Guard", "Farmer", "Woodcutter", "Shepherd", "Miner", "Baker", "Cook", "Miner", "Farmer", "Guard")
		{
			MostPeople = 40, Left = TunnelMouth - 6, Right = WallOutside + 6, Top = Ground - 90, Bottom = galleries[^1] + 14,
		};
	}

	private static void BuildLand()
	{
		Main.worldSurface = SeaLevel + SeaDepth + 6;
		Main.rockLayer = Ground + 56;
		Main.dayTime = true;
		Main.time = 10000;
		for (int x = 0; x < Main.maxTilesX; x++)
		{
			ground[x] = HeightAt(x);
			if (x > Shore && Math.Abs(ground[x] - ground[x - 1]) > 2 && !IsTown(x)) // Everybody can climb it.
				ground[x] = ground[x - 1] + 2 * Math.Sign(ground[x] - ground[x - 1]);
			bool isMountain = x > 256 && x < FirstWall - 26;
			bool isSand = x < Shore + 34 || x > FarShore - 34;
			for (int y = ground[x]; y < Main.maxTilesY; y++)
			{
				int depth = y - ground[x];
				bool isSoft = depth < (isMountain ? 5 + shape.Noise(x, y, 14) * 22 : 16 + shape.Noise(x, y, 12) * 12) + shape.Noise(x, y, 4) * 3; // Bare rock on the mountain.
				Tile tile = Main.tile[x, y];
				(tile.HasTile, tile.TileType) = (true, (ushort)(isSand && isSoft ? TileID.Sand : depth == 0 && isSoft ? TileID.Grass : isSoft ? TileID.Dirt : TileID.Stone));
				if (depth > 1 && y < Main.worldSurface + 10 + shape.Noise(x, y, 9) * 12)
					tile.WallType = isSand && isSoft ? WallID.HardenedSand : isSoft ? WallID.DirtUnsafe : WallID.Stone;
			}
		}
		for (int x = 0; x < Main.maxTilesX; x++)
		{
			for (int y = SeaLevel; y < ground[x] && x is < Shore or > FarShore; y++)
			{
				Tile tile = Main.tile[x, y];
				(tile.LiquidType, tile.LiquidAmount) = (LiquidID.Water, byte.MaxValue);
			}
		}
	}

	private static bool IsTown(int x) => x >= FirstWall && x <= walls[^1];

	private static int HeightAt(int x)
	{
		if (x < Shore || x > FarShore)
			return SeaLevel + Math.Min((int)(Math.Max(Shore - x, x - FarShore) * 0.35 + shape.Noise(x, 0, 14) * 4), SeaDepth);
		if (x < outline[0].X)
			return SeaLevel - (x - Shore) * (SeaLevel - Ground) / (outline[0].X - Shore);
		if (x > outline[^1].X)
			return Ground + (x - outline[^1].X) * (SeaLevel - Ground) / (FarShore - outline[^1].X);
		if (IsTown(x))
			return Floor(slope[Math.Min(Array.FindLastIndex(walls, wall => wall <= x), slope.Length - 1)]);
		if (x is > LakeLeft and < LakeRight)
			return Ground + (int)(17 * IslandShape.Smooth(Math.Min(x - LakeLeft, LakeRight - x) / 17.0) + shape.Noise(x, 0, 11) * Math.Min(5, Math.Min(x - LakeLeft, LakeRight - x)));
		int next = Array.FindIndex(outline, point => point.X > x);
		if (next <= 0)
			return Ground;
		((int left, int from), (int right, int to)) = (outline[next - 1], outline[next]);
		double rough = from == to && from <= 30 ? 0 : Math.Min(1, Math.Min(x - left, right - x) / 6.0 + (from > 30 && to > 30 ? 1 : 0)); // Flat pieces are for people.
		return Ground - from - (int)((to - from) * IslandShape.Smooth((x - left) / (double)(right - left)) + rough * (shape.Noise(x, 0, 13) * 13 + shape.Noise(x, 0, 5) * 5));
	}

	/// <summary>The order of the game itself: dirt in the rock, small caves, long caves, ore, gems. The amounts for each tile are the same, only ore is a little more.</summary>
	private static void MakeCaves()
	{
		const int left = CavesLeft, right = CavesRight;
		int deepest = Main.maxTilesY - 50, area = (right - left) * (deepest - Ground);
		void Run(double perTile, int top, int bottom, int type, int thin, int thick, int shortest, int longest)
		{
			for (int i = 0; i < area * perTile; i++)
				WorldGen.TileRunner(WorldGen.genRand.Next(left, right), WorldGen.genRand.Next(top, bottom), WorldGen.genRand.Next(thin, thick), WorldGen.genRand.Next(shortest, longest), type);
		}
		Run(0.003, Ground + 26, deepest, TileID.Dirt, 2, 6, 2, 40);
		Run(0.0002, Ground + 6, Ground + 40, TileID.ClayBlock, 4, 14, 10, 40);
		Run(0.0003, Ground + 8, Ground + 30, TileID.Stone, 4, 12, 5, 30);
		Run(0.0002, Ground + 60, deepest, TileID.Silt, 5, 12, 5, 30);
		Run(0.0011, Ground + 30, deepest, -1, 2, 5, 2, 20);
		Run(0.0006, Ground + 46, deepest, -1, 8, 15, 7, 30);
		Run(0.00013, Ground + 70, deepest, -1, 6, 18, 50, 260);
		Run(0.0003, Ground + 14, deepest, TileID.Copper, 3, 6, 2, 7);
		Run(0.0003, Ground + 30, deepest, TileID.Iron, 3, 7, 3, 7);
		Run(0.0002, Ground + 60, deepest, TileID.Silver, 3, 6, 3, 6);
		Run(0.00015, Ground + 86, deepest, TileID.Gold, 4, 7, 4, 7);
		foreach (int gem in new int[] { TileID.Amethyst, TileID.Topaz, TileID.Sapphire, TileID.Emerald, TileID.Ruby, TileID.Diamond })
			Run(0.00002, Ground + 70, deepest, gem, 2, 5, 3, 8);
		MakeMushroomCave(Shaft + 62, (galleries[1] + galleries[2]) / 2 - 3);
		for (int i = 0; i < 26; i++) // The mountain is not solid either.
		{
			int x = WorldGen.genRand.Next(290, 440), top = ground[x] + 16;
			if (top < Ground - 12)
				WorldGen.TileRunner(x, WorldGen.genRand.Next(top, Ground - 10), WorldGen.genRand.Next(3, 8), WorldGen.genRand.Next(5, 25), i % 3 == 0 ? TileID.Copper : i % 3 == 1 ? TileID.Dirt : -1);
		}
		// A cave from the slope over the sea down to the tunnel.
		shape.Tunnel(304, ground[304] + 1, 336, Ground - 34, 4, false, open: true);
		shape.Dig(346, Ground - 32, 15, 7, false);
		shape.Tunnel(354, Ground - 30, 374, Ground - 3, 3.2, false);
	}

	/// <summary>A cave of glowing mushrooms between two galleries.</summary>
	private static void MakeMushroomCave(int middle, int row)
	{
		for (int x = middle - 44; x <= middle + 44; x++)
		{
			for (int y = row - 20; y <= row + 20; y++)
			{
				if (Main.tile[x, y].HasTile && Vector2.Distance(new Vector2(x, y * 2.2f), new Vector2(middle, row * 2.2f)) < 38 * (1 + shape.Noise(x, y, 7)))
					Main.tile[x, y].TileType = TileID.Mud;
			}
		}
		shape.Dig(middle, row, 26, 8, false);
	}

	// The mine.

	private static int GalleryFloor(int gallery, int away) => galleries[gallery] + (int)Math.Round(Math.Sin(Math.Max(0, Math.Abs(away) - 4) / 11.0 + gallery) * 2 - Math.Sin(gallery) * 2);

	private static void DigMine()
	{
		for (int gallery = 0; gallery < galleries.Length; gallery++)
		{
			int number = gallery;
			DigPassage(Shaft - GalleryLength, Shaft + GalleryLength, x => GalleryFloor(number, x - Shaft), Shaft);
			foreach (int away in new[] { -80, -48, -22, 26, 50, 84 })
				AddSpot("mine", Shaft + away, GalleryFloor(gallery, away));
		}
		// Ore where the galleries lead.
		for (int gallery = 0; gallery < galleries.Length; gallery++)
		{
			int[] kinds = gallery == 0 ? new int[] { TileID.Copper, TileID.Iron } : gallery == 1 ? new int[] { TileID.Iron, TileID.Silver } : new int[] { TileID.Silver, TileID.Gold };
			for (int away = -GalleryLength + 6; away < GalleryLength; away += WorldGen.genRand.Next(9, 16))
				WorldGen.TileRunner(Shaft + away, GalleryFloor(gallery, away) + (WorldGen.genRand.NextBool() ? 6 : -11), WorldGen.genRand.Next(4, 7), WorldGen.genRand.Next(3, 8), WorldGen.genRand.Next(kinds));
		}
		foreach ((int gallery, int away) in new[] { (0, -62), (0, 66), (1, -36), (1, 38) }) // More ways between them, so that not everybody meets at the shaft.
			Rope(Shaft + away, GalleryFloor(gallery, away), GalleryFloor(gallery + 1, away));
		DigPassage(TunnelMouth, FirstWall - 1, _ => Ground, 0); // From the sea through the mountain to the town.
		Rope(Shaft - 88, Ground, GalleryFloor(0, -88));
		Rope(424, ground[424], Ground); // From the top of the mountain.
	}

	/// <summary>A way under the ground with frames of timber and torches. Over natural caves it is a bridge.</summary>
	private static void DigPassage(int left, int right, Func<int, int> floorAt, int without)
	{
		for (int x = left; x <= right; x++)
		{
			int floor = floorAt(x), roof = floor - GalleryHeight;
			for (int y = roof - 16; y < roof; y++) // What falls would close the way.
			{
				if (Main.tile[x, y] is { HasTile: true } tile && TileID.Sets.Falling[tile.TileType])
					tile.TileType = TileID.Stone;
			}
			Carpenter.ClearArea(x, x, roof, floor - 1);
			if (floor > ground[x])
				for (int y = roof; y < floor; y++)
					Main.tile[x, y].WallType = shape.Noise(x, y, 6) > 0 ? WallID.Stone : WallID.Cave6Unsafe;
			if (!WorldGen.SolidTile(x, floor))
				Carpenter.Platform(x, x, floor, ItemID.WoodPlatform);
			else
			{
				Tile tile = Main.tile[x, floor];
				(tile.Slope, tile.IsHalfBlock) = (SlopeType.Solid, false);
			}
		}
		for (int x = left + 4; x < right - 2; x += 9)
		{
			int floor = floorAt(x);
			if (Math.Abs(x - without) < 4 || floor - GalleryHeight < ground[x])
				continue;
			Carpenter.Fill(x - 2, x + 2, floor - GalleryHeight - 1, floor - GalleryHeight - 1, TileID.WoodBlock);
			for (int y = floor - GalleryHeight; y < floor; y++)
				Carpenter.Block(x, y, TileID.WoodenBeam);
			if (x + 4 < right)
				WorldGen.PlaceTile(x + 4, floorAt(x + 4) - 4, TileID.Torches, mute: true);
		}
	}

	/// <summary>A narrow shaft with a rope from one floor to a lower one.</summary>
	private static void Rope(int x, int top, int bottom)
	{
		Carpenter.ClearArea(x - 1, x + 1, top, bottom - 1);
		Carpenter.Platform(x - 1, x + 1, top, ItemID.WoodPlatform);
		if (!WorldGen.SolidTile(x, bottom))
			Carpenter.Platform(x - 1, x + 1, bottom, ItemID.WoodPlatform);
		for (int y = top - 4; y < bottom; y++)
			Carpenter.Block(x, y, TileID.Rope);
	}

	// The town.

	/// <summary>Looks like chance, but is the same every time.</summary>
	private static int Mixed(int bay, int level) => (int)((uint)((bay + 3) * 7919 ^ (level + 20) * 104729) % 97);

	private static Style StyleAt(int bay, int level)
	{
		int mixed = Mixed(bay, level);
		level = level >= slope[bay] ? level - slope[bay] : Math.Min(level, -1); // Over or under the ground of this part.
		if (level > 0)
			return Style.Town with { Wall = (Mixed(bay, 0) % 3) switch { 0 => ItemID.WhiteDynastyWall, 1 => ItemID.PlankedWall, _ => ItemID.WoodWall } };
		if (level == 0)
			return Style.Town with { Frame = TileID.GrayBrick, Wall = mixed % 2 == 0 ? ItemID.StoneSlabWall : ItemID.PlankedWall };
		if (level > -4)
			return Style.Town with { Frame = TileID.GrayBrick, Wall = (mixed % 3) switch { 0 => ItemID.GrayBrickWall, 1 => ItemID.PlankedWall, _ => ItemID.StoneSlabWall } };
		return Style.Mountain with { Frame = TileID.StoneSlab, Wall = mixed % 2 == 0 ? ItemID.BorealWoodWall : ItemID.StoneSlabWall };
	}

	private static IEnumerable<(int Bay, int Level, char Kind)> Cells()
	{
		for (int level = Top; level >= Bottom; level--)
		{
			for (int bay = 0; bay < bays.Length; bay++)
				yield return (bay, level, At(bay, level));
		}
	}

	private static void BuildTown()
	{
		DigStreet();
		foreach ((int bay, int level, char kind) in Cells()) // Roofs first, so that higher houses stand in front of them.
		{
			if (IsRoom(kind) && At(bay, level + 1) == '.')
				BuildRoof(bay, level);
		}
		foreach ((int bay, int level, char kind) in Cells())
		{
			if (IsRoom(kind))
				BuildRoom(bay, level);
		}
		var ropes = new int[bays.Length];
		for (int bay = 0; bay < bays.Length; bay++)
			ropes[bay] = walls[bay] + ropeAt[bay];
		BuildSquare();
		for (int bay = 0; bay < bays.Length; bay++)
			HangRopes(bay, ropes[bay]);
		foreach ((int bay, int level, char kind) in Cells())
			CutDoors(bay, level, kind);
		foreach ((int bay, int level, char kind) in Cells())
		{
			if (IsRoom(kind))
				Furnish(bay, level, kind, ropes[bay]);
			else if (kind == 'T')
				PlantTerrace(bay, level);
		}
		FillStreet();
	}

	private static void BuildRoof(int bay, int level)
	{
		RoofShape roof = Style.Town.Shapes[bay % Style.Town.Shapes.Length];
		Style style = StyleAt(bay, level) with { Roof = (bay / 2 % 2) == 0 ? TileID.RedDynastyShingles : TileID.BlueDynastyShingles };
		Carpenter.Roof(style, roof, WallAt(bay, level), bays[bay] + 1, Floor(level) - Storey);
	}

	private static void BuildRoom(int bay, int level)
	{
		Style style = StyleAt(bay, level);
		int left = WallAt(bay, level), right = WallAt(bay + 1, level), floor = Floor(level), ceiling = floor - Storey;
		Carpenter.ClearArea(left + 1, right - 1, ceiling + 1, floor - 1);
		Carpenter.Fill(left, right, ceiling, ceiling, StyleAt(bay, Math.Min(level + 1, Top)).Frame);
		Carpenter.Fill(left, right, floor, floor, style.Frame);
		Carpenter.Fill(left, left, ceiling, floor, style.Frame);
		Carpenter.Fill(right, right, ceiling, floor, style.Frame);
		Carpenter.Wall(left + 1, right - 1, ceiling, floor, style.Wall);
		if (level < slope[bay])
			return;
		int count = bays[bay] >= 14 && Mixed(bay, level) % 3 > 0 ? 2 : 1;
		for (int i = 0; i < count; i++)
		{
			int x = left + (int)(bays[bay] * (i + 0.5) / count) + Mixed(bay, level + i) % 5 - 2;
			Carpenter.Wall(x, x + 1, ceiling + 2, ceiling + 3, style.Window);
		}
	}

	/// <summary>One rope through all rooms that lie above each other.</summary>
	private static void HangRopes(int bay, int x)
	{
		if (bay == Middle)
			return;
		for (int level = Top; level > Bottom; level--)
		{
			char above = At(bay, level), below = At(bay, level - 1);
			if (!(IsRoom(above) || above == 'r') || !(IsRoom(below) || below == 'r'))
				continue;
			int floor = Floor(level);
			if (below == 'r')
				Carpenter.ClearArea(x - 1, x + 1, floor + 1, floor + Storey);
			Carpenter.ClearArea(x - 1, x + 1, floor, floor);
			if (above != 'r')
				Carpenter.Platform(x - 1, x + 1, floor, StyleAt(bay, level).Platform);
			for (int y = (above == 'r' ? floor : floor - Storey + 1); y < floor + Storey; y++)
				Carpenter.Block(x, y, TileID.Rope);
		}
	}

	private static bool HasDoor(int bay, int level, int side)
	{
		char next = At(bay + side, level);
		return next switch
		{
			'.' => bay + side < 0 ? level == 0 || level == slope[0] : bay + side >= bays.Length && level == slope[^1], // The tunnel, the mountain and the valley.
			'=' => level == slope[Middle] || level == slope[Middle] + 2, // The square, and the bridge over it.
			'c' => level is Bottom or Bottom + 2, // The street, and the bridge over that.
			'T' => true,
			_ => IsRoom(next),
		};
	}

	private static void CutDoors(int bay, int level, char kind)
	{
		if (!IsRoom(kind))
			return;
		foreach (int side in new[] { -1, 1 })
		{
			if (!HasDoor(bay, level, side) || side < 0 && IsRoom(At(bay - 1, level))) // The other room has made it.
				continue;
			Carpenter.Door(WallAt(side < 0 ? bay : bay + 1, level), Floor(level) - 1, StyleAt(bay, level).Door);
		}
	}

	private static void Furnish(int bay, int level, char kind, int rope)
	{
		Style style = StyleAt(bay, level);
		int floor = Floor(level), left = WallAt(bay, level) + 1, right = WallAt(bay + 1, level) - 1;
		var room = new Room(left, right, floor, rope, true);
		(Thing, Action<Point>) Spot(Thing thing, string spot) => (thing, place => AddSpot(spot, place.X, place.Y));
		(Thing, Action<Point>) Plain(Thing thing) => (thing, null);
		int needed = 1;
		var things = new List<(Thing, Action<Point>)>();
		switch (kind)
		{
			case 'h':
				things.Add(Spot(style.Bed, "bed"));
				break;
			case 'd':
				things.AddRange(new[] { Spot(style.Bed, "bed"), Spot(style.Bed, "bed") });
				break;
			case 'o':
				things.AddRange(new[] { Spot(ItemID.Furnace, "oven"), Plain(ItemID.CookingPot), Plain(ItemID.Keg) });
				break;
			case 'n':
				things.AddRange(new[] { Spot(ItemID.CookingPot, "kitchen"), Plain(ItemID.Furnace), Spot(style.Table, EatMeal.Table), Plain(ItemID.Barrel) });
				break;
			case 'm':
				things.AddRange(new[] { Spot(style.Table, "hall"), Plain(style.Chair), Plain(style.Bookcase), Plain(ItemID.GrandfatherClock) });
				break;
			case 'x':
				things.AddRange(new[] { Spot(ItemID.Safe, "taxes"), Plain(style.Table), Plain(style.Chair) });
				break;
			case 'w':
				things.AddRange(new[] { Spot(ItemID.Loom, "loom"), Plain(ItemID.LivingLoom) });
				break;
			case 's':
				things.AddRange(new[] { Spot(ItemID.IronAnvil, "forge"), Plain(ItemID.Furnace) });
				needed = 2;
				break;
			case 'b':
				things.AddRange(new[] { Spot(style.Bookcase, "books"), Plain(style.Bookcase), Plain(style.Bookcase) });
				break;
			case 'k':
				things.AddRange(new[] { Spot(style.Table, EatMeal.Table), Plain(style.Chair), Plain(ItemID.Keg), Spot(style.Table, EatMeal.Table), Plain(style.Chair) });
				break;
			case 'g':
				PlantGarden(left, right, floor, rope);
				needed = 0;
				break;
			case 'S':
				FillStore(left, right, floor, rope, style, bay);
				needed = 0;
				break;
			case 'l':
				things.AddRange(new[] { Plain(ItemID.WoodenCrate), Plain(style.Table), Plain(ItemID.Barrel), Plain(VillageThings.Trestle), Plain(ItemID.WoodenCrate) });
				needed = 0;
				break;
		}
		if (kind is not ('g' or 'S'))
		{
			Thing[] more = { style.Table, style.Chair, style.Dresser, style.Bookcase, ItemID.Barrel };
			things.AddRange(more.OrderBy(_ => WorldGen.genRand.Next()).Select(Plain));
			missed += Math.Max(0, needed - Carpenter.Fit(room, things));
		}
		int lantern = (left + right) / 2;
		if (Math.Abs(lantern - rope) < 2)
			lantern = rope + 4;
		Carpenter.Furnish(lantern, floor - Storey + 1, style.Lantern, hangs: true);
	}

	/// <summary>For the repair of the city wall, and to sow the few herbs.</summary>
	private static readonly (int Item, int Count)[] extras =
	{
		(ItemID.GrayBrick, 60), (ItemID.StoneSlabWall, 40), (ItemID.WoodPlatform, 30), (ItemID.BlinkrootSeeds, 2), (ItemID.MoonglowSeeds, 2), (ItemID.ShiverthornSeeds, 2), (ItemID.DaybloomSeeds, 10),
	};

	private static void FillStore(int left, int right, int floor, int rope, Style style, int bay)
	{
		int x = Beside(left, right, rope);
		int chest = WorldGen.PlaceChest(x, floor - 1);
		Try(chest >= 0);
		AddSpot("store", x, floor);
		int slot = 0;
		foreach (Item item in chest >= 0 && town.Spots.Count(spot => spot.Kind == "store") == 1 ? Supplies.For(Style.Town).Concat(extras.Select(extra => new Item(extra.Item, extra.Count))) : Array.Empty<Item>())
			Main.chest[chest].item[slot++] = item;
		foreach ((int away, int up) in new[] { (2, 1), (2, 3), (4, 1) })
		{
			if (Math.Abs(x + away - rope) > 2 && Math.Abs(x + away + 1 - rope) > 1 && x + away + 1 < right) // A column stays free beside the door.
				Try(Carpenter.Furnish(x + away, floor - up, ItemID.WoodenCrate));
		}
	}

	/// <summary>Where the larger half of a room begins, beside its rope.</summary>
	private static int Beside(int left, int right, int rope) => right - rope > rope - left ? rope + 2 : left + 1;

	/// <summary>Planter boxes of the Dryad in a cellar. The game lets herbs grow in them everywhere. Only a few: whoever wants many herbs has a reason to grow them.</summary>
	private const int Boxes = 4;

	private static void PlantGarden(int left, int right, int floor, int rope)
	{
		int[] boxes = { ItemID.BlinkrootPlanterBox, ItemID.MoonglowPlanterBox, ItemID.ShiverthornPlanterBox, ItemID.DayBloomPlanterBox };
		int first = Beside(left, right, rope), count = 0;
		for (int x = first; x < right && Math.Abs(x - rope) > 1 && count < Boxes; x++, count++)
			Try(WorldGen.PlaceTile(x, floor - 1, TileID.PlanterBox, true, true, style: ContentSamples.ItemsByType[boxes[count]].placeStyle));
		AddSpot("garden", first + 3, floor);
	}

	private static void PlantTerrace(int bay, int level)
	{
		int left = WallAt(bay, level) + 1, right = WallAt(bay + 1, level) - 1, floor = Floor(level);
		Carpenter.Wall(left, right, floor - 2, floor - 1, ItemID.WoodenFence);
		Carpenter.Furnish(left + 3, floor - 1, ItemID.LampPost);
		for (int x = left + 5; x < left + 7; x++)
			WorldGen.PlaceTile(x, floor - 1, TileID.PlanterBox, true, true, style: ContentSamples.ItemsByType[ItemID.DayBloomPlanterBox].placeStyle);
	}

	/// <summary>The square, the head of the shaft under its small roof, and a bridge from house to house over it.</summary>
	private static void BuildSquare()
	{
		int left = walls[Middle] + 1, right = walls[Middle + 1] - 1, bridge = Floor(slope[Middle] + 2), street = Floor(Bottom), end = galleries[^1];
		Carpenter.Fill(left, right, Square, Square, TileID.GrayBrick);
		Carpenter.Platform(left, right, bridge, ItemID.WoodPlatform);
		Carpenter.Wall(left, right, bridge - 2, bridge - 1, ItemID.WoodenFence);
		foreach (int x in new[] { left + 4, right - 4 })
			Carpenter.Furnish(x, bridge + 1, ItemID.ChainLantern, hangs: true);
		foreach (int x in new[] { Shaft - 3, Shaft + 3 })
			Carpenter.Fill(x, x, Square - 4, Square - 1, TileID.WoodenBeam);
		Carpenter.Fill(Shaft - 3, Shaft + 3, Square - 5, Square - 5, TileID.WoodBlock);
		for (int i = 0; i < 3; i++)
			Carpenter.Fill(Shaft - 4 + i * 2, Shaft + 4 - i * 2, Square - 6 - i, Square - 6 - i, TileID.RedDynastyShingles);
		Carpenter.Wall(left, right, Square - 2, Square - 1, ItemID.WoodenFence);
		Try(VillageThings.NoticeBoard.TryPlace(left + 1, Square - 1, 0));
		Try(VillageThings.Well.TryPlace(right - 5, Square - 1, 0));
		AddSpot("square", left + 5, Square);

		for (int y = Square; y < end; y++) // Down to the lowest gallery.
		{
			bool isFloor = y == Square || y > Square && y <= street && (y - Ground) % Storey == 0 && (IsRoom(At(Middle, (Ground - y) / Storey)) || IsRoom(At(Middle, (Ground - y) / Storey + 1)) || y == street) || galleries.Contains(y);
			Carpenter.ClearArea(Shaft - 1, Shaft + 1, y, y);
			if (isFloor)
				Carpenter.Platform(Shaft - 1, Shaft + 1, y, ItemID.WoodPlatform);
		}
		for (int y = street + 1; y < galleries[0] - GalleryHeight; y++)
		{
			Carpenter.Block(Shaft - 2, y, TileID.GrayBrick);
			Carpenter.Block(Shaft + 2, y, TileID.GrayBrick);
		}
		for (int y = Square - 4; y < end; y++)
			Carpenter.Block(Shaft, y, TileID.Rope);
	}

	// The street in the cave.

	private static (int Left, int Right) Street()
	{
		int first = plan[Top - Bottom].IndexOf('c'), last = plan[Top - Bottom].LastIndexOf('c');
		return (walls[first] + 1, walls[last + 1] - 1);
	}

	private static void DigStreet()
	{
		(int left, int right) = Street();
		int floor = Floor(Bottom), top = Floor(-3) + 2, most = sway.Max();
		(left, right) = (left - most, right + most); // The rooms beside it are built into it, each storey as far as it goes.
		for (int x = left; x <= right; x++)
		{
			int edge = Math.Min(x - left, right - x), roof = top + (int)(2 + shape.Noise(x, 7, 9) * 5 + shape.Noise(x, 3, 4) * 3 + Math.Max(0, 5 - edge) * 0.6);
			for (int y = Floor(-3) + 1; y < floor + 5; y++)
			{
				if (y >= roof && y < floor)
					Carpenter.Clear(x, y);
				else
					Carpenter.Block(x, y, y < floor ? TileID.Stone : TileID.Mud);
				Main.tile[x, y].WallType = y < floor && shape.Noise(x, y, 10) is > -0.3 and var wall ? wall > 0.1 ? WallID.Cave6Unsafe : WallID.Stone : y < floor ? WallID.MushroomUnsafe : WallID.None;
			}
			Main.tile[x, floor].TileType = Math.Abs(x - (left + right) / 2) < 17 ? TileID.GrayBrick : TileID.MushroomGrass;
		}
	}

	private static void FillStreet()
	{
		(int left, int right) = Street();
		int floor = Floor(Bottom), bridge = Floor(Bottom + 2);
		int sideways = sway[^3];
		Carpenter.Platform(left + sideways, right + sideways, bridge, ItemID.BorealWoodPlatform);
		for (int x = left + sideways; x <= right + sideways; x++)
		{
			if (Math.Abs(x - Shaft) > 1)
				Carpenter.Wall(x, x, bridge - 1, bridge - 1, ItemID.BorealWoodFence);
		}
		Carpenter.Block(Shaft, bridge, TileID.Rope);
		foreach (int x in new[] { left + 6, left + 15, right - 15, right - 6 })
			Carpenter.Furnish(x, bridge + 1, ItemID.ChainLantern, hangs: true);
		Try(VillageThings.Fountain.TryPlace(Shaft - 15, floor - 1, 0));
		foreach ((int away, int style) in new[] { (5, 1), (-5, 2), (15, 0) })
			Try(VillageThings.Stall.TryPlace(Shaft + away + (away < 0 ? -1 : 0), floor - 1, style));
		foreach (int x in new[] { left + 1, right - 4 })
			Decorations.Mushroom.TryPlace(x, floor - 1, 1);
		for (int x = left; x < right; x += 3)
		{
			for (int y = Floor(-3) + 2; y < bridge - 7; y++)
			{
				if (WorldGen.SolidTile(x, y - 1) && !WorldGen.SolidTile(x, y) && Math.Abs(x - Shaft) > 3)
					(x % 2 == 0 ? Decorations.Stalactite : Decorations.LongVine).TryPlace(x, y, x % 3);
			}
		}
		Try(Carpenter.Furnish(Shaft + 13, floor - 1, ItemID.LampPost));
		AddSpot("square", Shaft - 5, floor);
		AddSpot("gate", Shaft + 11, floor);
		foreach (int x in new[] { left + 4, right - 4 })
			plants.Add(() => WorldGen.GrowShroom(x, floor));
	}

	// Outside.

	private static void BuildAround()
	{
		int last = walls[^1], meadow = Floor(slope[0]);
		// The mountain.
		for (int x = 262; x < FirstWall - 28; x += WorldGen.genRand.Next(4, 9))
			AddTree(x);
		Try(((Thing)VillageThings.LogPile).Place(FirstWall - 20, meadow - 1));
		AddSpot("woods", FirstWall - 12, meadow);
		AddSpot("gate", TunnelMouth + 3, Ground);
		Try(Carpenter.Furnish(TunnelMouth - 2, Ground - 1, ItemID.LampPost));
		// The valley.
		// The middle is between this column and the next one. Two posts stand there.
		int middle = last + 24, wide = 2 * VillageThings.Wheat.Width;
		Carpenter.Fill(middle - 17, middle + 18, Ground + 1, Ground + 3, TileID.Dirt);
		for (int terrace = 0; terrace < Terraces.Length; terrace++)
		{
			(int half, int plants) = Terraces[terrace];
			int floor = Ground - terrace * Storey;
			if (terrace > 0)
				BuildTerrace(middle, half, floor);
			for (int i = 0; i < plants; i++)
			{
				foreach (int left in new[] { middle + 2 + i * (wide + 1), middle - (i + 1) * (wide + 1) + 1 })
				{
					for (int x = left; x < left + wide; x += VillageThings.Wheat.Width) // Only the grass from which it grows is yellow.
						Try(terrace == 0 ? VillageThings.Sow(x, floor) : VillageThings.Wheat.TryPlace(x, floor - 1, (terrace + i + x) % VillageThings.Wheat.Styles));
				}
			}
			AddSpot("field", middle, floor);
		}
		for (int i = 0; i < 3; i++)
			AddSpot("sheep", 662 + i * 4, ground[662 + i * 4]);
		AddSpot("pasture", 669, ground[669]);
		FillLake();
		Landmarks.Bridge(LakeLeft - 3, LakeRight + 3, Ground);
		for (int x = LakeRight + 6; x < WallInside - 6; x += 5)
			Grow(x); // People walk here: no ledges.
		Fence(FirstWall - 24, FirstWall - 1);
		Fence(last + 1, LakeLeft);
		Fence(LakeRight, WallInside - 1);
		BuildWall();
		SpreadCorruption();
		for (int x = Shore + 6; x < Shore + 34; x += 6)
		{
			int column = x;
			plants.Add(() => WorldGen.GrowPalmTree(column, ground[column]));
		}
		bool built = Harbor.TryBuild(-1, out Point pier);
		Log($"pier {(built ? "built" : "FAILED")} at {pier}");
		(Main.spawnTileX, Main.spawnTileY) = (last + 3, Ground); // In front of the lowest house.
		PlaceGifts(last + 4);
	}

	/// <summary>A golden chest beside where players arrive, for them: it is no store of the town. The bright blocks look like nothing in the town, so everybody sees what a player has built.</summary>
	private static void PlaceGifts(int x)
	{
		int[] gifts = { ItemID.Zenith, ItemID.ChlorophyteWarhammer, ItemID.Wood, ItemID.RubyGemsparkBlock, ItemID.SapphireGemsparkBlock, ItemID.EmeraldGemsparkBlock, ItemID.TopazGemsparkBlock };
		int chest = WorldGen.PlaceChest(x, Ground - 1, style: 1);
		Try(chest >= 0);
		for (int i = 0; chest >= 0 && i < gifts.Length; i++)
		{
			var gift = new Item(gifts[i]);
			gift.stack = gift.maxStack;
			Main.chest[chest].item[i] = gift;
		}
	}

	/// <summary>From the ground up: columns and plants on each side of the middle. Beside the plants is room to walk and for the ropes.</summary>
	private static readonly (int Half, int Plants)[] Terraces = { (0, 3), (16, 2), (12, 1), (8, 1) };

	/// <summary>One planter box that is the floor, on posts, with a rope at each end. Each terrace is shorter than the one below, so that all of them get light.</summary>
	private static void BuildTerrace(int middle, int half, int floor)
	{
		int left = middle + 1 - half, right = middle + half;
		Try(VillageThings.PlaceBox(left, right, floor));
		foreach (int x in new[] { left, middle, middle + 1, right })
		{
			for (int y = floor + 1; y < floor + Storey; y++) // Down to the box below, not through it.
				Carpenter.Block(x, y, TileID.WoodenBeam);
		}
		foreach (int rope in new[] { left - 2, right + 2 }) // Whoever climbs needs room on both sides of it.
		{
			Carpenter.Platform(rope - 1, rope + 1, floor, ItemID.WoodPlatform);
			for (int y = floor - 3; y < floor + Storey; y++)
				Carpenter.Block(rope, y, TileID.Rope);
		}
		Carpenter.Wall(left, right, floor - 1, floor - 1, ItemID.WoodenFence);
	}

	/// <summary>Two high, on the ground. Where it stands, no wild monsters appear: see <see cref="QuietVillages"/>.</summary>
	private static void Fence(int left, int right)
	{
		for (int x = left; x <= right; x++)
			Carpenter.Wall(x, x, ground[x] - 2, ground[x] - 1, ItemID.WoodenFence);
	}

	private static void FillLake()
	{
		for (int x = LakeLeft - 6; x <= LakeRight + 6; x++)
		{
			for (int y = ground[x]; y < ground[x] + 10; y++) // So that no cave drinks it.
			{
				if (!Main.tile[x, y].HasTile)
					Carpenter.Block(x, y, TileID.Dirt);
			}
			for (int y = Ground + 1; y < ground[x]; y++)
			{
				Tile tile = Main.tile[x, y];
				(tile.LiquidType, tile.LiquidAmount) = (LiquidID.Water, byte.MaxValue);
			}
			if (x is > LakeLeft and < LakeRight)
				Main.tile[x, ground[x]].TileType = ground[x] < Ground + 5 ? TileID.Grass : TileID.Sand;
		}
	}

	/// <summary>
	/// The wall of the town, with a room for the guards on each storey. Arrows fly out through stairs of wood that lean on a single block of stone, and nothing comes in.
	/// The gate is one storey up: monsters cannot reach it, and a rope leads to it.
	/// </summary>
	private static void BuildWall()
	{
		const int Storeys = 4, Gate = 1, Foundation = 34;
		int deck = Floor(Storeys), rope = WallInside + 3;
		Carpenter.Fill(WallInside, WallOutside, deck, Ground + Foundation, TileID.GrayBrick);
		Carpenter.Fill(WallOutside + 1, Corruption - 1, Ground, Ground + 2, TileID.StoneSlab); // Nothing grows here.
		for (int storey = 0; storey < Storeys; storey++)
		{
			int floor = Floor(storey), ceiling = Floor(storey + 1);
			Carpenter.ClearArea(WallInside + 1, WallOutside - 2, ceiling + 1, floor - 1);
			Carpenter.Wall(WallInside + 1, WallOutside - 1, ceiling, floor, ItemID.StoneSlabWall);
			Carpenter.Platform(rope - 1, rope + 1, ceiling, ItemID.WoodPlatform);
			for (int y = ceiling - (storey == Storeys - 1 ? 3 : 0); y < floor; y++)
				Carpenter.Block(rope, y, TileID.Rope);
			Carpenter.Furnish(WallInside + 6, ceiling + 1, ItemID.ChainLantern, hangs: true);
			if (storey % 2 == 1) // The guards sleep where they work.
			{
				foreach (int x in new[] { WallInside + 7, WallInside + 11 })
				{
					Try(Carpenter.Furnish(x, floor - 1, ItemID.Bed));
					AddSpot("bed", x + 1, floor);
				}
			}
			else
			{
				Try(Carpenter.Furnish(WallInside + 7, floor - 1, ItemID.WoodenTable));
				Try(Carpenter.Furnish(WallInside + 11, floor - 1, ItemID.Barrel));
			}
			if (storey == Gate)
			{
				Carpenter.ClearArea(WallOutside - 1, WallOutside - 1, floor - 3, floor - 1);
				Carpenter.Door(WallOutside, floor - 1, ItemID.WoodenDoor);
				Carpenter.Platform(WallOutside + 1, WallOutside + 5, floor, ItemID.WoodPlatform);
				for (int y = floor - 3; y < Ground; y++)
					Carpenter.Block(WallOutside + 4, y, TileID.Rope);
				continue;
			}
			for (int y = floor - Loophole; y < floor; y++)
				Carpenter.Block(WallOutside - 1, y, TileID.Platforms, SlopeType.SlopeDownRight);
			AddSpot("gate", WallOutside - 2, floor);
			AddSpot(Watch.Spot, WallOutside - 2, floor);
		}
		Carpenter.Door(WallInside, Ground - 1, ItemID.WoodenDoor);
		Carpenter.Block(WallOutside, deck - 1, TileID.GrayBrick);
		Carpenter.Block(WallInside, deck - 1, TileID.GrayBrick);
		for (int x = WallInside; x <= WallOutside; x++) // Battlements.
			Carpenter.Wall(x, x, (x - WallInside) % 4 < 2 ? deck - 3 : deck - 2, deck - 1, ItemID.StoneSlabWall);
		AddSpot("gate", WallOutside - 2, deck);
		AddSpot(Watch.Spot, WallOutside - 2, deck);
	}

	/// <summary>Rows of stairs in an opening for arrows. With four, people fall out of it.</summary>
	private const int Loophole = 3;

	/// <summary>The land beyond the wall, with the chasms of the game.</summary>
	private static void SpreadCorruption()
	{
		foreach (int x in new[] { 880, 950, 1020 })
			WorldGen.ChasmRunner(x, ground[x], WorldGen.genRand.Next(50, 90), true);
		for (int x = Corruption; x < FarShore + 10; x++)
		{
			int deepest = Ground + 70 + (int)(shape.Noise(x, 0, 20) * 40) - Math.Max(0, 40 - (x - Corruption)) * 2;
			for (int y = ground[x] - 2; y < deepest; y++)
			{
				Tile tile = Main.tile[x, y];
				tile.TileType = tile.TileType switch
				{
					TileID.Grass => TileID.CorruptGrass,
					TileID.Stone => TileID.Ebonstone,
					TileID.Sand => TileID.Ebonsand,
					_ => tile.TileType,
				};
				tile.WallType = tile.WallType switch
				{
					WallID.DirtUnsafe => WallID.CorruptGrassUnsafe,
					WallID.Stone => WallID.EbonstoneUnsafe,
					WallID.HardenedSand => WallID.CorruptHardenedSand,
					_ => tile.WallType,
				};
			}
		}
		for (int x = Corruption + 6; x < FarShore - 40; x += WorldGen.genRand.Next(5, 11))
			AddTree(x);
	}

	/// <summary>With a small ledge, because trees of the game need level ground.</summary>
	private static void AddTree(int x)
	{
		int level = ground[x], type = x > Corruption ? TileID.CorruptGrass : TileID.Grass;
		for (int column = x - 2; column <= x + 2; column++)
		{
			if (Math.Abs(ground[column] - level) > 5)
				continue;
			for (int y = Math.Min(level, ground[column]) - 1; y < Math.Max(level, ground[column]) + 2; y++)
			{
				if (y < level)
				{
					Carpenter.Clear(column, y);
					Main.tile[column, y].WallType = WallID.None;
				}
				else
					Carpenter.Block(column, y, y == level ? type : TileID.Dirt);
			}
			ground[column] = level;
		}
		Grow(x);
	}

	private static void Grow(int x) => plants.Add(() =>
	{
		for (int tries = 0; tries < 20 && Main.tile[x, ground[x] - 1].TileType != TileID.Trees; tries++)
			WorldGen.GrowTree(x, ground[x]);
	});

	// What lives in the ground.

	private static bool IsOpen(int x, int y) => !Main.tile[x, y].HasTile;
	private static bool IsGround(int x, int y, int type) => Main.tile[x, y] is { HasTile: true } tile && tile.TileType == type;

	private static void Decorate()
	{
		var random = WorldGen.genRand;
		(int streetLeft, int streetRight) = Street();
		for (int x = CavesLeft; x < CavesRight; x++)
		{
			for (int y = Ground + 18; y < Main.maxTilesY - 45; y++)
			{
				Tile tile = Main.tile[x, y];
				if (!tile.HasTile || tile.TileType is not (TileID.Stone or TileID.Mud) || !IsOpen(x - 1, y) && !IsOpen(x + 1, y) && !IsOpen(x, y - 1) && !IsOpen(x, y + 1))
					continue;
				if (tile.TileType == TileID.Mud)
					tile.TileType = TileID.MushroomGrass;
				else if (shape.Noise(x, y, 40) > 0.12)
					tile.TileType = x < Shaft - 40 ? TileID.GreenMoss : x < Shaft + 50 ? TileID.BlueMoss : TileID.PurpleMoss;
			}
		}
		WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
		plants.ForEach(plant => plant());
		for (int x = Shore; x < FarShore; x++)
		{
			bool isCorrupt = IsGround(x, ground[x], TileID.CorruptGrass);
			if ((isCorrupt || IsGround(x, ground[x], TileID.Grass)) && IsOpen(x, ground[x] - 1) && Main.tile[x, ground[x] - 1].LiquidAmount == 0 && random.Next(5) < 4)
				WorldGen.PlaceTile(x, ground[x] - 1, isCorrupt ? TileID.CorruptPlants : TileID.Plants, mute: true);
		}
		for (int x = CavesLeft; x < CavesRight; x++)
		{
			for (int y = Ground + 19; y < Main.maxTilesY - 45; y++)
			{
				if (!IsOpen(x, y) || Main.wallHouse[Main.tile[x, y].WallType] || Math.Abs(x - Shaft) < 3)
					continue;
				if (IsGround(x, y + 1, TileID.MushroomGrass))
				{
					if (random.NextBool(9))
						WorldGen.GrowShroom(x, y + 1);
					else if (random.NextBool())
						WorldGen.PlaceTile(x, y, TileID.MushroomPlants, mute: true);
				}
				else if (WorldGen.SolidTile(x, y + 1) && random.NextBool(6))
				{
					int choice = random.Next(10);
					if (choice < 2)
						WorldGen.PlacePot(x, y, TileID.Pots, random.Next(4));
					else if (choice < 5)
						WorldGen.PlaceTile(x, y, TileID.LargePiles, mute: true, style: random.Next(7, 13));
					else
						WorldGen.PlaceSmallPile(x, y, random.Next(6), random.Next(2));
				}
				else if (IsGround(x, y - 1, TileID.Stone) && random.NextBool(4))
					WorldGen.PlaceTight(x, y);
			}
		}
		for (int i = 0; i < 60; i++) // Cobwebs in the corners of the caves.
			WorldGen.TileRunner(random.Next(CavesLeft + 10, CavesRight - 10), random.Next(galleries[^1] + 20, Main.maxTilesY - 60), random.Next(3, 7), random.Next(1, 4), TileID.Cobweb, addTile: true, overRide: false);
		HideChests();
		WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
	}

	/// <summary>For players who go further than the galleries.</summary>
	private static void HideChests()
	{
		int hidden = 0;
		for (int tries = 0; tries < 4000 && hidden < 6; tries++)
		{
			int x = WorldGen.genRand.Next(CavesLeft + 10, CavesRight - 10), y = WorldGen.genRand.Next(galleries[^1] + 20, Main.maxTilesY - 60);
			if (!WorldGen.SolidTile(x, y + 1) || !WorldGen.SolidTile(x + 1, y + 1) || !IsOpen(x, y) || !IsOpen(x + 1, y) || !IsOpen(x, y - 1) || !IsOpen(x + 1, y - 1))
				continue;
			int chest = WorldGen.PlaceChest(x, y, style: 1);
			if (chest < 0)
				continue;
			hidden++;
			int slot = 0;
			foreach ((int item, int count) in new (int, int)[] { (WorldGen.genRand.Next(new int[] { ItemID.CloudinaBottle, ItemID.HermesBoots, ItemID.BandofRegeneration, ItemID.MagicMirror, ItemID.LuckyHorseshoe, ItemID.ShoeSpikes }), 1), (ItemID.GoldBar, 8), (ItemID.HealingPotion, 4), (ItemID.SpelunkerPotion, 2), (ItemID.GoldCoin, 2) })
				Main.chest[chest].item[slot++] = new Item(item, count);
		}
	}

	private static void MoveIn()
	{
		Log($"without a place: {missed} things");
		Place place = town.Settle();
		Log($"{town.Name} {place?.Area}: " + string.Join(", ", town.Spots.GroupBy(spot => spot.Kind).Select(spots => $"{spots.Key} {spots.Count()}")));
		(ground, walls, shape, town, plants) = (null, null, null, null, null);
	}
}
