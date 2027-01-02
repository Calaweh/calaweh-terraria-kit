using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.Places;
using Terraria;
using Terraria.Localization;

namespace PlaceKit.Crops;

/// <summary>How a crop grows. A new way of growing is one more class. Only where the world is calculated.</summary>
public abstract class Growing : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>Lets the crop at this point grow by one step, with this chance. True when something has changed.</summary>
	public abstract bool Grow(Place place, Crop crop, Point at, float chance);

	public override void SetStaticDefaults() => _ = DisplayName;
}

/// <summary>Spreading: a tile beside it becomes the same, until the patch is full. Called for each tile of the patch.</summary>
public class Spreading : Growing
{
	public override bool Grow(Place place, Crop crop, Point at, float chance)
	{
		if (Main.rand.NextFloat() >= chance || crop.PatchIsFull(place, at))
			return false;
		var to = new Point(at.X + Main.rand.Next(-1, 2), at.Y + Main.rand.Next(-1, 2));
		if (!WorldGen.InWorld(to.X, to.Y, 10) || !crop.CanSpreadTo(place, at, to) || crop.TooCrowded(place, to))
			return false;
		Main.tile[to.X, to.Y].ResetToType(Main.tile[at.X, at.Y].TileType);
		WorldGen.SquareTileFrame(to.X, to.Y);
		crop.Joined(place, at, to);
		Worker.Tell(to);
		return true;
	}
}

/// <summary>Growing into a tree: a sapling becomes a whole tree at once, by the rules of the game.</summary>
public class TreeGrowing : Growing
{
	public override bool Grow(Place place, Crop crop, Point at, float chance)
	{
		if (!crop.IsYoung(place, at) || Main.rand.NextFloat() >= chance)
			return false;
		Point plant = crop.PlantAt(at);
		if (!WorldGen.AttemptToGrowTreeFromSapling(plant.X, plant.Y, crop.Underground(place, at)))
			return false;
		Worker.Tell(new Point(at.X - 2, at.Y - 22), 5, 24);
		return true;
	}
}

/// <summary>Ripening: the plant stays where it is and changes into its next stage.</summary>
public class Ripening : Growing
{
	public override bool Grow(Place place, Crop crop, Point at, float chance)
	{
		int next = crop.NextStage(place, at);
		if (next <= 0 || Main.rand.NextFloat() >= chance)
			return false;
		Point plant = crop.PlantAt(at);
		Main.tile[plant.X, plant.Y].TileType = (ushort)next;
		Worker.Tell(plant);
		return true;
	}
}
