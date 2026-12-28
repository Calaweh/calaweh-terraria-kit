using System;
using System.Linq;
using Terraria;
using Terraria.ID;
using WorldKit.Lands;
using WorldTravel.Villages;

namespace WorldTravel.Lands;

/// <summary>
/// The line of the ground below a village. It stays uneven: only what is too steep to walk becomes a slope, and only the few columns under something that stands become level.
/// Nothing in the world changes before <see cref="Shape"/>.
/// </summary>
public sealed class Earth
{
	private const int Margin = 70; // Columns at each side in which it finds back to the land around it.
	private const float Steepest = 0.75f; // Rows for each column.
	private const int Above = 70, Firm = 6, Sky = 45;

	private readonly int[] natural, rows, soil, lowest; // The last one: the ground must stay above a room.
	private readonly bool isCave;

	/// <param name="floor">The ground of a cave, for each column. Without it, the ground is that of the world.</param>
	public Earth(int left, int width, Func<int, int> floor = null)
	{
		(Left, Right, isCave) = (left, left + width - 1, floor != null);
		(int from, int count) = (left - Margin, width + 2 * Margin);
		natural = Enumerable.Range(from, count).Select(floor ?? Survey.GroundAt).ToArray();
		soil = Enumerable.Range(0, count).Select(i => isCave ? TileID.Stone : SoilOf(from + i, natural[i])).ToArray();
		rows = natural.ToArray();
		lowest = Enumerable.Repeat(int.MaxValue, count).ToArray();
		// Between the lowest and the highest line that are not too steep.
		(float[] low, float[] high) = (natural.Select(row => (float)row).ToArray(), natural.Select(row => (float)row).ToArray());
		for (int i = 1; i < count; i++)
			(low[i], high[i]) = (Math.Max(low[i], low[i - 1] - Steepest), Math.Min(high[i], high[i - 1] + Steepest));
		for (int i = count - 2; i >= 0; i--)
			(low[i], high[i]) = (Math.Max(low[i], low[i + 1] - Steepest), Math.Min(high[i], high[i + 1] + Steepest));
		for (int i = Margin; i < Margin + width; i++)
			rows[i] = (int)Math.Round((low[i] + high[i]) / 2);
	}

	/// <summary>The columns of the village.</summary>
	public int Left { get; }
	public int Right { get; }

	/// <summary>The first row of the earth.</summary>
	public int this[int x] => rows[x - Left + Margin];

	public int SoilAt(int x) => soil[x - Left + Margin];

	/// <summary>The middle of all heights between these columns: about as much is dug as is filled up.</summary>
	public int MiddleOf(int left, int width) => Enumerable.Range(left, width).Select(x => this[x]).Order().ElementAt(width / 2);

	/// <summary>Makes some columns level. Those beside them follow, but only as far as they must.</summary>
	/// <param name="fixedUntil">Up to this column nothing may change any more.</param>
	/// <param name="isWall">Something holds the earth at its left side, so it may be as steep as it likes there.</param>
	/// <returns>The row, which can be a little different from the wanted one, because the way from the last level place must not be too steep.</returns>
	public int Level(int left, int width, int row, int fixedUntil, bool isWall = false)
	{
		row = Math.Min(row, Enumerable.Range(left - Left + Margin, width).Min(i => lowest[i]));
		if (fixedUntil >= Left && !isWall)
			row = Math.Clamp(row, this[fixedUntil] - Math.Max(0, left - fixedUntil - 1), this[fixedUntil] + Math.Max(0, left - fixedUntil - 1));
		for (int x = left; x < left + width; x++)
			rows[x - Left + Margin] = row;
		for (int x = left - 1; x > fixedUntil && x >= Left - Margin; x--)
			Follow(x, row, left - x);
		for (int x = left + width; x <= Right + Margin; x++)
			Follow(x, row, x - left - width + 1);
		return row;
	}

	private void Follow(int x, int row, int away)
	{
		ref int own = ref rows[x - Left + Margin];
		own = Math.Min(Math.Clamp(own, row - away, row + away), lowest[x - Left + Margin]);
	}

