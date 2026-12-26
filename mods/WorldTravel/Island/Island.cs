using System.Collections.Generic;
using Terraria.WorldBuilding;
using WorldTravel.Worlds;

namespace WorldTravel.Island;

/// <summary>A tropical island in the middle of a small sea.</summary>
public class Island : CustomWorld
{
	public override int Width => 1200;
	public override int Height => 600;
	public override bool ShouldSave => true;
	public override List<GenPass> Tasks => IslandBuilder.Tasks();
}
