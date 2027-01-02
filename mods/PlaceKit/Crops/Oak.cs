using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Crops;

/// <summary>An ordinary tree: an acorn on grass, snow or sand, growing into a tree of wood.</summary>
public sealed class Oak : Crop
{
	public override int Seed => ItemID.Acorn;
	public override Growing Growth => ModContent.GetInstance<TreeGrowing>();

	/// <summary>The gardeners have their own order for it, <see cref="Tend"/>.</summary>
	public override bool IsTended => false;
	public override bool IsFelled => true;

	public override int MostInPatch => 1;
	public override int MostInPlace => Garden.MostTrees;
	public override int CrowdedWithin => Garden.TreeRoom;
	public override int Crowded => 1;

	public override bool CanPlantAt(Place place, Point ground)
	{
		if (Garden.IsTree(ground) || IsYoung(place, ground) || !Main.tile[ground.X, ground.Y].HasUnactuatedTile || !TileID.Sets.Grass[Main.tile[ground.X, ground.Y].TileType] && !TileID.Sets.Snow[Main.tile[ground.X, ground.Y].TileType] && !TileID.Sets.Conversion.Sand[Main.tile[ground.X, ground.Y].TileType])
			return false;
		for (int y = ground.Y - 2; y < ground.Y; y++)
		{
			if (Main.tile[ground.X, y] is { HasTile: true } tile && (!Main.tileCut[tile.TileType] || place.Get<Ground>().IsFromPlayer(ground.X, y)))
				return false;
		}
		return true;
	}

	public override bool IsYoung(Place place, Point ground) => Main.tile[ground.X, ground.Y - 1] is { HasTile: true } tile && TileID.Sets.CommonSapling[tile.TileType];
	public override bool IsGrown(Place place, Point at) => Garden.IsTree(at);
	public override int Produce(Place place, Point at) => ItemID.Wood;
}
