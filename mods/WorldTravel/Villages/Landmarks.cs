using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Villages;

/// <summary>The building by which each village is known from far away. All of them stand with their middle at a column, on the first row of the earth.</summary>
public static class Landmarks
{
	/// <summary>A hollow tower with doors, a rope in the middle and floors to rest on.</summary>
	/// <param name="look">Half of the width, the block of the edge and the wall behind it, for each height.</param>
	private static void Tower(int middle, int ground, int height, Func<int, (int Half, int Edge, int Wall)> look, Style style, int floorEvery)
	{
		for (int up = 0; up < height; up++)
		{
			int y = ground - 1 - up;
			(int half, int edge, int wall) = look(up);
			int next = up + 1 < height ? look(up + 1).Half : half;
			Carpenter.ClearArea(middle - half, middle + half, y, y);
			Carpenter.Wall(middle - half + 1, middle + half - 1, y, y, wall);
			Carpenter.Fill(middle - half, middle - Math.Min(half, next), y, y, edge); // Two blocks where it gets thinner.
			Carpenter.Fill(middle + Math.Min(half, next), middle + half, y, y, edge);
			if (up > 0 && up % floorEvery == 0)
				Carpenter.Platform(middle - half + 1, middle + half - 1, y, style.Platform);
			Carpenter.Block(middle, y, TileID.Rope);
		}
		int bottom = look(0).Half;
		Carpenter.Fill(middle - bottom, middle + bottom, ground, ground, look(0).Edge);
		Carpenter.Doors(middle - bottom, middle + bottom, ground - 1, style.Door);
	}

	public static void Lighthouse(int middle, int ground)
	{
		const int height = 25;
		Style style = Style.Fishing with { Roof = TileID.RedDynastyShingles };
		Tower(middle, ground, height, up => (up < 13 ? 4 : 3, up / 5 % 2 == 0 ? TileID.MarbleBlock : TileID.RedBrick, up / 5 % 2 == 0 ? ItemID.WhiteDynastyWall : ItemID.RedStuccoWall), style, 8);

		int gallery = ground - 1 - height;
		Carpenter.Fill(middle - 5, middle + 5, gallery, gallery, TileID.StoneSlab);
		Carpenter.Platform(middle - 1, middle + 1, gallery, ItemID.StonePlatform);
		Carpenter.Block(middle, gallery, TileID.Rope);
		Carpenter.Wall(middle - 5, middle + 5, gallery - 1, gallery - 1, ItemID.IronFence);
		foreach (int x in new[] { middle - 3, middle + 3 })
			Carpenter.Fill(x, x, gallery - 5, gallery - 1, TileID.Glass);
		Carpenter.ClearArea(middle - 3, middle - 3, gallery - 3, gallery - 1); // Out to the gallery.
		Carpenter.ClearArea(middle + 3, middle + 3, gallery - 3, gallery - 1);
		Carpenter.Wall(middle - 2, middle + 2, gallery - 5, gallery - 1, ItemID.GlassWall);
		Carpenter.Fill(middle - 3, middle + 3, gallery - 6, gallery - 6, TileID.StoneSlab);
		Carpenter.Fill(middle - 1, middle + 1, gallery - 5, gallery - 5, TileID.TopazGemspark);
		Carpenter.Roof(style, RoofShape.Gable, middle - 3, 7, gallery - 6);
	}

	public static void Windmill(int middle, int ground)
	{
		const int height = 17;
		Tower(middle, ground, height, up => (up < 4 ? 5 : up < 10 ? 4 : 3, up < 4 ? TileID.StoneSlab : TileID.WoodBlock, up < 4 ? ItemID.StoneSlabWall : ItemID.WhiteDynastyWall), Style.Farming, 7);
		Carpenter.Fill(middle - 3, middle + 3, ground - 1 - height, ground - 1 - height, TileID.WoodBlock);
		Carpenter.Roof(Style.Farming, RoofShape.Gable, middle - 3, 7, ground - 1 - height);
		int hub = ground - 14;
		Carpenter.Block(middle, hub, ModContent.TileType<WindmillSails>());
	}

