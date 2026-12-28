using System.Collections.Generic;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using WorldTravel.Worlds;

namespace WorldTravel.Lands;

/// <summary>Several natural worlds in a row with seas between them, and villages and towns in all kinds of land.</summary>
public class WideLands : CustomWorld
{
	public const int PartWidth = 4200;

	/// <summary>More than the game has room for needs BigWorld.</summary>
	public static int Parts => ModLoader.HasMod("BigWorld") ? 3 : 2;

	public override int Width => PartWidth * Parts;
	public override int Height => 1200;
	public override bool ShouldSave => true;
	public override bool HasSpace => true;
	public override bool HasUnderworld => true;
	public override List<GenPass> Tasks => LandBuilder.Tasks();
}
