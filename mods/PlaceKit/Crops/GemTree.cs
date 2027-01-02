using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Crops;

/// <summary>A tree of gems: on natural stone below the surface, with room above it. It grows and falls by the rules of the game.</summary>
public abstract class GemTree : Crop
{
	private const int Room = 11; // Tiles above the ground. The game wants no less.

	/// <summary>Of the sapling, in the order of the game.</summary>
	public abstract int Style { get; }
	public abstract int Trunk { get; }
	public abstract int Gem { get; }

	public override Growing Growth => ModContent.GetInstance<TreeGrowing>();
	public override bool IsFelled => true;
	public override int Produce(Place place, Point at) => Gem;

	public override int Enough => 40;

	public override int MostInPatch => 1;
	public override int MostInPlace => 6;
	public override bool SharesLimit(Crop other) => other is GemTree;
	public override int CrowdedWithin => 4;
	public override int Crowded => 1;

	/// <summary>First the miners, who are below the ground anyway.</summary>
	public override float Suits(Persona who) => who.Job.Ores.Length > 0 ? Habit.Hour > who.Job.Begins && Habit.Hour < who.Job.Ends ? 2 : 0 : who.Job.Fells || who.Job.Gardens ? 1 : 0;

	public static bool IsTrunk(int tile) => tile is >= TileID.TreeTopaz and <= TileID.TreeAmber;

	public override bool CanPlantAt(Place place, Point at)
	{
		Tile ground = Main.tile[at.X, at.Y];
		if (at.Y <= Main.worldSurface || !ground.HasUnactuatedTile || Main.tile[at.X, at.Y - 1].HasTile || !IsGround(at.X, at.Y) || ground.IsHalfBlock || ground.Slope != 0)
			return false;
		if (!IsGround(at.X - 1, at.Y) && !IsGround(at.X + 1, at.Y) || !WorldGen.GemTreeWallTest(Main.tile[at.X, at.Y - 1].WallType))
			return false;
		for (int x = at.X - 1; x <= at.X + 1; x++)
		{
			if (Main.tile[x, at.Y - 1].LiquidAmount > 0)
				return false;
		}
		return WorldGen.EmptyTileCheck(at.X - 2, at.X + 2, at.Y - Room, at.Y - 1, TileID.GemSaplings);

		bool IsGround(int x, int y) => Main.tile[x, y].HasTile && WorldGen.GemTreeGroundTest(Main.tile[x, y].TileType) && Ground.MayDig(place, x, y);
	}

	public override void Plant(Place place, Point at)
	{
		int column = (Style * 3 + Main.rand.Next(3)) * 18; // Three pictures of each.
		for (int part = 0; part < 2; part++)
		{
			Tile tile = Main.tile[at.X, at.Y - 2 + part];
			tile.ResetToType(TileID.GemSaplings);
			(tile.TileFrameX, tile.TileFrameY) = ((short)column, (short)(part * 18));
		}
		Worker.Tell(new Point(at.X, at.Y - 2), 1, 2);
	}

	public override bool IsYoung(Place place, Point at) => Main.tile[at.X, at.Y - 1] is { HasTile: true, TileType: TileID.GemSaplings } tile && tile.TileFrameX / 54 == Style;
	public override bool IsGrown(Place place, Point at) => Main.tile[at.X, at.Y - 1] is { HasTile: true } tile && tile.TileType == Trunk;
	public override bool Occupies(Place place, Point tile) => Main.tile[tile.X, tile.Y] is { HasTile: true } here && (IsTrunk(here.TileType) || here.TileType == TileID.GemSaplings);
}

public sealed class TopazTree : GemTree
{
	public override int Style => 0;
	public override int Seed => ItemID.GemTreeTopazSeed;
	public override int Trunk => TileID.TreeTopaz;
	public override int Gem => ItemID.Topaz;
}

public sealed class AmethystTree : GemTree
{
	public override int Style => 1;
	public override int Seed => ItemID.GemTreeAmethystSeed;
	public override int Trunk => TileID.TreeAmethyst;
	public override int Gem => ItemID.Amethyst;
}

public sealed class SapphireTree : GemTree
{
	public override int Style => 2;
	public override int Seed => ItemID.GemTreeSapphireSeed;
	public override int Trunk => TileID.TreeSapphire;
	public override int Gem => ItemID.Sapphire;
}

public sealed class EmeraldTree : GemTree
{
	public override int Style => 3;
	public override int Seed => ItemID.GemTreeEmeraldSeed;
	public override int Trunk => TileID.TreeEmerald;
	public override int Gem => ItemID.Emerald;
}

public sealed class RubyTree : GemTree
{
	public override int Style => 4;
	public override int Seed => ItemID.GemTreeRubySeed;
	public override int Trunk => TileID.TreeRuby;
	public override int Gem => ItemID.Ruby;
}

public sealed class DiamondTree : GemTree
{
	public override int Style => 5;
	public override int Seed => ItemID.GemTreeDiamondSeed;
	public override int Trunk => TileID.TreeDiamond;
	public override int Gem => ItemID.Diamond;
}

public sealed class AmberTree : GemTree
{
	public override int Style => 6;
	public override int Seed => ItemID.GemTreeAmberSeed;
	public override int Trunk => TileID.TreeAmber;
	public override int Gem => ItemID.Amber;
}
