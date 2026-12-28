using System.Collections.Generic;
using System.Linq;
using PlaceKit.People;
using Terraria.ID;
using Terraria.ModLoader;
using WorldKit.Lands;
using WorldTravel.Villages;

namespace WorldTravel.Lands;

/// <summary>A kind of land with the villages that belong to it: what they are made of, who lives there and what they need for it. A new one is one more class.</summary>
public abstract class LandVillage : Land
{
	public new static IEnumerable<LandVillage> All => Land.All.OfType<LandVillage>();

	/// <summary>The word by which a place shows its land, for example "snow".</summary>
	public virtual string Tag => Name.ToLowerInvariant();

	public abstract Style Style { get; }

	/// <summary>Who moves in first. When there are more beds, it starts again from the beginning.</summary>
	public abstract Job[] Jobs { get; }

	/// <summary>The work for which this land is good. Whoever does it brings home more.</summary>
	public abstract Job[] Focus { get; }

	/// <summary>Purposes of the templates that only this land needs, where its people work.</summary>
	public abstract string[] Works { get; }

	/// <summary>How many names there are in the language files.</summary>
	public int Names => 6;

	protected static Job Of<T>() where T : Job => ModContent.GetInstance<T>();
}

public class Coast : LandVillage
{
	private const int Beach = 110; // Columns behind the sea.

	public override float Score(Patch patch) => patch.ToSea < Beach && patch.PartOf(TileID.Sand) > 0.2f && patch.Wet < 0.3f ? 0.9f : 0;
	public override Style Style => Style.Fishing;
	public override Job[] Jobs => new[] { Of<Fisher>(), Of<Guard>(), Of<NetMaker>(), Of<BoatBuilder>(), Of<Fisher>() };
	public override Job[] Focus => new[] { Of<Fisher>(), Of<BoatBuilder>() };
	public override string[] Works => new[] { "nets", "shipyard", "dock" };
}

public class Snow : LandVillage
{
	public override float Score(Patch patch) => patch.PartOf(TileID.SnowBlock, TileID.IceBlock);
	public override Style Style => Style.Snowy;
	public override Job[] Jobs => new[] { Of<Hunter>(), Of<Guard>(), Of<Shepherd>(), Of<Smith>(), Of<Hunter>() };
	public override Job[] Focus => new[] { Of<Hunter>() };
	public override string[] Works => new[] { "hunt", "pasture", "forge" };
}

public class Jungle : LandVillage
{
	public override float Score(Patch patch) => patch.PartOf(TileID.Mud, TileID.JungleGrass);
	public override Style Style => Style.Jungle;
	public override Job[] Jobs => new[] { Of<Herbalist>(), Of<Guard>(), Of<Beekeeper>(), Of<Woodcutter>(), Of<Herbalist>() };
	public override Job[] Focus => new[] { Of<Herbalist>(), Of<Beekeeper>() };
	public override string[] Works => new[] { "garden", "hives", "woods" };
}

public class Desert : LandVillage
{
	public override float Score(Patch patch) => patch.ToSea > 200 ? patch.PartOf(TileID.Sand, TileID.HardenedSand, TileID.Sandstone) : 0;
	public override Style Style => Style.Desert;
	public override Job[] Jobs => new[] { Of<Weaver>(), Of<Guard>(), Of<Scholar>(), Of<Shepherd>(), Of<Weaver>() };
	public override Job[] Focus => new[] { Of<Weaver>(), Of<Scholar>() };
	public override string[] Works => new[] { "loom", "books", "pasture" };
}

/// <summary>Steep ground with grass.</summary>
public class Mountain : LandVillage
{
	private const int Steep = 22; // Rows between the highest and the lowest ground.

	public override float Score(Patch patch) => patch.Rise >= Steep ? patch.PartOf(TileID.Dirt, TileID.Grass, TileID.Stone) * 0.9f : 0;
	public override Style Style => Style.Mountain;
	public override Job[] Jobs => new[] { Of<Miner>(), Of<Guard>(), Of<Smith>(), Of<Guard>(), Of<Shepherd>() };
	public override Job[] Focus => new[] { Of<Smith>(), Of<Shepherd>() };
	public override string[] Works => new[] { "mine", "forge", "pasture" };
}

public class Plain : LandVillage
{
	public override float Score(Patch patch) => patch.IsUnderground ? 0 : patch.PartOf(TileID.Dirt, TileID.Grass, TileID.ClayBlock) * 0.8f;
	public override Style Style => Style.Farming;
	public override Job[] Jobs => new[] { Of<Farmer>(), Of<Guard>(), Of<Miller>(), Of<Baker>(), Of<Farmer>() };
	public override Job[] Focus => new[] { Of<Farmer>(), Of<Baker>() };
	public override string[] Works => new[] { "field", "mill", "oven", "field" };
}

/// <summary>Any large hole in the stone.</summary>
public class Cave : LandVillage
{
	public override float Score(Patch patch) => patch.IsUnderground ? patch.PartOf(TileID.Stone, TileID.Dirt, TileID.ClayBlock, TileID.Silt) : 0;
	public override Style Style => Style.Cave;
	public override Job[] Jobs => new[] { Of<Miner>(), Of<Guard>(), Of<Smith>(), Of<Miner>(), Of<Smith>() };
	public override Job[] Focus => new[] { Of<Smith>() };
	public override string[] Works => new[] { "mine", "forge" };
}
