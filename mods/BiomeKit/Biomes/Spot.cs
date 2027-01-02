using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeKit.Biomes;

/// <summary>A point of the world and what is around it: what a <see cref="Trait"/> looks at. Use it at once and do not keep it, because the numbers are used again for the next one.</summary>
public sealed class Spot
{
	/// <summary>So many tiles around the middle belong to it, as in the game.</summary>
	public const int Width = 170, Height = 124;
	private const int Step = 3; // Without a player only every ninth tile is counted.

	private static int[] counted = Array.Empty<int>();
	private static readonly int[] countedLiquids = new int[4];

	private readonly int[] tiles; // Null: the game has counted around the player of this computer.
	private readonly int[] liquids;

	/// <summary>In tiles.</summary>
	public Point Tile { get; }

	/// <summary>Who is there, or null when it is only about the place.</summary>
	public Player Player { get; }

	/// <summary>What else is true here.</summary>
	internal Reading Reading { get; init; }

	private Spot(Point tile, Player player, int[] tiles, int[] liquids) => (Tile, Player, this.tiles, this.liquids) = (tile, player, tiles, liquids);

	/// <summary>Around the player of this computer. It costs almost nothing.</summary>
	internal static Spot Of(Player player, Reading reading) => new(player.Center.ToTileCoordinates(), player, null, null) { Reading = reading };

	/// <summary>Around any point, also where nobody is. It takes a few thousandths of a millisecond for each thousand tiles, so ask <see cref="Ecology.At"/>, which remembers the answer.</summary>
	internal static Spot At(Point middle, Reading reading)
	{
		if (counted.Length < TileLoader.TileCount)
			counted = new int[TileLoader.TileCount];
		Array.Clear(counted);
		Array.Clear(countedLiquids);
		int left = Math.Clamp(middle.X - Width / 2, 0, Main.maxTilesX), right = Math.Clamp(middle.X + Width / 2, 0, Main.maxTilesX);
		int top = Math.Clamp(middle.Y - Height / 2, 0, Main.maxTilesY), bottom = Math.Clamp(middle.Y + Height / 2, 0, Main.maxTilesY);
		for (int x = left; x < right; x += Step)
		{
			for (int y = top + x % Step; y < bottom; y += Step)
			{
				Tile tile = Main.tile[x, y];
				if (tile.HasTile)
					counted[tile.TileType] += Step * Step;
				else if (tile.LiquidAmount > 0)
					countedLiquids[tile.LiquidType & 3] += Step * Step;
			}
		}
		return new Spot(middle, null, counted, countedLiquids) { Reading = reading };
	}

	/// <summary>How many tiles of this type are around.</summary>
	public int Count(int type) => tiles == null ? Main.SceneMetrics.GetTileCount((ushort)type) : tiles[type];

	/// <param name="type">Such as <see cref="LiquidID.Water"/>.</param>
	public int CountLiquid(int type) => liquids == null ? Main.SceneMetrics.GetLiquidCount((short)type) : liquids[type];

	/// <summary>The wall behind this point.</summary>
	public int Wall => WorldGen.InWorld(Tile.X, Tile.Y) ? Main.tile[Tile.X, Tile.Y].WallType : WallID.None;
}