	public static void ClockTower(int middle, int ground)
	{
		const int height = 24;
		bool IsBand(int up) => up is 9 or 23;
		Tower(middle, ground, height, up => (4, IsBand(up) || up % 4 == 0 ? TileID.MarbleBlock : TileID.RedBrick, IsBand(up) ? ItemID.WhiteDynastyWall : ItemID.RedStuccoWall), Style.Market, 10);
		foreach (int x in new[] { middle - 2, middle + 1 })
			Carpenter.Wall(x, x + 1, ground - 9, ground - 6, ItemID.GlassWall);
		Carpenter.Fill(middle - 5, middle + 5, ground - 1 - height, ground - 1 - height, TileID.MarbleBlock);
		Carpenter.Roof(Style.Market, RoofShape.Steep, middle - 4, 9, ground - 1 - height);
		int clock = ground - 21;
		Carpenter.ClearArea(middle - 2, middle + 2, clock, clock + 6); // The rope ends below the clock.
		Carpenter.Platform(middle - 3, middle + 3, clock + 6, Style.Market.Platform);
		VillageThings.ClockFace.TryPlace(middle - 2, clock + 4, 0);

		int chest = WorldGen.PlaceChest(middle + 1, ground - 1, style: 1);
		if (chest >= 0)
			Main.chest[chest].item[0] = new Item(ItemID.GoldCoin, 5);
	}

	/// <summary>A living tree with a house in it. One can walk through the trunk.</summary>
	/// <returns>The rooms of the house.</returns>
	public static List<Room> GreatTree(int middle, int ground)
	{
		const int height = 30, level = 18, thick = 2, half = 4;
		Style style = Style.Forest;
		var random = WorldGen.genRand;
		int floor = ground - level;
		for (int up = 0; up < height; up++)
		{
			int y = ground - 1 - up;
			Carpenter.Fill(middle - half, middle + half, y, y, TileID.LivingWood);
			if (up < height - 5)
			{
				Carpenter.ClearArea(middle - half + thick, middle + half - thick, y, y);
				Carpenter.Wall(middle - half + 1, middle + half - 1, y, y, ItemID.LivingWoodWall);
			}
			if (up < level + 4)
				Carpenter.Block(middle, y, TileID.Rope);
		}
		foreach (int up in new[] { 6, 12 })
			Carpenter.Wall(middle + 1, middle + 2, ground - 1 - up, ground - up, ItemID.GlassWall);
		foreach (int side in new[] { -1, 1 }) // Roots, above the doors.
		{
			for (int up = 4; up < 9; up++)
				Carpenter.Block(middle + side * (half + 1), ground - 1 - up, TileID.LivingWood);
		}
		Carpenter.Fill(middle - half - 1, middle + half + 1, ground, ground, TileID.LivingWood);
		Carpenter.ClearArea(middle - half, middle - half + thick, ground - 3, ground - 1);
		Carpenter.ClearArea(middle + half - thick, middle + half, ground - 3, ground - 1);
		Carpenter.Doors(middle - half, middle + half, ground - 1, style.Door);

		// Branches that carry the platform.
		foreach (int side in new[] { -1, 1 })
		{
			for (int i = 0; i < 8; i++)
				Carpenter.Fill(Math.Min(middle + side * (half + i), middle + side * (half + i + 1)), Math.Max(middle + side * (half + i), middle + side * (half + i + 1)), floor + 8 - i, floor + 8 - i, TileID.LivingWood);
			for (int i = 0; i < 11; i++)
				Carpenter.Fill(middle + side * (half + i) - 1, middle + side * (half + i), floor - 9 - i / 2, floor - 8 - i / 2, TileID.LivingWood);
			Carpenter.ClearArea(Math.Min(middle + side * half, middle + side * 2), Math.Max(middle + side * half, middle + side * 2), floor - 3, floor - 1);
		}
		Carpenter.Platform(middle - 16, middle + 7, floor, style.Platform);
		Carpenter.Block(middle, floor, TileID.Rope);
		Carpenter.Wall(middle - 16, middle - half - 1, floor - 2, floor - 1, ItemID.WoodenFence);
		int home = middle + half + 4;
		List<Room> rooms = Carpenter.House(style, new HouseDesign(RoofShape.Gable, 1, 10), home, floor, chimney: false);
		Carpenter.Furnish(middle - 13, floor + 1, style.Lantern, hangs: true);

		Crown(middle, floor);
		return rooms;
	}

