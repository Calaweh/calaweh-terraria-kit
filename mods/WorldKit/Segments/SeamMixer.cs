using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace WorldKit.Segments;

/// <summary>
/// The rock under a sea between two parts of a map. Two worlds that are put beside each other end in a straight cut from the sea floor to hell.
/// Here the columns around it are made anew from many uneven pieces of the land on both sides, each from the same depth.
/// </summary>
public static class SeamMixer
{
	private const int Core = 52, Wave = 30; // Columns on each side that are new everywhere, and so many more here and there.
	private const int From = 100, To = 360; // Where the pieces come from.
	private const int PieceWidth = 30, PieceHeight = 24, Shift = 5, Tries = 40;
	private const int Rounded = 2; // Tiles beside a cut.
	private const int Bottom = 6; // Rows at the end of the map that stay.

	/// <summary>One piece: its middle, and what is added to a place in it to get the place that is copied.</summary>
	private readonly record struct Piece(float X, float Y, int ToX, int ToY);

	// Buildings and ruins. Pieces with them are not taken.
	private static readonly HashSet<int> built = new()
	{
		TileID.WoodBlock, TileID.GrayBrick, TileID.StoneSlab, TileID.LihzahrdBrick, TileID.ObsidianBrick, TileID.HellstoneBrick, TileID.LivingWood, TileID.WoodenBeam,
		TileID.LivingMahogany, TileID.IridescentBrick, TileID.SandstoneBrick, TileID.GoldBrick, TileID.Hive, TileID.ShimmerBlock,
	};

	/// <param name="seam">The first column of the right part.</param>
	/// <param name="top">For a column: the first row that may change, under the sand of the sea.</param>
	public static void Mix(int seam, Func<int, int> top, int seed)
	{
		var random = new UnifiedRandom(seed);
		int bottom = Main.maxTilesY - Bottom, highest = Enumerable.Range(seam - Core - Wave, 2 * (Core + Wave)).Min(top);
		float[] phases = Enumerable.Range(0, 12).Select(_ => random.NextFloat(MathF.Tau)).ToArray();
		float Noise(float at, int kind) => (MathF.Sin(at * 0.021f + phases[kind]) + MathF.Sin(at * 0.057f + phases[kind + 1]) * 0.6f + MathF.Sin(at * 0.17f + phases[kind + 2]) * 0.25f) / 1.85f; // -1 to 1.

		int firstRow = highest / PieceHeight - 2, rows = bottom / PieceHeight + 3 - firstRow, half = (Core + Wave) / PieceWidth + 2;
		var pieces = new Piece[2 * half + 1, rows];
		for (int i = 0; i <= 2 * half; i++)
		{
			for (int j = 0; j < rows; j++)
			{
				float x = (i - half + random.NextFloat(-0.45f, 0.45f)) * PieceWidth, y = (j + firstRow + random.NextFloat(-0.45f, 0.45f)) * PieceHeight;
				bool isLeft = x + random.NextFloat(-0.7f, 0.7f) * Core < 0;
				Piece best = default;
				int least = int.MaxValue;
				for (int n = 0; n < Tries && least > 0; n++)
				{
					if (n == Tries / 2)
						isLeft = !isLeft; // Nothing but buildings on this side.
					int middle = (isLeft ? -1 : 1) * random.Next(From + PieceWidth, To - PieceWidth);
					var one = new Piece(x, y, middle - (int)x, random.Next(-Shift, Shift + 1));
					int bad = Built(seam + middle, (int)y + one.ToY);
					if (bad < least)
						(best, least) = (one, bad);
				}
				pieces[i, j] = best;
			}
		}

		int left = seam - Core - Wave - 1, width = 2 * (Core + Wave) + 2;
		var origin = new int[width, bottom]; // Which piece a tile comes from, or 0 for the old land.
		for (int i = 0; i < width; i++)
		{
			int x = left + i, away = x - seam;
			for (int y = top(x); y < bottom; y++)
			{
				int reach = Core + (int)((Noise(y, away < 0 ? 0 : 3) + 1) / 2 * Wave);
				if (away < -reach || away >= reach || IsBuilt(Main.tile[x, y])) // A dungeon that reaches so far stays whole.
					continue;
				// The borders between the pieces are bent.
				float px = away + 7 * Noise(y * 3.1f + away, 6), py = y + 6 * Noise(away * 3.7f - y, 9);
				int nearI = (int)MathF.Round(px / PieceWidth) + half, nearJ = (int)MathF.Round(py / PieceHeight) - firstRow, chosen = 0;
				float nearest = float.MaxValue;
				for (int a = Math.Max(0, nearI - 1); a <= Math.Min(2 * half, nearI + 1); a++)
				{
					for (int b = Math.Max(0, nearJ - 1); b <= Math.Min(rows - 1, nearJ + 1); b++)
					{
						float dx = px - pieces[a, b].X, dy = py - pieces[a, b].Y, distance = dx * dx + dy * dy;
						if (distance < nearest)
							(nearest, chosen) = (distance, a * rows + b);
					}
				}
				origin[i, y] = chosen + 1;
				Piece piece = pieces[chosen / rows, chosen % rows];
				Copy(Math.Clamp(x + piece.ToX, seam - LongMap.SeaReach, seam + LongMap.SeaReach), Math.Clamp(y + piece.ToY, top(x), bottom - 1), x, y);
			}
		}
		RemoveHalves(left, width, origin);
		Round(left, width, bottom, origin);
		Settle(left - Core, left + width + Core, highest, bottom);
	}

