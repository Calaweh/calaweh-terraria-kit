using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WorldKit.Segments;

namespace WorldKit.Lands;

/// <summary>Looks at a finished world and says what kind of land is where. It changes nothing.</summary>
public static class Survey
{
	private const int Border = 50, Above = 30, Below = 30; // Rows around the ground that belong to a patch.
	private const int Sky = 40; // So many rows without anything are the sky. Floating islands are farther away.

	/// <summary>The whole surface from left to right, in pieces of equal width.</summary>
	public static List<Patch> Surface(int width = 80)
	{
		var patches = new List<Patch>();
		for (int left = Border; left + width <= Main.maxTilesX - Border; left += width)
			patches.Add(SurfaceAt(left, width));
		return patches;
	}

	public static Patch SurfaceAt(int left, int width)
	{
		int[] ground = Enumerable.Range(left, width).Select(GroundAt).ToArray();
		int top = Math.Max(Border, ground.Min() - Above);
		// Only what is close to the ground of each column counts. Otherwise the inside of a mountain hides its snow.
		return Look(new Rectangle(left, top, width, ground.Max() + Below - top), ground);
	}

	/// <summary>Pieces between the surface and the underworld that have enough free room.</summary>
	/// <param name="free">From 0 to 1.</param>
	public static List<Patch> Caves(int width = 100, int height = 60, float free = 0.45f)
	{
		var patches = new List<Patch>();
		for (int left = Border; left + width <= Main.maxTilesX - Border; left += width / 2)
		{
			int top = LongMap.At(left)?.Rock ?? (int)Main.rockLayer;
			for (int y = top; y + height < Main.UnderworldLayer - Border; y += height / 2)
			{
				Patch patch = Look(new Rectangle(left, y, width, height), Array.Empty<int>());
				if (patch.Free >= free)
					patches.Add(patch);
			}
		}
		return patches;
	}

	/// <summary>The first solid row of the land in this column: not of a floating island, a tree or the water.</summary>
	public static int GroundAt(int x)
	{
		int y = LongMap.At(x)?.Surface ?? (int)Main.worldSurface;
		int found = y;
		for (int empty = 0; y > Border && empty < Sky; y--)
		{
			Tile tile = Main.tile[x, y];
			if (IsLand(tile))
				(found, empty) = (y, 0);
			else if (tile.WallType == 0)
				empty++;
		}
		return found;
	}

	private static bool IsGround(Tile tile) => tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && !Main.tileFrameImportant[tile.TileType];

	private static bool IsLand(Tile tile) => IsGround(tile) && tile.TileType is not (TileID.LivingWood or TileID.LeafBlock or TileID.LivingMahogany or TileID.LivingMahoganyLeaves or TileID.Cloud or TileID.RainCloud or TileID.SnowCloud);

	private static Patch Look(Rectangle area, int[] ground)
	{
		var tiles = new Dictionary<int, int>();
		int solid = 0, free = 0, wet = 0, all = 0;
		for (int x = area.Left; x < area.Right; x++)
		{
			(int from, int to) = ground.Length == 0 ? (area.Top, area.Bottom) : (ground[x - area.Left] - Above, ground[x - area.Left] + Below);
			for (int y = from; y < to; y++)
			{
				Tile tile = Main.tile[x, y];
				all++;
				if (IsGround(tile))
				{
					tiles[tile.TileType] = tiles.GetValueOrDefault(tile.TileType) + 1;
					solid++;
				}
				else if (tile.LiquidAmount > 0)
					wet++;
				else
					free++;
			}
		}
		int middle = area.Center.X;
		var patch = new Patch
		{
			Area = area, Ground = ground, Tiles = tiles, Solid = solid, Free = (float)free / all, Wet = (float)wet / all,
			ToSea = Math.Max(0, Math.Min(Math.Min(middle, Main.maxTilesX - middle), LongMap.DistanceToSeam(middle)) - WorldGen.beachDistance),
		};
		patch.Land = Land.Of(patch);
		return patch;
	}
}
