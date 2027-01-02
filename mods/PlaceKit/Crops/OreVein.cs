using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Crops;

/// <summary>Ore that spreads through a lode of stone, like chlorophyte, until the lode is full.</summary>
public sealed class OreVein : Crop
{
	public override bool IsSeed(int item) => item > 0 && ContentSamples.ItemsByType.TryGetValue(item, out Item sample) && sample.createTile >= 0 && TileID.Sets.Ore[sample.createTile];

	/// <summary>Lodes are chosen by the place, and the first ore goes in by the miners' own work.</summary>
	public override bool CanPlantAt(Place place, Point ground) => false;

	public override Growing Growth => ModContent.GetInstance<Spreading>();

	public override Point PlantAt(Point at) => at;

	/// <summary>The miners have their own order for it, <see cref="TendLodes"/>.</summary>
	public override bool IsTended => false;

	public override int MostInPatch => Lode.Most;
	public override int MostInPlace => Lodes.MostLodes;
	public override int CrowdedWithin => Lodes.CrowdedWithin;
	public override int Crowded => Lodes.Crowded;

	public override bool IsGrown(Place place, Point at) => place.Get<Lodes>().At(at) is var here && here != null && here.Value.Lode.IsOre(here.Value.Cell);
	public override bool IsRipe(Place place, Point at) => place.Get<Lodes>().At(at) is var here && here != null && here.Value.Lode.Grown >= Lode.Ripe;
	public override int Produce(Place place, Point at) => place.Get<Lodes>().At(at) is var here && here != null ? here.Value.Lode.Ore : 0;

	public override bool PatchIsFull(Place place, Point at) => place.Get<Lodes>().At(at) is var here && here != null && here.Value.Lode.Grown >= Lode.Most;

	public override bool CanSpreadTo(Place place, Point from, Point to)
	{
		if (place.Get<Lodes>().At(from) is not { } here)
			return false;
		int cell = here.Lode.CellOf(to);
		return cell >= 0 && here.Lode.IsStone(cell);
	}

	public override void Joined(Place place, Point from, Point to)
	{
		if (place.Get<Lodes>().At(to) is { } there)
			there.Lode.SetFilled(there.Cell, true);
	}

	public override bool TooCrowded(Place place, Point at) => Lodes.IsCrowded(at);
}
