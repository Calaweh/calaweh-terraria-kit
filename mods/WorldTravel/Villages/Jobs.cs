using PlaceKit.Life;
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
	public override Product[] Products => new Product[] { new(ItemID.Bass, 120, 2) { Source = typeof(Sea) }, new(ItemID.CookedFish, 60, 2, (ItemID.Bass, 2)) };
}

public class NetMaker : Job
{
	public override string Spot => "nets";
	public override int[] Hats => new int[] { ItemID.Beanie };
	public override int Tool => ItemID.Silk;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.CopperBroadsword };
	public override Product[] Products => new Product[] { new(ItemID.Rope, 30, 5) { Source = typeof(Reeds) }, new(ItemID.Cobweb, 60, 7) { Source = typeof(Wilds) } };
}

public class BoatBuilder : Job
{
	public override string Spot => "shipyard";
	public override int[] Hats => new int[] { ItemID.SailorHat, ItemID.BuccaneerBandana };
	public override int Tool => ItemID.WoodenHammer;
	public override int[] Weapons => new int[] { ItemID.WoodenHammer };
	public override bool Builds => true;
	public override int[] Gear => new int[] { ItemID.IronAxe };
	public override Product[] Products => new Product[] { new(ItemID.PalmWood, 40, 5) { Source = typeof(Driftwood) }, new(ItemID.PalmWoodPlatform, 30, 8, (ItemID.PalmWood, 4)) };
}

public class Farmer : Job
{
	public override string Spot => "field";
	public override int[] Hats => new int[] { ItemID.SummerHat, ItemID.FlowerBoyHat };
	public override int Tool => ItemID.Sickle;
	public override int[] Weapons => new int[] { ItemID.Sickle };
	public override Product[] Products => new Product[] { new(ItemID.Hay, 40, 20) { Most = 400, Source = typeof(Fields) }, new(ItemID.Apple, 120, 2) { Source = typeof(Fields) }, new(ItemID.Pumpkin, 60, 8) { Source = typeof(Fields) } };
}

public class Miller : Job
{
	public override string Spot => "mill";
	public override int[] Hats => new int[] { ItemID.SnowHat, ItemID.GolfHat };
	public override int Tool => ItemID.Bowl;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
	public override bool Builds => true;
	public override int[] Gear => new int[] { ItemID.WoodenHammer, ItemID.CopperAxe };
	public override Product[] Products => new Product[] { new(ItemID.SugarCookie, 90, 2, (ItemID.Hay, 6)), new(ItemID.PumpkinPie, 150, 1, (ItemID.Pumpkin, 10)) { Most = 20 } };
}

public class Beekeeper : Job
{
	public override string Spot => "hives";
	public override int[] Hats => new int[] { ItemID.BeeHat };
	public override int Tool => ItemID.BugNet;
	public override int[] Weapons => new int[] { ItemID.WoodenBow };
	public override Product[] Products => new Product[] { new(ItemID.BottledHoney, 120, 2) { Most = 30, Source = typeof(Hives) }, new(ItemID.BeeWax, 300, 1) { Most = 20, Source = typeof(Hives) } };
}

public class Miner : Job
{
	public override string Spot => "mine";
	public override int[] Hats => new int[] { ItemID.MiningHelmet };
	public override int Tool => ItemID.CopperPickaxe;
	public override int[] Weapons => new int[] { ItemID.IronPickaxe };
	public override int Pickaxe => ItemID.IronPickaxe;
	public override bool Builds => true;
	public override int[] Gear => new int[] { ItemID.IronHammer };
	public override int[] Ores => new int[] { ItemID.IronOre, ItemID.CopperOre };
}

public class Smith : Job
{
	public override string Spot => "forge";
	public override int[] Hats => new int[] { ItemID.Goggles };
	public override int Tool => ItemID.IronHammer;
	public override int[] Weapons => new int[] { ItemID.IronHammer };
	public override Product[] Products => new Product[] { new(ItemID.IronBar, 90, 1, (ItemID.IronOre, 3)), new(ItemID.CopperBar, 90, 1, (ItemID.CopperOre, 3)) };
}