	/// <summary>There is a room under the ground: it stays covered, whatever comes later.</summary>
	/// <param name="row">The lowest that the ground may be.</param>
	public void Cover(int left, int width, int row)
	{
		for (int x = Math.Max(left, Left - Margin); x < left + width && x <= Right + Margin; x++)
			lowest[x - Left + Margin] = Math.Min(lowest[x - Left + Margin], row);
		for (int x = Left - Margin; x <= Right + Margin; x++)
		{
			int away = Math.Max(0, Math.Max(left - x, x - left - width + 1));
			ref int own = ref rows[x - Left + Margin];
			own = Math.Min(own, row + away);
		}
	}

	/// <summary>Gives the world this ground.</summary>
	public void Shape()
	{
		if (!isCave) // Beyond the village only until it meets the land.
		{
			for (int side = -1; side <= 1; side += 2)
			{
				int x = side < 0 ? Left - 1 : Right + 1;
				for (; x >= Left - Margin && x <= Right + Margin && Math.Abs(natural[x - Left + Margin] - this[x - side]) > 1; x += side)
					rows[x - Left + Margin] = this[x - side] + Math.Sign(natural[x - Left + Margin] - this[x - side]);
				for (; x >= Left - Margin && x <= Right + Margin; x += side)
					rows[x - Left + Margin] = natural[x - Left + Margin];
			}
		}
		for (int x = Left - (isCave ? 0 : Margin); x <= Right + (isCave ? 0 : Margin); x++)
		{
			if (x >= Left && x <= Right || this[x] != natural[x - Left + Margin])
				ShapeColumn(x);
		}
	}

	private void ShapeColumn(int x)
	{
		int level = this[x], ground = natural[x - Left + Margin], kind = SoilAt(x);
		for (int y = isCave ? Math.Min(ground, level) : Math.Max(Sky, Math.Min(ground, level) - Above); y < level; y++)
		{
			Main.tile[x, y].ClearEverything();
			if (isCave)
				Main.tile[x, y].WallType = WallID.Stone;
		}
		for (int y = level; y < Math.Max(ground, level + Firm); y++)
			Fill(x, y, kind, y == level);
		for (int y = level + 2; y < ground + 12; y++) // Grass that is under the earth now.
		{
			if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType is TileID.Grass or TileID.JungleGrass && ground - level > 1)
				Main.tile[x, y].TileType = (ushort)kind;
		}
	}

	/// <summary>Firm natural ground, where there is none yet.</summary>
	public static void Fill(int x, int y, int soil, bool isTop = false)
	{
		Tile tile = Main.tile[x, y];
		bool isFirm = tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && !Main.tileFrameImportant[tile.TileType];
		if (isTop || !isFirm)
			Carpenter.Block(x, y, isTop ? Covered(soil) : soil);
		else
			tile.Slope = SlopeType.Solid;
		if (tile.WallType == WallID.None && !isTop)
			tile.WallType = soil switch { TileID.SnowBlock => WallID.SnowWallUnsafe, TileID.Mud => WallID.MudUnsafe, TileID.HardenedSand => WallID.HardenedSand, TileID.Stone => WallID.Stone, _ => WallID.DirtUnsafe };
	}

	/// <summary>Rounds off the steps where nothing stands on them.</summary>
	public void Smooth()
	{
		for (int x = Left; x <= Right; x++)
		{
			int y = this[x];
			if (!Main.tile[x, y - 1].HasTile && Main.tile[x, y].TileType == Covered(SoilAt(x)))
				Tile.SmoothSlope(x, y, applyToNeighbors: false);
		}
	}

	private static int SoilOf(int x, int row) => (Main.tile[x, row].HasTile ? Main.tile[x, row].TileType : TileID.Dirt) switch
	{
		TileID.JungleGrass or TileID.Mud or TileID.MushroomGrass => TileID.Mud,
		TileID.SnowBlock or TileID.IceBlock => TileID.SnowBlock,
		TileID.Sand or TileID.HardenedSand or TileID.Sandstone => TileID.HardenedSand,
		TileID.Stone => TileID.Stone,
		_ => TileID.Dirt,
	};

	private static int Covered(int soil) => soil == TileID.Dirt ? TileID.Grass : soil == TileID.Mud ? TileID.JungleGrass : soil;
}
