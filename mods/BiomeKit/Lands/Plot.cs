using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;
using BiomeKit.Biomes;

namespace BiomeKit.Lands;

/// <summary>An area in which a biome is being made. Everything that is changed through it leaves buildings, chests and treasures alone, also in an old world.</summary>
public sealed class Plot
{
	internal Plot(Biome biome, Rectangle area, UnifiedRandom random) => (Biome, Area, Random) = (biome, area, random);

	public Biome Biome { get; }

	/// <summary>In tiles.</summary>
	public Rectangle Area { get; }

	public UnifiedRandom Random { get; }

	/// <summary>Tiles that had to stay as they were.</summary>
	public int Refused { get; private set; }

	/// <summary>Whether this tile may be changed.</summary>
	public bool May(int x, int y)
	{
		bool may = Area.Contains(x, y) && WorldGen.InWorld(x, y, 10) && Grounds.IsLand(x, y);
		if (!may)
			Refused++;
		return may;
	}

	/// <summary>Puts a block there, in place of whatever was there.</summary>
	public bool Place(int x, int y, int type)
	{
		if (!May(x, y))
			return false;
		Main.tile[x, y].ResetToType((ushort)type);
		return true;
	}

	/// <summary>Takes the block away. With a liquid the hole is full of it.</summary>
	/// <param name="liquid">Such as <see cref="LiquidID.Water"/>, or -1 for air.</param>
	public bool Dig(int x, int y, int liquid = -1)
	{
		if (!May(x, y))
			return false;
		Tile tile = Main.tile[x, y];
		tile.HasTile = false;
		tile.LiquidAmount = liquid >= 0 ? byte.MaxValue : (byte)0;
		if (liquid >= 0)
			tile.LiquidType = liquid;
		return true;
	}

	public bool Wall(int x, int y, int type)
	{
		if (!May(x, y))
			return false;
		Main.tile[x, y].WallType = (ushort)type;
		return true;
	}

	/// <summary>Turns this tile as the <see cref="Spread"/> of the biome would do, and lets it go on from there. It can fade later.</summary>
	public bool Sow(int x, int y) => Area.Contains(x, y) && Growths.Of(Biome)?.Take(x, y) == true;

	/// <summary>The game still has to choose the right pictures, and the players have to be told.</summary>
	internal void Finish()
	{
		if (WorldGen.gen)
			return;
		WorldGen.RangeFrame(Area.Left, Area.Top, Area.Right, Area.Bottom);
		if (Main.netMode != NetmodeID.Server)
			return;
		const int Part = 50;
		for (int x = Area.Left; x < Area.Right; x += Part)
		{
			for (int y = Area.Top; y < Area.Bottom; y += Part)
				NetMessage.SendTileSquare(-1, x, y, System.Math.Min(Part, Area.Right - x), System.Math.Min(Part, Area.Bottom - y));
		}
	}
}
