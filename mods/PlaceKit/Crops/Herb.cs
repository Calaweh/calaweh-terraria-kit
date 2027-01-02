using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Crops;

/// <summary>An herb in a planter box: it ripens from a sprout to a full plant and then blooms.</summary>
public abstract class Herb : Crop
{
	public abstract int Style { get; }
	protected abstract int Item { get; }

	public override int Seed => Garden.SeedOf(Style);
	public override Growing Growth => ModContent.GetInstance<Ripening>();

	/// <summary>The gardeners have their own order for it, <see cref="Tend"/>.</summary>
	public override bool IsTended => false;

	/// <summary>One in each planter box. The people set up no boxes for it, so the boxes are the limit of the place.</summary>
	public override int MostInPatch => 1;

	/// <param name="at">The planter box.</param>
	public override bool CanPlantAt(Place place, Point at) => Main.tile[at.X, at.Y] is { HasTile: true, TileType: TileID.PlanterBox } && Garden.SeedFor(at) == Seed && !Main.tile[at.X, at.Y - 1].HasTile;

	public override bool IsYoung(Place place, Point at) => IsHerb(Main.tile[at.X, at.Y - 1]) && !IsGrown(place, at);
	public override bool IsGrown(Place place, Point at) => IsHerb(Main.tile[at.X, at.Y - 1]) && Garden.IsRipe(PlantAt(at));
	public override int Produce(Place place, Point at) => Item;

	public override int NextStage(Place place, Point at) => Main.tile[at.X, at.Y - 1] is var tile && !IsHerb(tile) ? 0 : tile.TileType switch { TileID.ImmatureHerbs => TileID.MatureHerbs, TileID.MatureHerbs => TileID.BloomingHerbs, _ => 0 };

	internal static bool IsHerb(Tile tile) => tile.HasTile && tile.TileType is TileID.ImmatureHerbs or TileID.MatureHerbs or TileID.BloomingHerbs;

	public static Herb OfStyle(int style) => All<Crop>().OfType<Herb>().FirstOrDefault(herb => herb.Style == style);
}

public sealed class Daybloom : Herb
{
	public override int Style => 0;
	protected override int Item => ItemID.Daybloom;
}

public sealed class Moonglow : Herb
{
	public override int Style => 1;
	protected override int Item => ItemID.Moonglow;
}

public sealed class Blinkroot : Herb
{
	public override int Style => 2;
	protected override int Item => ItemID.Blinkroot;
}

public sealed class Deathweed : Herb
{
	public override int Style => 3;
	protected override int Item => ItemID.Deathweed;
}

public sealed class Waterleaf : Herb
{
	public override int Style => 4;
	protected override int Item => ItemID.Waterleaf;
}

public sealed class Fireblossom : Herb
{
	public override int Style => 5;
	protected override int Item => ItemID.Fireblossom;
}

public sealed class Shiverthorn : Herb
{
	public override int Style => 6;
	protected override int Item => ItemID.Shiverthorn;
}
