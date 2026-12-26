using System.Collections.Generic;
using SubworldLibrary;
using Terraria.WorldBuilding;

namespace WorldTravel.Island;

/// <summary>A tropical island in the middle of a small sea.</summary>
public class Island : Subworld
{
	public override int Width => 1200;
	public override int Height => 600;
	public override bool ShouldSave => true;
	public override bool NormalUpdates => true; // Water flows, and day and night pass.
	public override List<GenPass> Tasks => IslandBuilder.Tasks();
}