	/// <summary>Round clumps of leaves. Under each one there is a dark edge, so that they stand out from each other.</summary>
	private static void Crown(int middle, int floor)
	{
		(int X, int Y, int Size)[] clumps =
		{
			(-25, -7, 6), (26, -9, 6), (-17, -9, 8), (18, -15, 8), (-22, -14, 7), (24, -16, 7), (0, -15, 9), (-10, -17, 9), (11, -19, 9),
			(-17, -21, 8), (19, -23, 7), (-5, -25, 9), (7, -27, 8), (-13, -27, 6), (15, -28, 5), (1, -31, 6),
		};
		var random = WorldGen.genRand;
		foreach ((int x, int y, int size) in clumps)
		{
			for (int i = -size - 2; i <= size + 2; i++)
			{
				for (int j = -size; j <= size; j++)
				{
					int column = middle + x + i, row = floor + y + j;
					double far = Math.Sqrt(i * i / 1.4 + j * j * 1.5) / size + (random.NextDouble() - 0.5) * 0.08;
					Tile tile = Main.tile[column, row];
					bool isLeaf = tile.HasTile && tile.TileType == TileID.LeafBlock, isHouse = !isLeaf && (tile.HasTile || tile.WallType != WallID.None && tile.WallType != WallID.LivingLeaf);
					if (far > 1 || isHouse || row > floor - 5)
						continue;
					tile.WallType = WallID.LivingLeaf;
					if (far > 0.8 && j > 0)
						Carpenter.Clear(column, row);
					else
						Carpenter.Block(column, row, TileID.LeafBlock);
				}
			}
		}
	}

	/// <summary>The way into the mine, with a bell. The shaft goes down through the platform between its posts.</summary>
	public static void BellGate(int middle, int ground, int depth)
	{
		Style style = Style.Mountain;
		foreach (int side in new[] { -1, 1 })
			Carpenter.Fill(middle + side * 5 - (side < 0 ? 1 : 0), middle + side * 5 + (side < 0 ? 0 : 1), ground - 9, ground - 4, TileID.StoneSlab);
		Carpenter.Fill(middle - 6, middle + 6, ground - 10, ground - 9, TileID.StoneSlab);
		Carpenter.Wall(middle - 5, middle + 5, ground - 8, ground - 1, ItemID.StoneSlabWall);
		foreach (int x in new[] { middle - 5, middle + 5 })
			Carpenter.Post(x, ground - 3, TileID.BorealBeam);
		Carpenter.Roof(style, RoofShape.Gable, middle - 6, 13, ground - 10);
		VillageThings.Bell.TryPlace(middle - 1, ground - 8, 0);

		Carpenter.ClearArea(middle - 1, middle + 1, ground, ground + depth);
		Carpenter.Platform(middle - 1, middle + 1, ground, style.Platform);
		for (int y = ground + 1; y <= ground + depth; y++)
			Carpenter.Block(middle, y, TileID.Rope);
		foreach (int x in new[] { middle - 2, middle + 2 })
			Carpenter.Fill(x, x, ground, ground + depth - 8, TileID.GrayBrick);
	}

	/// <summary>Everybody can walk over it. It begins and ends at the height of the banks.</summary>
	public static void Bridge(int left, int right, int ground)
	{
		for (int x = left; x <= right; x++)
		{
			int up = Math.Min(2, Math.Min(x - left, right - x) / 4), y = ground - up;
			Carpenter.Block(x, y, TileID.WoodBlock);
			Carpenter.Wall(x, x, y - 2, y - 1, ItemID.WoodenFence);
			if (up == 2 && (x - left) % 8 == 0)
			{
				for (int below = y + 1; !WorldGen.SolidTile(x, below) && below < y + 40; below++)
				{
					Tile tile = Main.tile[x, below];
					(tile.HasTile, tile.TileType) = (true, TileID.WoodenBeam);
				}
			}
		}
	}
}