	/// <summary>How much of a piece was built by somebody.</summary>
	private static int Built(int x, int y)
	{
		int count = 0;
		for (int i = -PieceWidth; i <= PieceWidth; i += 3)
		{
			for (int j = -PieceHeight; j <= PieceHeight; j += 3)
			{
				Tile tile = Main.tile[x + i, Math.Clamp(y + j, 0, Main.maxTilesY - 1)];
				count += IsBuilt(tile) ? 1 : 0;
			}
		}
		return count;
	}

	private static bool IsBuilt(Tile tile) => tile.HasTile && (Main.tileDungeon[tile.TileType] || built.Contains(tile.TileType)) || Main.wallDungeon[tile.WallType] || Main.wallHouse[tile.WallType];

	/// <summary>Only ground, walls and liquids: things of several tiles would be cut.</summary>
	private static void Copy(int fromX, int fromY, int x, int y)
	{
		Tile from = Main.tile[fromX, fromY], to = Main.tile[x, y];
		if (IsBuilt(from))
		{
			to.ClearEverything();
			(to.HasTile, to.TileType) = (true, y < Main.UnderworldLayer ? TileID.Stone : TileID.Ash);
			return;
		}
		to.CopyFrom(from);
		(to.RedWire, to.BlueWire, to.GreenWire, to.YellowWire, to.HasActuator) = (false, false, false, false, false);
		if (to.HasTile && (Main.tileFrameImportant[to.TileType] || !Main.tileSolid[to.TileType]))
			to.HasTile = false;
	}

