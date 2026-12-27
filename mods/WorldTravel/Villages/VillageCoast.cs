using System.Collections.Generic;
using Terraria.WorldBuilding;
using WorldTravel.Worlds;

namespace WorldTravel.Villages;

/// <summary>A coast with five villages, from the harbour to the snowy mountains.</summary>
public class VillageCoast : CustomWorld
{
	public override int Width => 2400;
	public override int Height => 500;
	public override bool ShouldSave => true;
	public override List<GenPass> Tasks => CoastBuilder.Tasks();
}