public class Shepherd : Job
{
	public override string Spot => "pasture";
	public override int[] Hats => new int[] { ItemID.CowboyHat };
	public override int Tool => ItemID.DogWhistle;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenBow };
	public override Product[] Products => new Product[] { new(ItemID.MilkCarton, 120, 2) { Most = 30, Source = typeof(Herds) }, new(ItemID.Leather, 300, 1) { Most = 30, Source = typeof(Herds) } };
}

public class Woodcutter : Job
{
	public override string Spot => "woods";
	public override int[] Hats => new int[] { ItemID.ParkaHood };
	public override int Tool => ItemID.IronAxe;
	public override int[] Weapons => new int[] { ItemID.IronAxe };
	public override bool Builds => true;
	public override bool Gardens => true;
	public override bool Fells => true;
	public override int[] Gear => new int[] { ItemID.WoodenHammer };
	public override Product[] Products => new Product[] { new(ItemID.Acorn, 120, 1) { Most = 20, Source = typeof(Woods) } };
}

public class Herbalist : Job
{
	public override string Spot => "garden";
	public override int[] Hats => new int[] { ItemID.MushroomHat };
	public override int Tool => ItemID.StaffofRegrowth;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
	public override bool Gardens => true;
	public override Product[] Products => new Product[] { new(ItemID.Mushroom, 90, 2) { Most = 30, Source = typeof(Wilds) }, new(ItemID.LesserHealingPotion, 150, 1, (ItemID.Mushroom, 1), (ItemID.Daybloom, 1)) { Most = 20 } };
}

public class Hunter : Job
{
	public override string Spot => "hunt";
	public override int[] Hats => new int[] { ItemID.GreenCap };
	public override int Tool => ItemID.WoodenBow;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.IronBow };
	public override Product[] Products => new Product[] { new(ItemID.RoastedBird, 150, 1) { Most = 30, Source = typeof(Wilds) }, new(ItemID.Leather, 240, 1) { Most = 30, Source = typeof(Wilds) } };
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
	public override Product[] Products => new Product[] { new(ItemID.ApplePie, 150, 2, (ItemID.Apple, 2)) { Most = 30 }, new(ItemID.SugarCookie, 90, 2, (ItemID.Hay, 6)) };
}

/// <summary>Cooks from what the farmers and the herbalist bring.</summary>
public class Cook : Job
{
	public override string Spot => "kitchen";
	public override float Begins => 6;
	public override float Ends => 19;
	public override int[] Hats => new int[] { ItemID.ChefHat };
	public override int Tool => ItemID.Bowl;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
	public override Product[] Products => new Product[]
	{
		new(ItemID.BowlofSoup, 60, 4, (ItemID.Pumpkin, 4), (ItemID.Mushroom, 1)) { Most = 40 },
		new(ItemID.PumpkinPie, 60, 2, (ItemID.Pumpkin, 8)) { Most = 40 },
		new(ItemID.FruitSalad, 60, 2, (ItemID.Apple, 3)) { Most = 20 },
	};
}

public class TaxCollector : Job
{
	public override string Spot => "taxes";
	public override int[] Hats => new int[] { ItemID.TopHat };
	public override int Tool => ItemID.Book;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
	public override bool Collects => true;
}

public class Mayor : Job
{
	public override string Spot => "hall";
	public override int[] Hats => new int[] { ItemID.GoldCrown };
	public override int Tool => ItemID.Book;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
	public override bool Governs => true;
}

public class Weaver : Job
{
	public override string Spot => "loom";
	public override int[] Hats => new int[] { ItemID.Fez };
	public override int Tool => ItemID.BlackThread;
	public override bool Swings => false;
	public override int[] Weapons => new int[] { ItemID.WoodenSword };
	public override bool Builds => true;
	public override int[] Gear => new int[] { ItemID.WoodenHammer, ItemID.CopperAxe };
	public override Product[] Products => new Product[] { new(ItemID.Silk, 120, 1, (ItemID.Cobweb, 7)) };
}

public class Guard : Job
{
	public override bool IsGuard => true;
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
	public override Product[] Products => new Product[] { new(ItemID.Torch, 60, 3, (ItemID.Wood, 1)), new(ItemID.Book, 600, 1, (ItemID.Leather, 1)) { Most = 20 } };
}