	/// <summary>Things of the old land that stood on the border.</summary>
	private static void RemoveHalves(int left, int width, int[,] origin)
	{
		const int near = 3;
		var open = new Queue<(int X, int Y)>();
		for (int i = near; i < width - near; i++)
		{
			for (int y = near; y < origin.GetLength(1) - near; y++)
			{
				if (origin[i, y] == 0)
					continue;
				foreach ((int a, int b) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
				{
					if (origin[i + a, y + b] == 0)
						open.Enqueue((left + i + a, y + b));
				}
			}
		}
		while (open.TryDequeue(out (int X, int Y) at))
		{
			Tile tile = Main.tile[at.X, at.Y];
			if (!tile.HasTile || !Main.tileFrameImportant[tile.TileType])
				continue;
			int type = tile.TileType;
			tile.HasTile = false;
			for (int a = -1; a <= 1; a++)
			{
				for (int b = -1; b <= 1; b++)
				{
					if (Main.tile[at.X + a, at.Y + b] is { HasTile: true } next && next.TileType == type)
						open.Enqueue((at.X + a, at.Y + b));
				}
			}
		}
	}

	/// <summary>Rock and caves beside a cut grow together, as caves do that the game makes.</summary>
	private static void Round(int left, int width, int bottom, int[,] origin)
	{
		var cut = new List<(int X, int Y)>();
		for (int i = Rounded; i < width - Rounded; i++)
		{
			for (int y = Rounded; y < bottom - Rounded; y++)
			{
				bool isNear = false;
				for (int a = -Rounded; a <= Rounded && !isNear; a++)
				{
					for (int b = -Rounded; b <= Rounded && !isNear; b++)
						isNear = origin[i + a, y + b] != origin[i, y] && (origin[i, y] != 0 || origin[i + a, y + b] != 0);
				}
				if (isNear && !(Main.tile[left + i, y] is { HasTile: true } tile && (Main.tileFrameImportant[tile.TileType] || IsBuilt(tile))))
					cut.Add((left + i, y));
			}
		}
		static bool IsRock(int x, int y) => Main.tile[x, y] is { HasTile: true } tile && Main.tileSolid[tile.TileType];
		for (int round = 0; round < 4; round++)
		{
			var changes = new List<(int X, int Y, int Type)>();
			foreach ((int x, int y) in cut)
			{
				int count = 0, type = 0;
				for (int a = -1; a <= 1; a++)
				{
					for (int b = -1; b <= 1; b++)
					{
						if ((a != 0 || b != 0) && IsRock(x + a, y + b))
							(count, type) = (count + 1, Main.tile[x + a, y + b].TileType);
					}
				}
				if (IsRock(x, y) ? count <= 3 : count >= 5)
					changes.Add((x, y, IsRock(x, y) ? -1 : type));
			}
			foreach ((int x, int y, int type) in changes)
			{
				Tile tile = Main.tile[x, y];
				tile.HasTile = type >= 0;
				if (type >= 0)
					(tile.TileType, tile.LiquidAmount, tile.Slope, tile.IsHalfBlock) = ((ushort)type, 0, SlopeType.Solid, false);
			}
		}
	}

	/// <summary>Lava and water run down and to the sides until they are level, so that no wall of them is left.</summary>
	private static void Settle(int left, int right, int top, int bottom)
	{
		const int rounds = 60, far = 90;
		static bool IsFree(int x, int y) => Main.tile[x, y].LiquidAmount == 0 && !(Main.tile[x, y].HasTile && Main.tileSolid[Main.tile[x, y].TileType] && !Main.tileSolidTop[Main.tile[x, y].TileType]);
		bool moves = true;
		for (int round = 0; round < rounds && moves; round++)
		{
			moves = false;
			for (int y = bottom - 2; y >= top; y--)
			{
				for (int x = left; x < right; x++)
				{
					Tile tile = Main.tile[x, y];
					if (tile.LiquidAmount == 0)
						continue;
					int toX = x;
					if (!IsFree(x, y + 1))
					{
						toX = -1;
						for (int side = -1; side <= 1 && toX < 0; side += 2)
						{
							for (int at = x + side; Math.Abs(at - x) < far && at >= left && at < right && IsFree(at, y); at += side)
							{
								if (!IsFree(at, y + 1))
									continue;
								toX = at;
								break;
							}
						}
						if (toX < 0)
							continue;
					}
					int toY = y + 1;
					while (toY + 1 < bottom && IsFree(toX, toY + 1))
						toY++;
					Tile to = Main.tile[toX, toY];
					(to.LiquidType, to.LiquidAmount) = (tile.LiquidType, tile.LiquidAmount);
					tile.LiquidAmount = 0;
					moves = true;
				}
			}
		}
	}
}
