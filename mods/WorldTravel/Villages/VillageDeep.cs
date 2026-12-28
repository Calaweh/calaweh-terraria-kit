using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.WorldBuilding;
using WorldTravel.Worlds;

namespace WorldTravel.Villages;

/// <summary>An experiment: one town that is a single building, from its roofs through cellars and a street in a cave down to a mine in natural caves.</summary>
public class VillageDeep : CustomWorld
{
	public override int Width => 1400;
	public override int Height => 680;
	public override bool ShouldSave => true;
	public override List<GenPass> Tasks => DeepBuilder.Tasks();
}

/// <summary>Sends the miners of the deep town to the veins around their galleries as long as the storehouse has room for more ore.</summary>
/// <summary>The guards of the town shoot from the wall, so each of them has a good bow.</summary>
public class DeepGuards : GlobalPlace
{
	private const int Every = 20, Bow = Terraria.ID.ItemID.PlatinumBow; // Seconds.

	private int time;

	public override void UpdateSecond(Place place)
	{
		if (!place.Is("deep") || time++ % Every != 0)
			return;
		foreach (Persona guard in place.Get<Population>().All)
		{
			if (guard.Job is Guard && guard.Bag.Best(item => item.type == Bow ? 1 : 0) == null)
				guard.Bag.Add(Bow);
		}
	}
}

public class DeepMine : GlobalPlace
{
	private const int Every = 30, Enough = 400; // Seconds; pieces of ore.

	private int time;

	public override void UpdateSecond(Place place)
	{
		if (!place.Is("deep") || ++time % Every != 5 || place.State.IsDangerous || place.Get<Board>().All.Any(order => order is Quarry))
			return;
		int ore = place.Get<Storehouse>().Items.Where(item => item.createTile >= 0 && Terraria.ID.TileID.Sets.Ore[item.createTile]).Sum(item => item.stack);
		if (ore < Enough)
			place.Get<Board>().Post(new Quarry { Area = place.Area });
	}
}
