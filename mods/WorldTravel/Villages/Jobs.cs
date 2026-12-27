using PlaceKit.People;
using Terraria.ID;

namespace WorldTravel.Villages;

/// <summary>The work people do in the villages. Only what differs from <see cref="Job"/> is written here.</summary>
public class Fisher : Job
{
	public override string Spot => "dock";
	public override int[] Hats => new int[] { ItemID.RainHat };
	public override int Tool => ItemID.WoodFishingPole;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.CopperBroadsword };
}

public class NetMaker : Job
{
	public override string Spot => "nets";
	public override int[] Hats => new int[] { ItemID.Beanie };
	public override int Tool => ItemID.Silk;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.CopperBroadsword };
}

public class BoatBuilder : Job
{
	public override string Spot => "shipyard";
	public override int[] Hats => new int[] { ItemID.SailorHat, ItemID.BuccaneerBandana };
	public override int Tool => ItemID.WoodenHammer;
	public override int[] Weapons => new int[] { ItemID.WoodenHammer };
}

public class Farmer : Job
{
	public override string Spot => "field";
	public override int[] Hats => new int[] { ItemID.SummerHat, ItemID.FlowerBoyHat };
	public override int Tool => ItemID.Sickle;
	public override int[] Weapons => new int[] { ItemID.Sickle };
}

public class Miller : Job
{
	public override string Spot => "mill";
	public override int[] Hats => new int[] { ItemID.SnowHat, ItemID.GolfHat };
	public override int Tool => ItemID.Bowl;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
}

public class Beekeeper : Job
{
	public override string Spot => "hives";
	public override int[] Hats => new int[] { ItemID.BeeHat };
	public override int Tool => ItemID.BugNet;
	public override int[] Weapons => new int[] { ItemID.WoodenBow };
}

public class Miner : Job
{
	public override string Spot => "mine";
	public override int[] Hats => new int[] { ItemID.MiningHelmet };
	public override int Tool => ItemID.CopperPickaxe;
	public override int[] Weapons => new int[] { ItemID.IronPickaxe };
}

public class Smith : Job
{
	public override string Spot => "forge";
	public override int[] Hats => new int[] { ItemID.Goggles };
	public override int Tool => ItemID.IronHammer;
	public override int[] Weapons => new int[] { ItemID.IronHammer };
}

public class Shepherd : Job
{
	public override string Spot => "pasture";
	public override int[] Hats => new int[] { ItemID.CowboyHat };
	public override int Tool => ItemID.DogWhistle;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenBow };
}

public class Woodcutter : Job
{
	public override string Spot => "woods";
	public override int[] Hats => new int[] { ItemID.ParkaHood };
	public override int Tool => ItemID.IronAxe;
	public override int[] Weapons => new int[] { ItemID.IronAxe };
}

public class Herbalist : Job
{
	public override string Spot => "garden";
	public override int[] Hats => new int[] { ItemID.MushroomHat };
	public override int Tool => ItemID.StaffofRegrowth;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
}

public class Hunter : Job
{
	public override string Spot => "hunt";
	public override int[] Hats => new int[] { ItemID.GreenCap };
	public override int Tool => ItemID.WoodenBow;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.IronBow };
}

public class Baker : Job
{
	public override string Spot => "oven";
	public override float Begins => 5;
	public override float Ends => 13;
	public override int[] Hats => new int[] { ItemID.ChefHat };
	public override int Tool => ItemID.Bowl;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
}

public class Weaver : Job
{
	public override string Spot => "loom";
	public override int[] Hats => new int[] { ItemID.Fez };
	public override int Tool => ItemID.BlackThread;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
}

public class Guard : Job
{
	public override string Spot => "gate";
	public override float Begins => 7;
	public override float Ends => 19;
	public override bool Fights => true;
	public override int[] Hats => new int[] { ItemID.CopperHelmet, ItemID.IronHelmet };
	public override int Top => ItemID.IronChainmail;
	public override int Bottom => ItemID.IronGreaves;
	public override int Tool => ItemID.IronBroadsword;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.IronBroadsword, ItemID.IronBow };
}

public class Scholar : Job
{
	public override string Spot => "books";
	public override int[] Hats => new int[] { ItemID.WizardsHat, ItemID.TopHat };
	public override int Tool => ItemID.Book;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenBow };
}
